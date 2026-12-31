using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Threading;
using Specs.Controls;
using Specs.Core;
using Specs.Services;

namespace Specs.ViewModels;

public sealed class Choice
{
    public int Value { get; init; }
    public string Name { get; init; } = "";
    public override string ToString() => L.T(Name);
}

/// <summary>Una serie del historial de uso: se puede mostrar u ocultar.</summary>
public sealed class HistorySeriesOption : ObservableObject
{
    private bool _show;
    private string _stats = "";
    public HistoryMetric Metric { get; init; }
    public string Name { get; init; } = "";
    public string ColorKey { get; init; } = "";
    public bool Dashed { get; init; }
    public string Unit { get; init; } = "%";
    public Action? Changed { get; set; }
    public bool Show { get => _show; set { if (Set(ref _show, value)) Changed?.Invoke(); } }
    /// <summary>Promedio y máximo del período.</summary>
    public string Stats { get => _stats; set => Set(ref _stats, value); }
}

public sealed class DiskHistoryItem
{
    public string Title { get; init; } = "";
    public string Detail { get; init; } = "";
    public TimeChartData Health { get; init; } = TimeChartData.Empty;
    public TimeChartData Written { get; init; } = TimeChartData.Empty;
    public bool HasWritten => Written.Times.Count > 0;
    public bool HasHealth => Health.Times.Count > 0;
}

/// <summary>Sección «Historial».</summary>
public sealed class HistoryViewModel : ObservableObject
{
    private readonly HistoryService _service;
    private readonly DispatcherTimer _refresh = new() { Interval = TimeSpan.FromSeconds(60) };
    private bool _active;
    private int _loading;
    private Choice _tab, _range, _mode;
    private List<HistoryPoint> _points = new();
    private DateTime _from, _to;
    private TimeChartData _usage = TimeChartData.Empty, _battery = TimeChartData.Empty;
    private string _usageNote = "", _batteryText = "", _disksNote = "";

    public HistoryViewModel(HistoryService service)
    {
        _service = service;
        Monthly = new MonthlyViewModel(service);
        Tabs = new[] { new Choice { Value = 0, Name = "Uso y temperaturas" }, new Choice { Value = 1, Name = "Discos" }, new Choice { Value = 2, Name = "Batería" }, new Choice { Value = 3, Name = "Resumen del mes" } };
        Ranges = new[] { new Choice { Value = 0, Name = "Hoy" }, new Choice { Value = 7, Name = "7 días" }, new Choice { Value = 30, Name = "30 días" }, new Choice { Value = 365, Name = "1 año" } };
        Modes = new[] { new Choice { Value = 0, Name = "Promedio" }, new Choice { Value = 1, Name = "Máximo" } };
        _tab = Tabs[0]; _range = Ranges[0]; _mode = Modes[0];
        Series = new[]
        {
            new HistorySeriesOption { Metric = HistoryMetric.Cpu, Name = "CPU", ColorKey = "Chart1Brush", Show = true },
            new HistorySeriesOption { Metric = HistoryMetric.Ram, Name = "RAM", ColorKey = "Chart2Brush", Show = true },
            new HistorySeriesOption { Metric = HistoryMetric.Disk, Name = "Disco", ColorKey = "TextBrush" },
            new HistorySeriesOption { Metric = HistoryMetric.Gpu, Name = "GPU", ColorKey = "Chart4Brush" },
            new HistorySeriesOption { Metric = HistoryMetric.CpuTemp, Name = "Temp. CPU", ColorKey = "Chart3Brush", Dashed = true, Unit = "°C", Show = true },
            new HistorySeriesOption { Metric = HistoryMetric.GpuTemp, Name = "Temp. GPU", ColorKey = "Chart4Brush", Dashed = true, Unit = "°C" },
        };
        foreach (var s in Series) s.Changed = BuildUsage;
        // el resumen del mes no se rehace solo: se perdería la posición y lo que se anunció
        _refresh.Tick += (_, _) => { if (!IsMonth) Reload(); };
        ClearCommand = new RelayCommand(Clear);
    }

    public MonthlyViewModel Monthly { get; }
    public Choice[] Tabs { get; }
    public Choice[] Ranges { get; }
    public Choice[] Modes { get; }
    public HistorySeriesOption[] Series { get; }
    public ObservableCollection<DiskHistoryItem> Disks { get; } = new();
    public RelayCommand ClearCommand { get; }

    public Choice Tab
    {
        get => _tab;
        set
        {
            if (value is null || !Set(ref _tab, value)) return;
            OnPropertyChanged(nameof(IsUsage)); OnPropertyChanged(nameof(IsDisks)); OnPropertyChanged(nameof(IsBattery)); OnPropertyChanged(nameof(IsMonth));
            if (IsMonth) Monthly.Reload();
        }
    }
    public bool IsMonth => Tab.Value == 3;

