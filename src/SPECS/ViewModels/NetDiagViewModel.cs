using System.Collections.ObjectModel;
using System.IO;
using Microsoft.Win32;
using Specs.Controls;
using Specs.Core;
using Specs.Services;

namespace Specs.ViewModels;

/// <summary>Los últimos valores de un tramo, para el gráfico en vivo. Los huecos (NaN) cortan la línea.</summary>
public sealed class RollingSeries : IChartSeries
{
    public const int Window = 120;
    private readonly List<double> _v = new(Enumerable.Repeat(double.NaN, Window));
    public RollingSeries(string name, string colorKey) { Name = name; ColorKey = colorKey; }
    public string Name { get; }
    public string ColorKey { get; }
    public IReadOnlyList<double> Values => _v;
    public int Count => _v.Count;
    public void Add(double v) { _v.RemoveAt(0); _v.Add(v < 0 ? double.NaN : v); }
    public void Clear() { _v.Clear(); _v.AddRange(Enumerable.Repeat(double.NaN, Window)); }
}

public sealed record NetRow(string Name, string ColorKey, string Average, string Max, string Jitter, string Loss);
public sealed record NetCutRow(string Time, string Channel, string Duration);

/// <summary>Sistema → Red → Diagnóstico.</summary>
public sealed class NetDiagViewModel : ObservableObject
{
    private static readonly (string Label, int Minutes)[] Lengths = { ("1 minuto", 1), ("10 minutos", 10), ("60 minutos", 60) };
    private readonly List<NetSample> _samples = new();
    private CancellationTokenSource? _cts;
    private string _length = Lengths[0].Label, _status = "", _verdict = "", _notes = "", _message = "";
    private bool _running, _wifi;
    private int _version, _minutes = 1, _cutCount;
    private double _lastDns = double.NaN;
    private Models.Severity _verdictSeverity;

    public string[] Durations { get; } = Lengths.Select(l => l.Label).ToArray();
    public string Duration { get => _length; set { if (value is not null) Set(ref _length, value); } }
    public bool IsRunning
    {
        get => _running;
        private set { if (Set(ref _running, value)) { OnPropertyChanged(nameof(IsIdle)); OnPropertyChanged(nameof(CanSave)); } }
    }
    public bool IsIdle => !IsRunning;
    public bool HasData => _samples.Count > 0;
    public bool CanSave => HasData && !IsRunning;
    public string Status { get => _status; private set => Set(ref _status, value); }
    public string Verdict { get => _verdict; private set => Set(ref _verdict, value); }
    public Models.Severity VerdictSeverity { get => _verdictSeverity; private set => Set(ref _verdictSeverity, value); }
    public string Notes { get => _notes; private set => Set(ref _notes, value); }
    public string Message { get => _message; private set => Set(ref _message, value); }

    public RollingSeries RouterSeries { get; } = new("Router", "Chart1Brush");
    public RollingSeries InternetSeries { get; } = new("Internet", "Chart2Brush");
    public RollingSeries DnsSeries { get; } = new("DNS", "SevWarningBrush");
    public IReadOnlyList<RollingSeries> Series => new[] { RouterSeries, InternetSeries, DnsSeries };
    public int Version { get => _version; private set => Set(ref _version, value); }

    public ObservableCollection<NetRow> Rows { get; } = new();
    public ObservableCollection<NetCutRow> Cuts { get; } = new();
    public bool HasCuts => Cuts.Count > 0;

    public RelayCommand StartCommand { get; }
    public RelayCommand StopCommand { get; }
    public RelayCommand SaveCommand { get; }

    public NetDiagViewModel()
    {
        StartCommand = new RelayCommand(async () => await RunAsync());
        StopCommand = new RelayCommand(() => _cts?.Cancel());
        SaveCommand = new RelayCommand(Save);
    }

