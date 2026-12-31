using System.Collections.ObjectModel;
using System.IO;
using System.Text;
using System.Windows;
using Microsoft.Win32;
using Specs.Core;
using Specs.Models;
using Specs.Services;

namespace Specs.ViewModels;

/// <summary>Un mes del selector.</summary>
public sealed record MonthChoice(DateTime Month, string Name)
{
    public override string ToString() => Name;
}

public sealed class MonthLine
{
    public string Name { get; init; } = "";
    public string Value { get; init; } = "";
    public bool HasName => Name.Length > 0;
}

public sealed class MonthSection
{
    public string Title { get; init; } = "";
    public List<MonthLine> Lines { get; } = new();
    public void Add(string name, string value) => Lines.Add(new MonthLine { Name = name, Value = value });
}

/// <summary>La vista «Resumen del mes» del Historial.</summary>
public sealed class MonthlyViewModel : ObservableObject
{
    private readonly HistoryService _service;
    private MonthChoice? _month;
    private List<HistoryPoint> _points = new();
    private List<DiskDay> _disks = new();
    private List<BatteryDay> _battery = new();
    private string _note = "", _status = "";
    private int _loading;

    public MonthlyViewModel(HistoryService service)
    {
        _service = service;
        CopyCommand = new RelayCommand(Copy, () => HasReport);
        SaveCommand = new RelayCommand(Save, () => HasReport);
    }

    public ObservableCollection<MonthChoice> Months { get; } = new();
    public ObservableCollection<MonthSection> Sections { get; } = new();
    public RelayCommand CopyCommand { get; }
    public RelayCommand SaveCommand { get; }
    public bool HasReport => Sections.Count > 0;
    public bool HasMonths => Months.Count > 0;

    public MonthChoice? Month
    {
        get => _month;
        set { if (value is not null && Set(ref _month, value)) Build(); }
    }

    /// <summary>Por qué no hay resumen ("" si lo hay).</summary>
    public string Note { get => _note; private set => Set(ref _note, value); }
    /// <summary>Resultado de copiar o guardar.</summary>
    public string Status { get => _status; private set => Set(ref _status, value); }

    public bool Notify
    {
        get => AppSettings.Current.MonthlyNotice;
        set { AppSettings.Current.MonthlyNotice = value; AppSettings.Current.Save(); OnPropertyChanged(); }
    }

    public static string MonthName(DateTime month) => month.ToString("MMMM", L.Culture);

    private static string Title(DateTime month)
    {
        var name = month.ToString("MMMM yyyy", L.Culture);
        return char.ToUpper(name[0], L.Culture) + name[1..];
    }

    private DateTime? _wanted;

    /// <summary>Muestra ese mes (se llega desde el aviso de la campana).</summary>
    public void Show(DateTime month)
    {
        _wanted = MonthlyRules.MonthOf(month);
        if (Months.FirstOrDefault(m => m.Month == _wanted) is { } choice) Month = choice;
    }

    public async void Reload()
    {
        int generation = ++_loading;
        try
        {
            var from = DateTime.Today.AddDays(-HistoryRules.DaysKept);
            var (points, disks, battery) = await Task.Run(() => (_service.Load(from), _service.LoadDisks(), _service.LoadBattery()));
            if (generation != _loading) return;
            _points = points;
            _disks = disks;
            _battery = battery;
            Fill();
        }
        catch (Exception ex) { Log.Warn($"Resumen del mes: {ex.Message}"); }
    }

    private void Fill()
    {
        var current = MonthlyRules.MonthOf(DateTime.Today);
        var months = MonthlyRules.Months(_points)
            .Select(m => new MonthChoice(m, m == current ? L.F("{0} (en curso)", Title(m)) : Title(m))).ToList();
        var keep = _wanted ?? Month?.Month;
        _wanted = null;
        if (!Months.SequenceEqual(months))
        {
            Months.Clear();
            foreach (var m in months) Months.Add(m);
        }
        OnPropertyChanged(nameof(HasMonths));
        // de entrada, el último mes terminado si alcanza; si no, el que está en curso
        _month = Months.FirstOrDefault(m => m.Month == keep)
                 ?? Months.FirstOrDefault(m => m.Month < current && Data(m.Month).Enough)
                 ?? Months.FirstOrDefault();
        OnPropertyChanged(nameof(Month));
        Build();
    }

    private MonthData Data(DateTime month) => MonthlyRules.Build(month, _points, _disks, _battery);

    private void Build()
    {
        Sections.Clear();
        Status = "";
        Note = "";
        if (Month is null)
            Note = L.T("Todavía no hay datos: el resumen se arma con lo que guarda el historial.");
        else
        {
            var data = Data(Month.Month);
            if (!data.Enough) Note = NotEnough(data);
            else foreach (var s in Report(data, Data(data.Month.AddMonths(-1)))) Sections.Add(s);
        }
        OnPropertyChanged(nameof(HasReport));
        CopyCommand.RaiseCanExecuteChanged();
        SaveCommand.RaiseCanExecuteChanged();
    }

