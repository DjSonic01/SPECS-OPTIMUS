using System.Collections.ObjectModel;
using Specs.Controls;
using Specs.Core;
using Specs.Models;

namespace Specs.ViewModels;

public sealed class DashboardCard
{
    public string Title { get; init; } = "";
    public string Value { get; init; } = "";
    public string Sub { get; init; } = "";
    public string Glyph { get; init; } = "";
    public Severity Severity { get; init; } = Severity.None;
    public NavItem? Target { get; init; }
}

/// <summary>Uno de los tres programas que más usan el equipo.</summary>
public sealed class TopProgram
{
    public string Name { get; init; } = "";
    public string Detail { get; init; } = "";
}

public sealed class VolumeUsage
{
    public string Letter { get; init; } = "";
    public string Title { get; init; } = "";
    public string UsedText { get; init; } = "";
    public string FreeText { get; init; } = "";
    public double UsedPercent { get; init; }
    public Severity Severity => UsedPercent >= 90 ? Severity.Critical : UsedPercent >= 75 ? Severity.Warning : Severity.Good;
    public List<ChartSlice> Slices { get; init; } = new();
}

public sealed class DashboardViewModel : ObservableObject
{
    private bool _isLoading = true;
    private double _score;
    private bool _hasScore;
    private string _greeting = "Hola";

    private ProgramPoller? _programs;

    public DashboardViewModel(LiveMonitorViewModel live) => Live = live;

    public ObservableCollection<TopProgram> TopPrograms { get; } = new();
    /// <summary>La sección que se abre al tocar la tarjeta.</summary>
    public NavItem? ProgramsTarget { get; set; }
    private bool _hasPrograms;
    public bool HasPrograms { get => _hasPrograms; private set => Set(ref _hasPrograms, value); }

    /// <summary>Los tres programas se calculan sólo con el Panel a la vista, cada 3 s.</summary>
    public void SetActive(bool active)
    {
        if (!active) { _programs?.Stop(); return; }
        _programs ??= new ProgramPoller(new Services.ProgramUsageService(), TimeSpan.FromSeconds(3), ShowPrograms);
        _samples = 0;
        _programs.Start();
    }

    private int _samples;

    private void ShowPrograms(Services.ProgramSample s)
    {
        // la primera muestra todavía no tiene con qué comparar
        if (_samples++ == 0) return;
        TopPrograms.Clear();
        foreach (var p in ProgramUsageRules.Top(s.Programs, 3, s.TotalMemory, s.DiskBusy))
            TopPrograms.Add(new TopProgram { Name = p.Name, Detail = L.F("CPU {0:0} % · {1}", p.Cpu, Format.Bytes((double)p.MemoryBytes)) });
        HasPrograms = true;
    }

    public LiveMonitorViewModel Live { get; }
    /// <summary>Mostrar el desglose por núcleo debajo de los medidores.</summary>
    public bool ShowCores
    {
        get => AppSettings.Current.DashboardShowCores;
        set { AppSettings.Current.DashboardShowCores = value; AppSettings.Current.Save(); OnPropertyChanged(); }
    }
    /// <summary>Mostrar la temperatura por zona de la placa de video.</summary>
    public bool ShowGpuZones
    {
        get => AppSettings.Current.DashboardShowGpuZones;
        set { AppSettings.Current.DashboardShowGpuZones = value; AppSettings.Current.Save(); OnPropertyChanged(); }
    }
    public ObservableCollection<DashboardCard> Cards { get; } = new();
    public ObservableCollection<DashboardCard> HealthCards { get; } = new();
    public ObservableCollection<VolumeUsage> Volumes { get; } = new();

    public bool IsLoading { get => _isLoading; set => Set(ref _isLoading, value); }
    public string Greeting { get => _greeting; set => Set(ref _greeting, value); }
    public string Today => L.Lang switch
    {
        "en" => DateTime.Now.ToString("dddd, MMMM d, yyyy", L.Culture),
        "pt" => DateTime.Now.ToString("dddd, d 'de' MMMM 'de' yyyy", L.Culture),
        _ => DateTime.Now.ToString("dddd d 'de' MMMM 'de' yyyy", new System.Globalization.CultureInfo("es")),
    };

    public double Score { get => _score; private set => Set(ref _score, value); }
    public bool HasScore { get => _hasScore; private set => Set(ref _hasScore, value); }
    public string ScoreText => HasScore ? $"{Score:0}" : "…";
    public string ScoreLabel => !HasScore ? "Calculando" : Score >= 85 ? "Excelente" : Score >= 65 ? "Bueno" : Score >= 40 ? "Mejorable" : "Crítico";

    public void SetScore(double score)
    {
        HasScore = true;
        Score = score;
        OnPropertyChanged(nameof(ScoreText));
        OnPropertyChanged(nameof(ScoreLabel));
    }

    public void SetCards(IEnumerable<DashboardCard> info, IEnumerable<DashboardCard> health)
    {
        Cards.Clear();
        foreach (var c in info) Cards.Add(c);
        HealthCards.Clear();
        foreach (var c in health) HealthCards.Add(c);
        IsLoading = false;
    }

    public void SetVolumes(IEnumerable<VolumeInfo> volumes)
    {
        Volumes.Clear();
        foreach (var v in volumes.Where(v => v.TotalBytes > 0).OrderBy(v => v.DriveLetter))
        {
            var sev = v.UsedPercent >= 90 ? "Chart4Brush" : v.UsedPercent >= 75 ? "Chart3Brush" : "Chart1Brush";
            Volumes.Add(new VolumeUsage
            {
                Letter = v.DriveLetter,
                Title = string.IsNullOrWhiteSpace(v.Label) ? L.F("Disco local ({0})", v.DriveLetter) : $"{v.Label} ({v.DriveLetter})",
                UsedPercent = v.UsedPercent,
                UsedText = L.F("{0} usados de {1}", Format.Bytes(v.UsedBytes), Format.Bytes(v.TotalBytes)),
                FreeText = L.F("{0} libres · {1}", Format.Bytes(v.FreeBytes), v.FileSystem),
                Slices = new()
                {
                    new ChartSlice { Label = "Usado", Value = v.UsedBytes, ColorKey = sev },
                    new ChartSlice { Label = "Libre", Value = v.FreeBytes, ColorKey = "LineBrush" },
                }
            });
        }
    }
}