    private async Task RunAsync()
    {
        if (IsRunning) return;
        _minutes = Lengths.First(l => l.Label == Duration).Minutes;
        var cts = _cts = new CancellationTokenSource();
        _samples.Clear(); _cutCount = 0; _lastDns = double.NaN;
        foreach (var s in Series) s.Clear();
        Rows.Clear(); Cuts.Clear(); Verdict = ""; Notes = ""; Message = "";
        IsRunning = true;
        OnPropertyChanged(nameof(HasData)); OnPropertyChanged(nameof(HasCuts));
        Status = L.T("Preparando la prueba…");
        var samples = new Progress<NetSample>(s => { if (cts == _cts && !cts.IsCancellationRequested) Add(s); });
        var target = new Progress<NetTarget>(t => { if (cts == _cts) _wifi = t.Wifi; });
        string end;
        try
        {
            var duration = TimeSpan.FromMinutes(_minutes);
            await Task.Run(() => NetDiagService.RunAsync(duration, samples, target, cts.Token), cts.Token);
            end = "Prueba terminada.";
        }
        catch (OperationCanceledException) { end = "Prueba detenida."; }
        catch (Exception ex) { Log.Warn($"Network diagnosis: {ex.Message}"); end = "La prueba se interrumpió por un error."; }
        await System.Windows.Threading.Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.Background);   // que lleguen las últimas muestras
        Status = L.T(end);
        IsRunning = false;
        Refresh();
    }

    private void Add(NetSample s)
    {
        _samples.Add(s);
        if (!double.IsNaN(s.Dns)) _lastDns = s.Dns;
        RouterSeries.Add(s.Router); InternetSeries.Add(s.Internet); DnsSeries.Add(_lastDns);
        Version++;
        if (_samples.Count == 1) OnPropertyChanged(nameof(HasData));
        if (IsRunning) Status = L.F("Probando… {0} de {1}", Clock(_samples.Count), Clock(_minutes * 60));
        Refresh();
    }

    private static string Clock(int seconds) => $"{seconds / 60}:{seconds % 60:00}";

    private void Refresh()
    {
        if (_samples.Count == 0) return;
        var r = NetDiagRules.Analyze(_samples, _wifi);
        Verdict = ProblemCard.Tr(r.Verdict);
        VerdictSeverity = r.Level switch
        {
            NetLevel.Good => Models.Severity.Excellent, NetLevel.Warning => Models.Severity.Warning,
            NetLevel.Bad => Models.Severity.Critical, _ => Models.Severity.None,
        };
        Notes = string.Join("\n", r.Notes.Select(ProblemCard.Tr));

        var rows = new[] { Row(NetChannel.Router, r.Router, "Chart1Brush"), Row(NetChannel.Internet, r.Internet, "Chart2Brush"), Row(NetChannel.Dns, r.Dns, "SevWarningBrush") };
        for (int i = 0; i < rows.Length; i++)
            if (i >= Rows.Count) Rows.Add(rows[i]); else if (Rows[i] != rows[i]) Rows[i] = rows[i];

        // la lista se rearma solo cuando cambió algo (el corte en curso crece a cada segundo)
        var cuts = r.Cuts.Reverse().Select(c => new NetCutRow(c.Start.ToString("HH:mm:ss"), L.T(NetDiagRules.ChannelName(c.Channel)),
            c.Ongoing && IsRunning ? L.F("{0:0} s, sigue", c.Duration.TotalSeconds) : $"{c.Duration.TotalSeconds:0} s")).ToList();
        if (cuts.Count != _cutCount || !cuts.SequenceEqual(Cuts))
        {
            Cuts.Clear();
            foreach (var c in cuts) Cuts.Add(c);
            _cutCount = cuts.Count;
            OnPropertyChanged(nameof(HasCuts));
        }
    }

    private static NetRow Row(NetChannel c, ChannelStats s, string color)
    {
        bool any = s.Sent > s.Lost;
        string Ms(double v) => any ? $"{v:0} ms" : "—";
        return new(L.T(NetDiagRules.ChannelName(c)), color, Ms(s.Average), Ms(s.Max), Ms(s.Jitter), s.Sent == 0 ? "—" : $"{s.LossPercent:0.#} %");
    }

    private void Save()
    {
        if (!CanSave) return;
        var dlg = new SaveFileDialog
        {
            Title = L.T("Guardar informe"),
            FileName = $"SPECS-OPTIMUS-red-{_samples[0].Time:yyyyMMdd-HHmm}",
            Filter = L.T("Texto (*.txt)|*.txt")
        };
        if (dlg.ShowDialog() != true) return;
        try
        {
            File.WriteAllText(dlg.FileName, NetDiagRules.Report(_samples, _wifi, ProblemCard.Tr), System.Text.Encoding.UTF8);
            Message = L.F("Informe guardado: {0}", dlg.FileName);
        }
        catch (Exception ex) { Message = L.F("No se pudo guardar el informe: {0}", ex.Message); }
    }
}
