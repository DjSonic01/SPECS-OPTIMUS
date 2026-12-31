using System.IO;
using System.Text;
using Specs.Core;
using Specs.Models;
using Specs.ViewModels;

namespace Specs.Services;

/// <summary>
/// Guarda el historial en %LOCALAPPDATA%\SPECS\historial: una línea por minuto mientras el programa está abierto y, una
/// vez por día, el estado de los discos y de la batería. Las reglas están en <see cref="HistoryRules"/>; acá sólo se
/// lee y se escribe, siempre en una cola aparte de la interfaz.
/// </summary>
public sealed class HistoryService
{
    public static string Folder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SPECS", "historial");

    private static readonly UTF8Encoding Utf8 = new(false);

    private readonly LiveMonitorViewModel _live;
    private readonly MinuteAccumulator _minute = new();
    private readonly ProgramUsageService _programs = new(withDisk: false);
    private readonly object _files = new(), _order = new();
    private Task _queue = Task.CompletedTask;
    private bool _subscribed;
    private DateTime _day, _started;
    /// <summary>El análisis de discos del día no compite con el del arranque.</summary>
    private static readonly TimeSpan HardwareDelay = TimeSpan.FromMinutes(3);

    public HistoryService(LiveMonitorViewModel live)
    {
        _live = live;
        _live.Sampled += OnSample;
    }

    public bool Enabled => AppSettings.Current.HistoryEnabled;

    /// <summary>Empieza o deja de registrar según la preferencia (nada en modo seguro).</summary>
    public void Sync()
    {
        if (SafeMode.Active) return;
        if (Enabled && !_subscribed)
        {
            _subscribed = true;
            _started = DateTime.Now;
            Enqueue(() => _programs.Sample());   // referencia para el primer minuto
            _live.Subscribe(this, LiveNeed.Background);
            Enqueue(CheckMonthly);
        }
        else if (!Enabled && _subscribed)
        {
            _subscribed = false;
            _live.Unsubscribe(this);
            _minute.Reset();
        }
    }

    private void Enqueue(Action work)
    {
        lock (_order)
            _queue = _queue.ContinueWith(_ =>
            {
                try { work(); }
                catch (Exception ex) { Log.Warn($"Historial: {ex.Message}"); }
            }, TaskScheduler.Default);
    }

    private void OnSample(LiveSample s)
    {
        if (!_subscribed) return;
        var now = DateTime.Now;
        var closed = _minute.Add(now, new double?[] { s.CpuPercent, s.RamPercent, AppSettings.Current.MonDiskActivity ? s.DiskPercent : null, s.GpuPercent, s.CpuTempC, s.GpuTempC });
        if (closed is not null) Enqueue(() => Append(closed));
        if (now.Date != _day && now - _started >= HardwareDelay)
        {
            _day = now.Date;
            Enqueue(() => { Maintain(now); CollectHardware(); CheckMonthly(); });
        }
    }

    /// <summary>Al salir: se guarda el minuto empezado.</summary>
    public void Shutdown()
    {
        if (!_subscribed) return;
        _subscribed = false;
        if (_minute.Close() is { } point) Enqueue(() => Append(point));
        try { _queue.Wait(2000); } catch (Exception ex) { Log.Warn($"History: no se terminó de guardar al salir: {Log.Cause(ex)}"); }
    }

    private void Append(HistoryPoint point)
    {
        var sample = _programs.Sample();
        if (sample is { TotalMemory: > 0 })
        {
            var top = ProgramUsageRules.Top(sample.Programs, 3, sample.TotalMemory, point[HistoryMetric.Disk]?.Avg ?? 0)
                .Select(p => new HistoryProgram(p.Name, p.Cpu, p.MemoryBytes / 1048576.0, p.IoBytesPerSec / 1048576.0))
                .ToList();
            point = new HistoryPoint { Time = point.Time, Values = point.Values, Programs = top };
        }
        AppendLine(HistoryRules.MinuteFile(point.Time), HistoryRules.Write(point));
    }

    /// <summary>Agrega una línea al final. Si la anterior quedó cortada, primero se cierra para no pegarse a ella.</summary>
    private void AppendLine(string file, string line)
    {
        lock (_files)
        {
            Directory.CreateDirectory(Folder);
            using var stream = new FileStream(Path.Combine(Folder, file), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.Read);
            bool cut = false;
            if (stream.Length > 0)
            {
                stream.Seek(-1, SeekOrigin.End);
                cut = stream.ReadByte() != '\n';
            }
            stream.Seek(0, SeekOrigin.End);
            var bytes = Utf8.GetBytes((cut ? "\n" : "") + line + "\n");
            stream.Write(bytes, 0, bytes.Length);
        }
    }

