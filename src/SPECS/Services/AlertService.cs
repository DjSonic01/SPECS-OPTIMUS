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
    private readonly HeatTimer _cpuHot = new(), _gpuHot = new();
    private DateTime _lastSpaceCheck = DateTime.MinValue;
    private bool _subscribed, _smartRunning;

    public AlertService(LiveMonitorViewModel live)
    {
        _live = live;
        _timer.Tick += (_, _) => Tick();
        _live.Sampled += OnSample;
    }

    public void Sync()
    {
        if (SafeMode.Active) return;
        var s = AppSettings.Current;
        bool needLive = s.AlertsEnabled && (s.AlertCpuTemp || s.AlertGpuTemp);
        if (needLive && !_subscribed) { _live.Subscribe(this, LiveNeed.Background); _subscribed = true; }
        else if (!needLive && _subscribed) { _live.Unsubscribe(this); _subscribed = false; }
        if (s.AlertsEnabled) _timer.Start(); else _timer.Stop();
    }

    private void Notify(string key, string title, string text)
    {
        if (_lastAlert.TryGetValue(key, out var t) && DateTime.Now - t < TimeSpan.FromMinutes(15)) return;
        _lastAlert[key] = DateTime.Now;
        Log.Info($"Alert: {title} — {text}");
        NoticeService.Instance.Post(title, text, NoticeKind.Warning);
    }

    /// <summary>Temperaturas: 10 segundos seguidos en el límite o por encima.</summary>
    private void OnSample(LiveSample sample)
    {
        var s = AppSettings.Current;
        if (!_subscribed || !s.AlertsEnabled) { _cpuHot.Reset(); _gpuHot.Reset(); return; }
        var now = DateTime.UtcNow;
        if (_cpuHot.Push(s.AlertCpuTemp ? sample.CpuTempC : null, s.AlertCpuTempLimit, now))
            Notify("cpu", "Temperatura alta del procesador", L.F("La CPU está a {0:0} °C (límite {1:0} °C). Revisá la ventilación y qué programas están usando el procesador.", sample.CpuTempC, s.AlertCpuTempLimit));
        if (_gpuHot.Push(s.AlertGpuTemp ? sample.GpuTempC : null, s.AlertGpuTempLimit, now))
            Notify("gpu", "Temperatura alta de la placa de video", L.F("La GPU está a {0:0} °C (límite {1:0} °C).", sample.GpuTempC, s.AlertGpuTempLimit));
    }

    private void Tick()
    {
        var s = AppSettings.Current;
        if (!s.AlertsEnabled) return;
        try
        {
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
                    catch (Exception ex) { Log.Once("Alert: free space", ex); }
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
            try { SmartService.Enrich(devices); } catch (Exception ex) { Log.Once("Alert: SMART", ex); }
            try { SensorService.Instance.Open(); SensorService.Instance.EnrichStorage(devices); } catch (Exception ex) { Log.Once("Alert: disk sensors", ex); }
            foreach (var d in devices) try { HealthAnalyzer.Analyze(d); } catch (Exception ex) { Log.Once("Alert: disk health", ex); }
            // Las preferencias se tocan en el hilo de la interfaz, que es el que las guarda.
            System.Windows.Application.Current?.Dispatcher.BeginInvoke(() =>
            {
                var alerts = new List<(string key, string title, string text)>();
                // dos discos sin número de serie e iguales comparten marca: cuenta el peor
                foreach (var g in devices.GroupBy(d => DiskHealthRules.Key(d.Serial, d.Model, d.SizeDisplay)))
                {
                    var d = g.Where(x => x.HealthPercent >= 0).MinBy(x => x.HealthPercent);
                    if (d is null) continue;
                    string oldId = $"{d.Model}|{d.SizeDisplay}";
                    s.DiskHealthMarks.TryGetValue(g.Key, out var mark);
                    mark ??= DiskHealthRules.FromOld(s.DiskHealthSeen, oldId, devices.Count(x => $"{x.Model}|{x.SizeDisplay}" == oldId));
                    var (next, alert) = DiskHealthRules.Check(mark, d.HealthPercent);
                    if (next is null) continue;
                    s.DiskHealthMarks[g.Key] = next;
                    if (alert == DiskAlert.Lost)
                        alerts.Add(("health" + g.Key, L.F("El disco {0} perdió salud", d.Model),
                            L.F("Pasó de {0:0} % a {1:0} % ({2}). Conviene hacer una copia de seguridad.", next.Best, d.HealthPercent, d.HealthLabel)));
                    else if (alert == DiskAlert.Low)
                        alerts.Add(("health" + g.Key, L.F("Salud baja: {0}", d.Model), L.F("La salud del disco es {0:0} % ({1}).", d.HealthPercent, d.HealthLabel)));
                }
                // lo viejo se descarta a medida que se usa (un disco sin dato de salud todavía lo necesita)
                foreach (var d in devices.Where(d => d.HealthPercent >= 0)) s.DiskHealthSeen.Remove($"{d.Model}|{d.SizeDisplay}");
                s.DiskHealthChecked = DateTime.Now;
                s.Save();
                foreach (var a in alerts) Notify(a.key, a.title, a.text);
            });
        }
        catch (Exception ex) { Log.Warn($"Disk health alert: {ex.Message}"); }
    }
}
