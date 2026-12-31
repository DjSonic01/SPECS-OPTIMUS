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

/// <summary>Un bloque del Panel en «Personalizar».</summary>
public sealed class DashboardBlock : ObservableObject
{
    private readonly Action<DashboardBlock, bool> _show;
    private bool _isShown = true, _canHide = true, _canUp, _canDown;

    public DashboardBlock(string key, string title, Action<DashboardBlock, bool> show) { Key = key; Title = title; _show = show; }

    public string Key { get; }
    public string Title { get; }
    public bool IsShown { get => _isShown; set { if (value != _isShown) _show(this, value); } }
    /// <summary>El único que queda a la vista no se puede ocultar.</summary>
    public bool CanToggle { get => _canHide || !_isShown; }
    public bool CanUp { get => _canUp; private set => Set(ref _canUp, value); }
    public bool CanDown { get => _canDown; private set => Set(ref _canDown, value); }
    public string ShowName => L.F("Mostrar {0}", L.T(Title));
    public string UpName => L.F("Subir {0}", L.T(Title));
    public string DownName => L.F("Bajar {0}", L.T(Title));

    public void Update(bool shown, bool canHide, bool canUp, bool canDown)
    {
        _isShown = shown;
        _canHide = canHide;
        OnPropertyChanged(nameof(IsShown));
        OnPropertyChanged(nameof(CanToggle));
        CanUp = canUp;
        CanDown = canDown;
    }
}

public sealed class DashboardViewModel : ObservableObject
{
    private bool _isLoading = true;
    private double _score;
    private bool _hasScore;
    private string _greeting = "Hola";

    private ProgramPoller? _programs;

    public DashboardViewModel(LiveMonitorViewModel live)
    {
        Live = live;
        var titles = new Dictionary<string, string>
        {
            [DashboardRules.Live] = "En tiempo real", [DashboardRules.Cores] = "Núcleos del procesador", [DashboardRules.Gpu] = "Placa de video",
            [DashboardRules.Status] = "Estado", [DashboardRules.Programs] = "Consumo por programa", [DashboardRules.Disks] = "Espacio en disco",
            [DashboardRules.Hardware] = "Tu equipo",
        };
        _allBlocks = DashboardRules.Blocks.Select(k => new DashboardBlock(k, titles[k], Show)).ToList();
        ResetLayoutCommand = new RelayCommand(() => SetLayout(DashboardRules.Blocks, new HashSet<string>()), () => CanReset);
        CustomizeCommand = new RelayCommand(() => IsCustomizing = !IsCustomizing);
        ReadLayout();
    }

    // ---------------- «Personalizar» ----------------

    private readonly List<DashboardBlock> _allBlocks;
    private List<string> _order = new();
    private HashSet<string> _hidden = new();
    private bool _isCustomizing;
    private string _layoutNotice = "";

    /// <summary>Los bloques en el orden elegido.</summary>
    public ObservableCollection<DashboardBlock> Blocks { get; } = new();
    public IReadOnlyList<string> Order => _order;
    public bool IsHidden(string key) => _hidden.Contains(key);
    public bool NeedsLive => DashboardRules.NeedsLive(_hidden);
    public bool CanReset => !DashboardRules.IsDefault(_order, _hidden);
    public bool IsCustomizing { get => _isCustomizing; set => Set(ref _isCustomizing, value); }
    /// <summary>Lo último que se cambió, para el lector de pantalla.</summary>
    public string LayoutNotice { get => _layoutNotice; private set => Set(ref _layoutNotice, value); }
    /// <summary>Cambió el orden o lo que se ve.</summary>
    public event Action? LayoutChanged;
    public RelayCommand CustomizeCommand { get; }
    public RelayCommand ResetLayoutCommand { get; }

    public void Move(DashboardBlock block, int to)
    {
        var order = DashboardRules.Move(_order, block.Key, to);
        if (order.SequenceEqual(_order)) return;
        SetLayout(order, _hidden);
        LayoutNotice = L.F("{0}: posición {1} de {2}", L.T(block.Title), _order.IndexOf(block.Key) + 1, _order.Count);
    }

    private void Show(DashboardBlock block, bool show)
    {
        var hidden = _hidden.ToHashSet();
        if (show) hidden.Remove(block.Key);
        else if (DashboardRules.CanHide(hidden, block.Key)) hidden.Add(block.Key);
        SetLayout(_order, hidden);
    }

    private void SetLayout(IReadOnlyList<string> order, IEnumerable<string> hidden)
    {
        var st = AppSettings.Current;
        var o = DashboardRules.Order(order);
        var h = DashboardRules.Hidden(hidden, o);
        // de fábrica no se guarda nada: así un cambio de orden en una versión nueva llega igual
        st.DashboardOrder = o.SequenceEqual(DashboardRules.Blocks) ? new() : o;
        st.DashboardHidden = o.Where(h.Contains).ToList();
        st.Save();
        ReadLayout();
        if (_active) SetPrograms(true);
        LayoutChanged?.Invoke();
    }

    private void ReadLayout()
    {
        _order = DashboardRules.Order(AppSettings.Current.DashboardOrder);
        _hidden = DashboardRules.Hidden(AppSettings.Current.DashboardHidden, _order);
        for (int i = 0; i < _order.Count; i++)
        {
            var block = _allBlocks.First(b => b.Key == _order[i]);
            int at = Blocks.IndexOf(block);
            if (at < 0) Blocks.Insert(i, block);
            else if (at != i) Blocks.Move(at, i);
            block.Update(!_hidden.Contains(block.Key), DashboardRules.CanHide(_hidden, block.Key), i > 0, i < _order.Count - 1);
        }
        OnPropertyChanged(nameof(CanReset));
        ResetLayoutCommand.RaiseCanExecuteChanged();
    }

    public ObservableCollection<TopProgram> TopPrograms { get; } = new();
    /// <summary>La sección que se abre al tocar la tarjeta.</summary>
    public NavItem? ProgramsTarget { get; set; }
    private bool _hasPrograms;
    public bool HasPrograms { get => _hasPrograms; private set => Set(ref _hasPrograms, value); }

    private bool _active;

    /// <summary>Los tres programas se calculan sólo con el Panel a la vista y su bloque sin ocultar, cada 3 s.</summary>
    public void SetActive(bool active)
    {
        _active = active;
        SetPrograms(active);
    }

    private void SetPrograms(bool active)
    {
        if (!active || !DashboardRules.NeedsPrograms(_hidden)) { _programs?.Stop(); return; }
        _programs ??= new ProgramPoller(new Services.ProgramUsageService(), TimeSpan.FromSeconds(3), ShowPrograms);
        if (_programs.IsRunning) return;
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