    // ---------------- resumen mensual ----------------

    /// <summary>Está el resumen del mes anterior (en el hilo de la interfaz, una vez por mes).</summary>
    public event Action<DateTime>? MonthReady;

    private void CheckMonthly()
    {
        var today = DateTime.Today;
        var month = MonthlyRules.MonthOf(today).AddMonths(-1);
        var st = AppSettings.Current;
        if (!st.MonthlyNotice || string.CompareOrdinal(st.MonthlyNoticeLast, MonthlyRules.Key(month)) >= 0) return;
        var data = MonthlyRules.Build(month, Load(month), Array.Empty<DiskDay>(), Array.Empty<BatteryDay>());
        System.Windows.Application.Current?.Dispatcher.BeginInvoke(() =>
        {
            if (!MonthlyRules.ShouldNotify(st.MonthlyNotice, st.MonthlyNoticeLast, today, data)) return;
            st.MonthlyNoticeLast = MonthlyRules.Key(month);
            st.Save();
            MonthReady?.Invoke(month);
        });
    }

    // ---------------- mantenimiento ----------------

    /// <summary>Pasa a horas lo de más de 30 días y borra lo de más de un año.</summary>
    private void Maintain(DateTime today)
    {
        lock (_files)
        {
            if (!Directory.Exists(Folder)) return;
            var old = new List<(string Path, DateTime Day)>();
            foreach (var path in Directory.GetFiles(Folder, "uso-*.csv"))
                if (HistoryRules.TryParseMinuteFile(Path.GetFileName(path), out var day) && HistoryRules.ShouldCompact(day, today))
                    old.Add((path, day));

            foreach (var year in old.GroupBy(o => o.Day.Year))
            {
                var hours = year.OrderBy(o => o.Day)
                    .SelectMany(o => HistoryRules.CompactToHours(HistoryRules.ParseAll(ReadLines(o.Path), TimeSpan.FromMinutes(1))));
                var target = Path.Combine(Folder, HistoryRules.HoursFile(year.Key));
                // se reescribe entero y recién después se borran los días: un corte no pierde ni duplica nada
                var all = HistoryRules.ParseAll(ReadLines(target).Concat(hours.Select(HistoryRules.Write)), TimeSpan.FromHours(1));
                Replace(target, all.Select(HistoryRules.Write));
                foreach (var o in year) File.Delete(o.Path);
            }

            foreach (var path in Directory.GetFiles(Folder, "uso-*-horas.csv"))
            {
                if (!HistoryRules.TryParseHoursFile(Path.GetFileName(path), out _)) continue;
                var all = HistoryRules.ParseAll(ReadLines(path), TimeSpan.FromHours(1));
                var keep = all.Where(p => !HistoryRules.IsExpired(p.Time, today)).ToList();
                if (keep.Count == 0) File.Delete(path);
                else if (keep.Count < all.Count) Replace(path, keep.Select(HistoryRules.Write));
            }

            Trim(HistoryRules.DisksFile, l => HistoryRules.ParseDisk(l) is { } d && !HistoryRules.IsExpired(d.Date, today));
            Trim(HistoryRules.BatteryFile, l => HistoryRules.ParseBattery(l) is { } b && !HistoryRules.IsExpired(b.Date, today));
        }
    }

    private static void Trim(string file, Func<string, bool> keep)
    {
        var path = Path.Combine(Folder, file);
        if (!File.Exists(path)) return;
        var lines = ReadLines(path);
        var kept = lines.Where(keep).ToList();
        if (kept.Count < lines.Count) Replace(path, kept);
    }

    private static List<string> ReadLines(string path)
    {
        var lines = new List<string>();
        try
        {
            if (!File.Exists(path)) return lines;
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var reader = new StreamReader(stream, Utf8);
            while (reader.ReadLine() is { } line) lines.Add(line);
        }
        catch (Exception ex) { Log.Warn($"Historial, lectura de {Path.GetFileName(path)}: {ex.Message}"); }
        return lines;
    }

    private static void Replace(string path, IEnumerable<string> lines)
    {
        var tmp = path + ".tmp";
        File.WriteAllText(tmp, string.Concat(lines.Select(l => l + "\n")), Utf8);
        File.Move(tmp, path, overwrite: true);
    }

    // ---------------- discos y batería (una vez por día) ----------------

    private bool HasToday(string file, Func<string, DateTime?> date) =>
        ReadLines(Path.Combine(Folder, file)).Any(l => date(l) == DateTime.Today);