    /// <summary>Abre el resumen de un mes.</summary>
    public void ShowMonth(DateTime month)
    {
        Monthly.Show(month);
        Tab = Tabs[3];
    }
    public bool IsUsage => Tab.Value == 0;
    public bool IsDisks => Tab.Value == 1;
    public bool IsBattery => Tab.Value == 2;

    public Choice Range { get => _range; set { if (value is not null && Set(ref _range, value)) Reload(); } }
    public Choice Mode { get => _mode; set { if (value is not null && Set(ref _mode, value)) BuildUsage(); } }

    public TimeChartData Usage { get => _usage; private set => Set(ref _usage, value); }
    public TimeChartData Battery { get => _battery; private set => Set(ref _battery, value); }
    public string UsageNote { get => _usageNote; private set => Set(ref _usageNote, value); }
    public string BatteryText { get => _batteryText; private set => Set(ref _batteryText, value); }
    public string DisksNote { get => _disksNote; private set => Set(ref _disksNote, value); }
    public bool HasBatteryData => Battery.Times.Count > 0;

    public bool Enabled
    {
        get => _service.Enabled;
        set
        {
            if (_service.Enabled == value) return;
            AppSettings.Current.HistoryEnabled = value;
            AppSettings.Current.Save();
            _service.Sync();
            OnPropertyChanged();
            OnPropertyChanged(nameof(StateNote));
        }
    }

    /// <summary>Por qué no se está guardando nada ("" si se guarda).</summary>
    public string StateNote => SafeMode.Active ? "En modo seguro no se guarda el historial: se muestra lo anterior."
        : !_service.Enabled ? "«Guardar historial» está apagado en Configuración." : "";

    public void SetActive(bool active)
    {
        if (active == _active) return;
        _active = active;
        if (active) { OnPropertyChanged(nameof(StateNote)); _refresh.Start(); Reload(); }
        else _refresh.Stop();
    }

    private async void Reload()
    {
        if (IsMonth) Monthly.Reload();
        int generation = ++_loading;
        var now = DateTime.Now;
        var from = Range.Value == 0 ? now.Date : now.AddDays(-Range.Value);
        try
        {
            var (points, disks, battery) = await Task.Run(() => (_service.Load(from), _service.LoadDisks(), _service.LoadBattery()));
            if (generation != _loading) return;
            _points = points;
            // hoy se ve desde la medianoche hasta ahora (una hora como mínimo, para que el eje no quede apretado)
            _from = from;
            _to = Range.Value == 0 && now - from < TimeSpan.FromHours(1) ? from.AddHours(1) : now;
            BuildUsage();
            BuildDisks(disks);
            BuildBattery(battery);
        }
        catch (Exception ex) { Log.Warn($"Historial: {ex.Message}"); }
    }

    private void BuildUsage()
    {
        var shown = Series.Where(s => s.Show).ToList();
        bool max = Mode.Value == 1;
        var points = HistoryRules.Reduce(_points, _from, _to);
        foreach (var s in Series)
        {
            s.Stats = HistoryRules.Summary(_points, s.Metric) is { } t
                ? L.F("prom. {0:0} {2} · máx. {1:0} {2}", t.Avg, t.Max, s.Unit)
                : "—";
        }
        Usage = new TimeChartData
        {
            From = _from,
            To = _to,
            Times = points.Select(p => p.Time).ToList(),
            Spans = points.Select(p => p.Span).ToList(),
            Series = shown.Select(s => new TimeSeries(s.ColorKey, s.Dashed,
                points.Select(p => p[s.Metric] is { } v ? (double?)(max ? v.Max : v.Avg) : null).ToList())).ToList(),
            Max = 100,
            Tip = i => Tip(points[i], shown),
        };
        UsageNote = _points.Sum(p => p.Minutes) < 10
            ? "Todavía hay pocos datos: se guarda uno por minuto mientras SPECS OPTIMUS está abierto."
            : "";
    }

    private static List<TipLine> Tip(HistoryPoint p, List<HistorySeriesOption> shown)
    {
        var lines = new List<TipLine> { new(Period(p.Time, p.Span), "", true) };
        foreach (var s in shown)
            if (p[s.Metric] is { } v)
                lines.Add(new(L.F("{0}: {1:0} {3} · máx. {2:0} {3}", L.T(s.Name), v.Avg, v.Max, s.Unit), s.ColorKey));
        if (p.Programs.Count > 0)
        {
            lines.Add(new(L.T("Lo que más usaba:"), "", true));
            foreach (var g in p.Programs)
                lines.Add(new(L.F("{0} · CPU {1:0} % · {2}", L.T(g.Name), g.Cpu, Models.Format.Bytes(g.MemoryMb * 1048576)), ""));
        }
        return lines;
    }