    private static string NotEnough(MonthData data)
    {
        var missing = new List<string>();
        int days = MonthlyRules.MissingDays(data);
        double hours = MonthlyRules.MissingHours(data);
        if (days > 0) missing.Add(days == 1 ? L.T("1 día de uso") : L.F("{0} días de uso", days));
        if (hours > 0) missing.Add(L.F("{0} de uso", Duration(hours)));
        var what = string.Join(L.T(" y "), missing);
        return data.Month == MonthlyRules.MonthOf(DateTime.Today)
            ? L.F("Todavía no alcanza para el resumen de {0}: falta {1}.", MonthName(data.Month), what)
            : L.F("No hay datos suficientes de {0}: faltó {1}.", MonthName(data.Month), what);
    }

    private static string Duration(double hours) => hours < 1
        ? L.F("{0:0} min", Math.Ceiling(hours * 60))
        : L.F("{0:0.#} h", Math.Ceiling(hours * 10) / 10);

    private static string Hours(double hours) => L.F("{0:0.#} h", hours);

    private static string Phrase(MonthConclusion c, DateTime previous) => c.Note switch
    {
        MonthNote.MoreUse => L.F("Hubo más horas de uso registradas que en {0}: {1} contra {2}.", MonthName(previous), Hours(c.A), Hours(c.B)),
        MonthNote.LessUse => L.F("Hubo menos horas de uso registradas que en {0}: {1} contra {2}.", MonthName(previous), Hours(c.A), Hours(c.B)),
        MonthNote.Hotter => L.F("La temperatura media del procesador subió {0:0} °C respecto de {1}.", c.A, MonthName(previous)),
        MonthNote.Cooler => L.F("La temperatura media del procesador bajó {0:0} °C respecto de {1}.", c.A, MonthName(previous)),
        MonthNote.SameTemps => L.F("La temperatura del procesador se mantuvo parecida a la de {0}.", MonthName(previous)),
        MonthNote.Temps => L.F("La temperatura media del procesador fue de {0:0} °C.", c.A),
        MonthNote.CpuRoomy => L.F("El procesador trabajó con holgura: {0:0} % en promedio.", c.A),
        MonthNote.CpuBusy => L.F("El procesador estuvo bastante exigido: {0:0} % en promedio.", c.A),
        MonthNote.MemoryBusy => L.F("La memoria estuvo bastante ocupada: {0:0} % en promedio.", c.A),
        MonthNote.DiskHealth => L.F("La salud que informa «{0}» pasó de {1:0} % a {2:0} %.", c.Name, c.A, c.B),
        MonthNote.DisksStable => L.T("La salud informada por los discos no cambió."),
        MonthNote.Battery => L.F("La batería a plena carga pasó de {0:0.0} a {1:0.0} Wh.", c.A, c.B),
        _ => "",
    };

