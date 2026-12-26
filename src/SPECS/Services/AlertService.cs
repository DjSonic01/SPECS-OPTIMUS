using System.IO;
using System.Windows.Threading;
using Specs.Core;
using Specs.Models;
using Specs.ViewModels;

namespace Specs.Services;

/// <summary>
/// Alertas: avisa con una notificación de Windows si la CPU o la GPU pasan la temperatura elegida durante
/// 10 segundos seguidos, si un disco pierde salud (SMART) o si una unidad se queda sin espacio.
/// Cada alerta se repite como mucho una vez cada 15 minutos.
/// </summary>
public sealed class AlertService
{
    private readonly LiveMonitorViewModel _live;
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(2) };
    private readonly Dictionary<string, DateTime> _lastAlert = new();
    private int _cpuHot, _gpuHot;
    private DateTime _lastSpaceCheck = DateTime.MinValue;
    private bool _subscribed, _smartRunning;

    public AlertService(LiveMonitorViewModel live)
    {
        _live = live;
        _timer.Tick += (_, _) => Tick();
    }

    public void Sync()
    {
        if (SafeMode.Active) return;
        var s = AppSettings.Current;
        bool needLive = s.AlertsEnabled && (s.AlertCpuTemp || s.AlertGpuTemp);
        if (needLive && !_subscribed) { _live.Subscribe(this); _subscribed = true; }
        else if (!needLive && _subscribed) { _live.Unsubscribe(this); _subscribed = false; }
        if (s.AlertsEnabled) _timer.Start(); else _timer.Stop();
    }

    private void Notify(string key, string title, string text)
    {
        if (_lastAlert.TryGetValue(key, out var t) && DateTime.Now - t < TimeSpan.FromMinutes(15)) return;
        _lastAlert[key] = DateTime.Now;
        Log.Info($"Alert: {title} — {text}");
        App.Tray?.Notify(title, text);
    }

    private void Tick()
    {
        var s = AppSettings.Current;
        if (!s.AlertsEnabled) return;
        try
        {
            // Temperaturas (10 s seguidos por encima del límite = 5 lecturas)
            _cpuHot = s.AlertCpuTemp && _live.CpuTempValue >= s.AlertCpuTempLimit ? _cpuHot + 1 : 0;
            _gpuHot = s.AlertGpuTemp && _live.GpuTempValue >= s.AlertGpuTempLimit ? _gpuHot + 1 : 0;
            if (_cpuHot == 5) Notify("cpu", "Temperatura alta del procesador", L.F("La CPU está a {0:0} °C (límite {1:0} °C). Revisá la ventilación y qué programas están usando el procesador.", _live.CpuTempValue, s.AlertCpuTempLimit));
            if (_gpuHot == 5) Notify("gpu", "Temperatura alta de la placa de video", L.F("La GPU está a {0:0} °C (límite {1:0} °C).", _live.GpuTempValue, s.AlertGpuTempLimit));

            // Espacio libre: cada 10 minutos
            if (s.AlertLowSpace && DateTime.Now - _lastSpaceCheck > TimeSpan.FromMinutes(10))
            {
                _lastSpaceCheck = DateTime.Now;
                foreach (var d in DriveInfo.GetDrives())
                {
                    try
                    {
                        if (d.DriveType != DriveType.Fixed || !d.IsReady || d.TotalSize <= 0) continue;
                        double freePct = d.AvailableFreeSpace * 100.0 / d.TotalSize;
                        if (freePct < s.AlertLowSpacePercent)
                            Notify("space" + d.Name, L.F("Poco espacio en {0}", d.Name.TrimEnd('\\')),
                                L.F("Quedan {0} libres ({1:0} %). Podés liberar espacio en Optimización del sistema.", Format.Bytes((ulong)d.AvailableFreeSpace), freePct));
                    }
                    catch { }
                }
            }

            // Salud de los discos (SMART): cada 6 horas, en segundo plano
            if (s.AlertDiskHealth && !_smartRunning && DateTime.Now - s.DiskHealthChecked > TimeSpan.FromHours(6))
            {
                _smartRunning = true;
                Task.Run(CheckDiskHealth).ContinueWith(_ => _smartRunning = false);
            }
        }
        catch (Exception ex) { Log.Warn($"Alerts: {ex.Message}"); }
    }

    private void CheckDiskHealth()
    {
        try
        {
            var s = AppSettings.Current;
            var devices = StorageService.Collect();
            try { SmartService.Enrich(devices); } catch { }
            try { SensorService.Instance.Open(); SensorService.Instance.EnrichStorage(devices); } catch { }
            foreach (var d in devices) try { HealthAnalyzer.Analyze(d); } catch { }
            var alerts = new List<(string key, string title, string text)>();
            foreach (var d in devices)
            {
                if (d.HealthPercent < 0) continue;
                string id = $"{d.Model}|{d.SizeDisplay}";
                if (s.DiskHealthSeen.TryGetValue(id, out var before) && d.HealthPercent <= before - 5)
                    alerts.Add(("health" + id, L.F("El disco {0} perdió salud", d.Model),
                        L.F("Pasó de {0:0} % a {1:0} % ({2}). Conviene hacer una copia de seguridad.", before, d.HealthPercent, d.HealthLabel)));
                else if (d.HealthPercent < 50 && !s.DiskHealthSeen.ContainsKey(id))
                    alerts.Add(("health" + id, L.F("Salud baja: {0}", d.Model), L.F("La salud del disco es {0:0} % ({1}).", d.HealthPercent, d.HealthLabel)));
                s.DiskHealthSeen[id] = d.HealthPercent;
            }
            s.DiskHealthChecked = DateTime.Now;
            System.Windows.Application.Current?.Dispatcher.BeginInvoke(() =>
            {
                s.Save();
                foreach (var a in alerts) Notify(a.key, a.title, a.text);
            });
        }
        catch (Exception ex) { Log.Warn($"Disk health alert: {ex.Message}"); }
    }
}