    private static string Period(DateTime time, TimeSpan span)
    {
        var day = time.ToString("ddd d/M", L.Culture);
        if (span <= TimeSpan.FromMinutes(1)) return $"{day} {time:HH:mm}";
        var end = time + span;
        return end.Date == time.Date ? $"{day} {time:HH:mm}–{end:HH:mm}" : $"{day} {time:HH:mm} – {end.ToString("ddd d/M", L.Culture)} {end:HH:mm}";
    }

    private void BuildDisks(List<DiskDay> all)
    {
        Disks.Clear();
        foreach (var disk in all.GroupBy(d => d.Key).OrderBy(g => g.Last().Model, StringComparer.CurrentCultureIgnoreCase))
        {
            var last = disk.Last();
            var parts = new List<string>();
            if (last.Health is { } h) parts.Add(L.F("Salud {0:0} %", h));
            if (last.Temperature is { } t) parts.Add(L.F("{0:0} °C", t));
            if (last.Hours is { } hours) parts.Add(L.F("{0:N0} horas de encendido", hours));
            if (last.WrittenTb is { } tb) parts.Add(L.F("{0:0.0} TB escritos", tb));
            parts.Add(L.F("último dato: {0}", last.Date.ToString("d", L.Culture)));
            Disks.Add(new DiskHistoryItem
            {
                Title = last.Model,
                Detail = string.Join(" · ", parts),
                Health = Daily(disk, d => d.Date, d => d.Health, "Chart2Brush", 100, "%", v => L.F("Salud {0:0} %", v)),
                Written = Daily(disk, d => d.Date, d => d.WrittenTb, "Chart1Brush", null, "TB", v => L.F("{0:0.0} TB escritos", v)),
            });
        }
        DisksNote = Disks.Count == 0 ? "Todavía no hay datos de discos: se anotan una vez por día." : "";
    }

    private void BuildBattery(List<BatteryDay> all)
    {
        if (all.Count == 0)
        {
            Battery = TimeChartData.Empty;
            BatteryText = !HasBattery() ? "Este equipo no tiene batería." : "Todavía no hay datos de la batería: se anotan una vez por día.";
        }
        else
        {
            var last = all[^1];
            var data = Daily(all, d => d.Date, d => d.Full / 1000, "Chart2Brush", null, "Wh", v => L.F("A plena carga: {0:0.0} Wh", v));
            data.Series.Add(new TimeSeries("TextDimBrush", true, all.Select(d => (double?)(d.Design / 1000)).ToList()));
            data.Max = all.Max(d => Math.Max(d.Design, d.Full)) / 1000 * 1.1;
            Battery = data;
            BatteryText = L.F("A plena carga guarda {0:0.0} Wh de {1:0.0} Wh de diseño ({2:0} %).", last.Full / 1000, last.Design / 1000, Math.Min(100, last.Full * 100 / last.Design))
                + (last.Cycles is { } c ? " " + L.F("Ciclos de carga: {0:0}.", c) : "");
        }
        OnPropertyChanged(nameof(HasBatteryData));
    }

    private static bool? _hasBattery;
    private static bool HasBattery() => _hasBattery ??= System.Windows.Forms.SystemInformation.PowerStatus.BatteryChargeStatus != System.Windows.Forms.BatteryChargeStatus.NoSystemBattery;

    /// <summary>Gráfico de un dato por día.</summary>
    private static TimeChartData Daily<T>(IEnumerable<T> rows, Func<T, DateTime> date, Func<T, double?> value, string color, double? max, string unit, Func<double, string> text)
    {
        var list = rows.Where(r => value(r) is not null).ToList();
        if (list.Count == 0) return TimeChartData.Empty;
        var values = list.Select(value).ToList();
        var times = list.Select(date).ToList();
        return new TimeChartData
        {
            From = times[0].AddDays(times.Count == 1 ? -1 : 0),
            To = times[^1].AddDays(times.Count == 1 ? 1 : 0),
            Times = times,
            // si no se abrió el programa unos días no es un hueco que importe
            Spans = times.Select(_ => TimeSpan.FromDays(20)).ToList(),
            Series = new List<TimeSeries> { new(color, false, values) },
            Max = max ?? Math.Max(1, values.Max()!.Value * 1.15),
            Unit = unit,
            Tip = i => new List<TipLine> { new(times[i].ToString("d", L.Culture), "", true), new(text(values[i]!.Value), color) },
        };
    }

    private async void Clear()
    {
        var answer = System.Windows.MessageBox.Show(
            L.T("Se borra todo el historial guardado de uso, temperaturas, discos y batería. No se puede deshacer. ¿Borrar?"),
            L.T("Borrar historial"), MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No);
        if (answer != MessageBoxResult.Yes) return;
        try { await _service.ClearAsync(); }
        catch (Exception ex) { Log.Warn($"Historial, borrado: {ex.Message}"); }
        if (_active) Reload();
    }
}