    private static List<MonthSection> Report(MonthData m, MonthData previous)
    {
        var list = new List<MonthSection>();
        MonthSection Section(string title) { var s = new MonthSection { Title = L.T(title) }; list.Add(s); return s; }

        var notes = MonthlyRules.Conclusions(m, previous);
        if (notes.Count > 0)
        {
            var top = Section("Lo más destacado");
            foreach (var c in notes) top.Add("", Phrase(c, previous.Month));
        }

        var use = Section("Uso");
        use.Add(L.T("Horas registradas"), L.F("{0} en {1} días", Hours(m.Hours), m.Days));
        if (m.Cpu is { } cpu) use.Add(L.T("Procesador"), L.F("media {0:0} % · máximo {1:0} %", cpu.Avg, cpu.Max));
        if (m.Ram is { } ram) use.Add(L.T("Memoria"), L.F("media {0:0} % · máximo {1:0} %", ram.Avg, ram.Max));

        if (m.CpuTemp is not null || m.GpuTemp is not null)
        {
            var temps = Section("Temperaturas");
            if (m.CpuTemp is { } t) temps.Add(L.T("Procesador"), L.F("media {0:0} °C · máxima {1:0} °C", t.Avg, t.Max));
            if (m.GpuTemp is { } g) temps.Add(L.T("Placa de video"), L.F("media {0:0} °C · máxima {1:0} °C", g.Avg, g.Max));
            if (m.HottestDay is { } day) temps.Add(L.T("Día más caliente"), L.F("{0}, con {1:0} °C", day.ToString("dddd d", L.Culture), m.HottestTemp));
        }

        if (m.Programs.Count > 0)
        {
            var programs = Section("Programas que más consumieron");
            foreach (var p in m.Programs)
                programs.Add(L.T(p.Name), L.F("{0} entre los primeros · CPU {1:0} % · {2} de memoria", Hours(p.Hours), p.Cpu, Format.Bytes(p.MemoryMb * 1048576)));
        }

        if (m.Disks.Count > 0)
        {
            var disks = Section("Discos");
            foreach (var d in m.Disks)
            {
                var parts = new List<string>();
                if (d is { HealthStart: { } a, HealthEnd: { } b })
                    parts.Add(Math.Abs(a - b) < 1 ? L.F("Salud {0:0} %", b) : L.F("Salud {0:0} % → {1:0} %", a, b));
                if (d.WrittenTb is { } w) parts.Add(L.F("{0:0.00} TB escritos en el mes", w));
                if (d.TotalTb is { } total) parts.Add(L.F("{0:0.0} TB en total", total));
                disks.Add(d.Model, string.Join(" · ", parts));
            }
        }

        if (m.Battery is { } battery)
        {
            var section = Section("Batería");
            section.Add(L.T("A plena carga"), L.F("{0:0.0} Wh al empezar · {1:0.0} Wh al terminar (de diseño {2:0.0} Wh)", battery.StartWh, battery.EndWh, battery.DesignWh));
        }

        if (previous.Enough)
        {
            var versus = new MonthSection { Title = L.F("Comparado con {0}", MonthName(previous.Month)) };
            list.Add(versus);
            void Row(string name, double? before, double? now, Func<double, string> text)
            {
                if (before is { } a && now is { } b) versus.Add(L.T(name), L.F("{0} → {1}", text(a), text(b)));
            }
            Row("Horas registradas", previous.Hours, m.Hours, Hours);
            Row("Procesador, uso medio", previous.Cpu?.Avg, m.Cpu?.Avg, v => L.F("{0:0} %", v));
            Row("Memoria, uso medio", previous.Ram?.Avg, m.Ram?.Avg, v => L.F("{0:0} %", v));
            Row("Procesador, temperatura media", previous.CpuTemp?.Avg, m.CpuTemp?.Avg, v => L.F("{0:0} °C", v));
            Row("Procesador, temperatura máxima", previous.CpuTemp?.Max, m.CpuTemp?.Max, v => L.F("{0:0} °C", v));
            Row("Placa de video, temperatura media", previous.GpuTemp?.Avg, m.GpuTemp?.Avg, v => L.F("{0:0} °C", v));
        }
        return list;
    }

    // ---------------- copiar y guardar ----------------

    private string Text()
    {
        var sb = new StringBuilder();
        sb.AppendLine(L.F("SPECS OPTIMUS · Resumen de {0}", Month!.Name));
        foreach (var s in Sections)
        {
            sb.AppendLine().AppendLine(s.Title.ToUpper(L.Culture));
            foreach (var line in s.Lines) sb.AppendLine(line.HasName ? $"  {line.Name}: {line.Value}" : $"  - {line.Value}");
        }
        sb.AppendLine().AppendLine(L.T("Solo cuenta el tiempo en que SPECS OPTIMUS estuvo abierto."));
        return sb.ToString();
    }

    private void Copy()
    {
        try
        {
            System.Windows.Clipboard.SetText(Text());
            Status = L.T("Resumen copiado. Incluye nombres de programas: revisalo antes de compartirlo.");
        }
        catch (Exception ex)
        {
            Log.Warn($"Resumen del mes, copiar: {ex.Message}");
            Status = L.T("No se pudo copiar. Probá de nuevo.");
        }
    }

    private void Save()
    {
        if (System.Windows.MessageBox.Show(
                L.T("El resumen incluye los nombres de los programas que más usaste y de tus discos, que pueden decir cosas de vos. Revisalo antes de compartirlo. ¿Guardar?"),
                L.T("Guardar resumen"), MessageBoxButton.OKCancel, MessageBoxImage.Information) != MessageBoxResult.OK) return;
        var dlg = new Microsoft.Win32.SaveFileDialog
        {
            Title = L.T("Guardar resumen"),
            FileName = $"SPECS-OPTIMUS-{L.T("resumen")}-{MonthlyRules.Key(Month!.Month)}",
            DefaultExt = "txt",
            Filter = L.T("Texto") + " (*.txt)|*.txt",
        };
        if (dlg.ShowDialog() != true) return;
        try
        {
            File.WriteAllText(dlg.FileName, Text(), new UTF8Encoding(true));
            Status = L.T("Resumen guardado.");
        }
        catch (Exception ex)
        {
            Log.Warn($"Resumen del mes, guardar: {ex.Message}");
            Status = L.F("No se pudo guardar: {0}", ex.Message);
        }
    }
}