    private void CollectHardware()
    {
        if (!HasToday(HistoryRules.DisksFile, l => HistoryRules.ParseDisk(l)?.Date))
        {
            var devices = StorageService.Collect();
            try { SmartService.Enrich(devices); } catch (Exception ex) { Log.Once("History: SMART", ex); }
            try { SensorService.Instance.Open(); SensorService.Instance.EnrichStorage(devices); } catch (Exception ex) { Log.Once("History: disk sensors", ex); }
            foreach (var d in devices) try { HealthAnalyzer.Analyze(d); } catch (Exception ex) { Log.Once("History: disk health", ex); }
            WriteDisks(devices);
        }
        RecordBattery();
    }

    /// <summary>Aprovecha el análisis que ya se hizo al abrir el programa.</summary>
    public void RecordDisks(IReadOnlyList<StorageDevice> devices)
    {
        if (_subscribed && devices.Count > 0) Enqueue(() => { WriteDisks(devices); RecordBattery(); });
    }

    private void WriteDisks(IReadOnlyList<StorageDevice> devices)
    {
        if (HasToday(HistoryRules.DisksFile, l => HistoryRules.ParseDisk(l)?.Date)) return;
        foreach (var d in devices)
        {
            double? health = d.HealthPercent >= 0 ? d.HealthPercent : null;
            if (health is null && d.TemperatureC is null && d.PowerOnHours is null && d.HostWrittenTb is null) continue;
            AppendLine(HistoryRules.DisksFile, HistoryRules.Write(new DiskDay(DateTime.Today, DiskHealthRules.Key(d.Serial, d.Model, d.SizeDisplay),
                d.Model, health, d.TemperatureC, d.PowerOnHours, d.HostWrittenTb)));
        }
    }

    private void RecordBattery()
    {
        if (HasToday(HistoryRules.BatteryFile, l => HistoryRules.ParseBattery(l)?.Date)) return;
        if (BatteryService.Capacity() is { } b)
            AppendLine(HistoryRules.BatteryFile, HistoryRules.Write(new BatteryDay(DateTime.Today, b.Design, b.Full, b.Cycles)));
    }

    // ---------------- lectura y borrado ----------------

    /// <summary>Los tramos guardados desde <paramref name="from"/>, ordenados.</summary>
    public List<HistoryPoint> Load(DateTime from)
    {
        lock (_files)
        {
            var points = new List<HistoryPoint>();
            if (!Directory.Exists(Folder)) return points;
            foreach (var path in Directory.GetFiles(Folder, "uso-*.csv"))
            {
                var name = Path.GetFileName(path);
                if (HistoryRules.TryParseMinuteFile(name, out var day))
                {
                    if (day.AddDays(1) > from) points.AddRange(HistoryRules.ParseAll(ReadLines(path), TimeSpan.FromMinutes(1)));
                }
                else if (HistoryRules.TryParseHoursFile(name, out var year) && year >= from.Year)
                    points.AddRange(HistoryRules.ParseAll(ReadLines(path), TimeSpan.FromHours(1)));
            }
            points.RemoveAll(p => p.Time + p.Span <= from);
            points.Sort((a, b) => a.Time.CompareTo(b.Time));
            return points;
        }
    }

    public List<DiskDay> LoadDisks()
    {
        lock (_files) return ReadLines(Path.Combine(Folder, HistoryRules.DisksFile)).Select(HistoryRules.ParseDisk).OfType<DiskDay>().OrderBy(d => d.Date).ToList();
    }

    public List<BatteryDay> LoadBattery()
    {
        lock (_files) return ReadLines(Path.Combine(Folder, HistoryRules.BatteryFile)).Select(HistoryRules.ParseBattery).OfType<BatteryDay>().OrderBy(d => d.Date).ToList();
    }

    /// <summary>Borra todos los archivos del historial (y sólo esos).</summary>
    public Task ClearAsync()
    {
        _minute.Reset();
        _day = default;   // los discos y la batería de hoy se vuelven a anotar
        Enqueue(DeleteAll);   // en la misma cola: lo que faltaba escribir se escribe antes y también se borra
        return _queue;
    }

    private void DeleteAll()
    {
        lock (_files)
        {
            if (!Directory.Exists(Folder)) return;
            foreach (var path in Directory.GetFiles(Folder))
            {
                var name = Path.GetFileName(path);
                if (name.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase)) name = name[..^4];
                if (!HistoryRules.TryParseMinuteFile(name, out _) && !HistoryRules.TryParseHoursFile(name, out _)
                    && name != HistoryRules.DisksFile && name != HistoryRules.BatteryFile) continue;
                try { File.Delete(path); } catch (Exception ex) { Log.Warn($"Historial, borrado: {ex.Message}"); }
            }
        }
        Log.Info("History cleared.");
    }
}
