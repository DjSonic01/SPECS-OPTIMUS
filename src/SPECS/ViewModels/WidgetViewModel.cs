using System.Collections.ObjectModel;
using System.ComponentModel;
using Specs.Core;

namespace Specs.ViewModels;

/// <summary>Fila del widget flotante.</summary>
public sealed class WidgetRow : ObservableObject, Specs.Controls.IRingItem
{
    private string _value = "—";
    private double _percent;
    public string Key { get; init; } = "";
    public string Glyph { get; init; } = "";
    public LiveSeries? Series { get; init; }
    public bool IsTemp { get; init; }
    public string Value { get => _value; set { if (Set(ref _value, value)) OnPropertyChanged(nameof(ShortValue)); } }
    private System.Windows.Media.Brush? _custom;
    /// <summary>Color elegido por el usuario para este gráfico (null = automático según la carga).</summary>
    public System.Windows.Media.Brush? CustomBrush { get => _custom; set => Set(ref _custom, value); }
    private System.Windows.Media.Brush? _resolved;
    /// <summary>Color final del gráfico (personalizado o automático según la carga).</summary>
    public System.Windows.Media.Brush? ResolvedBrush { get => _resolved; set => Set(ref _resolved, value); }
    public double Percent { get => _percent; set => Set(ref _percent, value); }
    public bool HasChart => Series is not null;
    /// <summary>La hora se dibuja como reloj: sin barras ni medidores de porcentaje.</summary>
    public bool IsClock => Key == "Hora";
    private string? _hint;
    /// <summary>Explicación al pasar el mouse (por ejemplo, qué falta para leer la temperatura real).</summary>
    public string? Hint { get => _hint; set => Set(ref _hint, value); }
    private string _date = "";
    /// <summary>Fecha corta que acompaña a la hora («mié 16/12»).</summary>
    public string DateText { get => _date; set => Set(ref _date, value); }
    private double _valueFactor = 1, _labelFactor = 1;
    /// <summary>Multiplicador del tamaño del texto (fuente elegida × tamaño general × tamaño de este elemento).</summary>
    public double ValueFactor { get => _valueFactor; set => Set(ref _valueFactor, value); }
    public double LabelFactor { get => _labelFactor; set => Set(ref _labelFactor, value); }
    public bool HasPercent => Key is not ("Red" or "Hora" or "Apagado" or "Núcleos CPU" or "Zonas GPU");
    /// <summary>Desglose de los núcleos de la CPU (uso y temperatura de cada uno).</summary>
    public bool IsCores => Key == "Núcleos CPU";
    /// <summary>Se dibuja un medidor (la hora y los núcleos tienen su propia vista).</summary>
    public bool ShowGauge => !IsClock && !IsCores && !IsZones;
    /// <summary>Temperatura por zona de la placa de video (o uso de cada motor de la GPU).</summary>
    public bool IsZones => Key == "Zonas GPU";
    private System.Collections.ObjectModel.ObservableCollection<GpuZoneItem>? _zones;
    /// <summary>Zonas (o motores) de la placa principal; cambia si se elige otro modo o aparece la placa.</summary>
    public System.Collections.ObjectModel.ObservableCollection<GpuZoneItem>? Zones { get => _zones; set => Set(ref _zones, value); }
    public System.Collections.ObjectModel.ObservableCollection<CoreItem>? Cores { get; init; }
    public double GaugeMax => IsTemp ? 105 : 100;
    /// <summary>Valor corto para dentro del medidor circular.</summary>
    public string ShortValue => Key switch
    {
        "Red" => Value.Replace(" Mbps", "").Split("  ")[0].Replace("↓ ", "↓"),
        "Apagado" => Value.Split(" · ")[^1],
        "Puntaje" => Value.Replace(" / 100", ""),
        _ => Value.Replace(" / ", "/"),
    };
}

/// <summary>Opción seleccionable en Apariencia → Widget.</summary>
public sealed class WidgetOption : ObservableObject
{
    private bool _isOn;
    private readonly Action _changed;
    private readonly IWidgetConfig Cfg;
    private readonly Action? _sizeChanged;
    public WidgetOption(string name, string glyph, bool on, Action changed, IWidgetConfig cfg, Action? sizeChanged = null)
    { Name = name; Glyph = glyph; _isOn = on; _changed = changed; Cfg = cfg; _sizeChanged = sizeChanged; }

    /// <summary>Tamaño del texto de este elemento en el widget (50 a 250 %).</summary>
    public double SizePercent
    {
        get => (Cfg.WidgetItemSizes ??= new()).TryGetValue(Name, out var v) ? Math.Clamp(v, 50, 250) : 100;
        set
        {
            double v = Math.Round(Math.Clamp(value, 50, 250) / 5) * 5;
            Cfg.WidgetItemSizes ??= new();
            if (v == 100) Cfg.WidgetItemSizes.Remove(Name); else Cfg.WidgetItemSizes[Name] = v;
            AppSettings.Current.Save();
            OnPropertyChanged(); OnPropertyChanged(nameof(SizeText));
            _sizeChanged?.Invoke();
        }
    }
    public string SizeText => $"{SizePercent:0} %";
    public string Name { get; }
    public string Glyph { get; }
    public bool IsOn { get => _isOn; set { if (Set(ref _isOn, value)) _changed(); } }

    public string[] ColorNames => WidgetViewModel.ColorPalette.Select(c => c.Name).ToArray();

    public string ColorName
    {
        get => Cfg.WidgetColors.TryGetValue(Name, out var c) ? c : "Automático";
        set
        {
            if (value == "Automático") Cfg.WidgetColors.Remove(Name);
            else Cfg.WidgetColors[Name] = value;
            AppSettings.Current.Save();
            OnPropertyChanged();
            _changed();
        }
    }
}

/// <summary>Widget transparente y flotante para el escritorio con datos elegidos del Panel.</summary>
public sealed class WidgetViewModel : ObservableObject
{
    private readonly LiveMonitorViewModel _live;
    private readonly DashboardViewModel _dash;
    private Views.DesktopWidget? _window;

    public static readonly (string Name, string Glyph)[] AllItems =
    {
        ("CPU", ""), ("RAM", ""), ("GPU", ""), ("Disco", ""),
        ("Temp. CPU", ""), ("Temp. GPU", ""), ("Red", ""),
        ("Batería", ""), ("Puntaje", ""), ("Hora", ""),
        ("Apagado", "\uE7E8"),
        ("Núcleos CPU", ""), ("Zonas GPU", ""),
    };

    public ObservableCollection<WidgetOption> Options { get; } = new();
    public ObservableCollection<WidgetRow> Rows { get; } = new();

    /// <summary>Configuración de este widget: la del principal (AppSettings) o la de un widget adicional.</summary>
    public IWidgetConfig Cfg { get; }

    /// <summary>Nombre para mostrar en el selector de widgets.</summary>
    public string Title
    {
        get => Cfg is WidgetConfig w ? w.Name : "Widget principal";
        set { if (Cfg is WidgetConfig w && !string.IsNullOrWhiteSpace(value)) { w.Name = value.Trim(); AppSettings.Current.Save(); OnPropertyChanged(); } }
    }
    public bool IsExtra => Cfg is WidgetConfig;

    public WidgetViewModel(LiveMonitorViewModel live, DashboardViewModel dash, IWidgetConfig? cfg = null)
    {
        Cfg = cfg ?? AppSettings.Current;
        _live = live;
        _dash = dash;
        foreach (var o in ApplyOrder(DefaultOptions(), Cfg.WidgetOrder)) Options.Add(o);
        MoveUpCommand = new RelayCommand<WidgetOption>(o => { if (o is not null) Move(o, -1); });
        MoveDownCommand = new RelayCommand<WidgetOption>(o => { if (o is not null) Move(o, +1); });
        ResetOrderCommand = new RelayCommand(ResetOrder);
        RebuildRows();
        _live.PropertyChanged += OnLiveChanged;
        ToggleCommand = new RelayCommand(() => IsEnabled = !IsEnabled, () => !SafeMode.Active);
        CloseCommand = new RelayCommand(() => IsEnabled = false);
        Services.ThemeService.ThemeChanged += RaiseTextBrushes;
        Services.PowerScheduleService.Instance.Changed += Refresh;
        LockCommand = new RelayCommand(() => IsLocked = !IsLocked);
    }

    // ---------- orden de los elementos ----------

    /// <summary>Elementos encendidos, en el orden en que aparecen en el widget (para la lista de «Orden»).</summary>
    public ObservableCollection<WidgetOption> ShownOptions { get; } = new();
    public RelayCommand<WidgetOption> MoveUpCommand { get; }
    public RelayCommand<WidgetOption> MoveDownCommand { get; }
    public RelayCommand ResetOrderCommand { get; }

    /// <summary>Orden de las unidades que respeta el orden manual (arrastrar / flechas).</summary>
    public const string ManualDiskSort = "Personalizado (tu orden)";

    private List<WidgetOption> DefaultOptions()
    {
        var list = new List<WidgetOption>();
        foreach (var (n, g) in AllItems)
        {
            list.Add(new WidgetOption(n, g, Cfg.WidgetItems.Contains(n), OnOptionsChanged, Cfg, ApplyFontFactors));
            if (n == "Disco")
                foreach (var ds in _live.DriveSeries.OrderBy(d => d.Letter))
                    list.Add(new WidgetOption(ds.Name, "\uEDA2", Cfg.WidgetItems.Contains(ds.Name), OnOptionsChanged, Cfg, ApplyFontFactors));
        }
        return list;
    }

    /// <summary>
    /// Aplica el orden guardado. Los elementos nuevos (por ejemplo, una unidad que se conectó después)
    /// se ubican justo después del elemento que los precede en el orden original.
    /// </summary>
    private static List<WidgetOption> ApplyOrder(List<WidgetOption> defaults, List<string>? order)
        => ListOrder.Apply(defaults, o => o.Name, order);

    private static bool IsDrive(WidgetOption o) => o.Name.StartsWith("Disco ") && o.Name.Length == 8;

    /// <summary>Sube o baja un elemento un lugar entre los que se muestran.</summary>
    public void Move(WidgetOption o, int delta)
    {
        var shown = Options.Where(x => x.IsOn).ToList();
        int i = shown.IndexOf(o), j = i + delta;
        if (i < 0 || j < 0 || j >= shown.Count) return;
        MoveTo(o, shown[j]);
    }

    /// <summary>Mueve un elemento al lugar de otro (arrastrar y soltar).</summary>
    public void MoveTo(WidgetOption source, WidgetOption target)
    {
        if (ReferenceEquals(source, target)) return;
        int from = Options.IndexOf(source), to = Options.IndexOf(target);
        if (from < 0 || to < 0) return;
        Options.Move(from, to);
        if ((IsDrive(source) || IsDrive(target)) && DiskSort != ManualDiskSort)
        {
            Cfg.WidgetDiskSort = ManualDiskSort;   // ordenar a mano una unidad pasa al orden personalizado
            OnPropertyChanged(nameof(DiskSort));
        }
        SaveOrder();
        RebuildRows();
    }

    private void ResetOrder()
    {
        var byName = Options.ToDictionary(o => o.Name);
        var defaults = DefaultOptions().Select(d => byName.TryGetValue(d.Name, out var o) ? o : d).ToList();
        for (int i = 0; i < defaults.Count; i++)
        {
            int cur = Options.IndexOf(defaults[i]);
            if (cur < 0) Options.Insert(i, defaults[i]);
            else if (cur != i) Options.Move(cur, i);
        }
        Cfg.WidgetOrder = new List<string>();
        if (DiskSort == ManualDiskSort) { Cfg.WidgetDiskSort = DriveSort.Options[0]; OnPropertyChanged(nameof(DiskSort)); }
        AppSettings.Current.Save();
        RebuildRows();
    }

    private void SaveOrder()
    {
        Cfg.WidgetOrder = Options.Select(o => o.Name).ToList();
        Cfg.WidgetItems = Options.Where(o => o.IsOn).Select(o => o.Name).ToList();
        AppSettings.Current.Save();
    }

    private void RefreshShown()
    {
        var want = Options.Where(o => o.IsOn).ToList();
        if (want.SequenceEqual(ShownOptions)) return;
        ShownOptions.Clear();
        foreach (var o in want) ShownOptions.Add(o);
    }

    public RelayCommand ToggleCommand { get; }
    public RelayCommand CloseCommand { get; }
    public RelayCommand LockCommand { get; }

    public bool IsEnabled
    {
        get => Cfg.WidgetEnabled;
        set
        {
            Cfg.WidgetEnabled = value;
            AppSettings.Current.Save();
            OnPropertyChanged();
            OnPropertyChanged(nameof(ToggleText));
            Sync();
        }
    }

    public string ToggleText => IsEnabled ? "Ocultar widget" : "Mostrar widget";

    /// <summary>true = siempre encima de las ventanas; false = sólo sobre el escritorio (detrás de todo).</summary>
    public bool IsTopmost
    {
        get => Cfg.WidgetMode == "encima";
        set
        {
            Cfg.WidgetMode = value ? "encima" : "escritorio";
            AppSettings.Current.Save();
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsDesktopMode));
            _window?.ApplyMode();
        }
    }

    public bool IsDesktopMode
    {
        get => !IsTopmost;
        set => IsTopmost = !value;
    }

    public RelayCommand OpenMainCommand { get; } = new(() =>
    {
        var w = System.Windows.Application.Current.MainWindow;
        if (w is null) return;
        if (w.WindowState == System.Windows.WindowState.Minimized) w.WindowState = System.Windows.WindowState.Normal;
        w.Activate();
    });

    public bool IsLocked
    {
        get => Cfg.WidgetLocked;
        set { Cfg.WidgetLocked = value; AppSettings.Current.Save(); OnPropertyChanged(); OnPropertyChanged(nameof(LockGlyph)); OnPropertyChanged(nameof(CanResize)); }
    }

    /// <summary>Con la posición bloqueada tampoco se puede cambiar el tamaño.</summary>
    public bool CanResize => !IsLocked;

    public string LockGlyph => IsLocked ? "" : "";

    public double WidgetOpacity
    {
        get => Cfg.WidgetOpacity;
        set { Cfg.WidgetOpacity = Math.Clamp(value, 0, 1); AppSettings.Current.Save(); OnPropertyChanged(); OnPropertyChanged(nameof(OpacityText)); }
    }

    public string OpacityText => L.F("{0:0} % de opacidad del fondo", WidgetOpacity * 100);

    public static readonly (string Name, string Hex)[] ColorPalette =
    {
        ("Automático", ""), ("Celeste", "#38BDF8"), ("Azul", "#3B82F6"), ("Violeta", "#A855F7"), ("Rosa", "#EC4899"),
        ("Rojo", "#EF4444"), ("Naranja", "#F97316"), ("Amarillo", "#EAB308"), ("Verde", "#22C55E"),
        ("Turquesa", "#2DD4BF"), ("Blanco", "#FFFFFF"), ("Gris", "#9CA3AF"), ("Negro", "#111111"),
    };

    public static System.Windows.Media.Brush? BrushFor(string colorName)
    {
        var hex = ColorPalette.FirstOrDefault(c => c.Name == colorName).Hex;
        if (string.IsNullOrEmpty(hex)) return null;
        var b = new System.Windows.Media.SolidColorBrush((System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(hex));
        b.Freeze();
        return b;
    }

    // ---------- Fuentes ----------
    public string[] FontNames => FontCatalog.Names;

    private static System.Windows.Media.FontFamily Resolve(string name)
        => name == FontCatalog.ThemeDefault
            ? (System.Windows.Application.Current.TryFindResource("UiFont") as System.Windows.Media.FontFamily) ?? new("Segoe UI")
            : FontCatalog.Get(name);

    /// <summary>Fuente de los valores.</summary>
    public string FontName
    {
        get => FontCatalog.IsKnown(Cfg.WidgetFont) ? Cfg.WidgetFont : FontCatalog.ThemeDefault;
        set { Cfg.WidgetFont = value; AppSettings.Current.Save(); RaiseFonts(); }
    }

    /// <summary>Fuente de las etiquetas (CPU, RAM…).</summary>
    public string LabelFontName
    {
        get => FontCatalog.IsKnown(Cfg.WidgetLabelFont) ? Cfg.WidgetLabelFont : FontCatalog.ThemeDefault;
        set { Cfg.WidgetLabelFont = value; AppSettings.Current.Save(); RaiseFonts(); }
    }

    /// <summary>Fuente del nombre de PC / usuario del encabezado.</summary>
    public string ExtraFontName
    {
        get => FontCatalog.IsKnown(Cfg.WidgetExtraFont) ? Cfg.WidgetExtraFont : FontCatalog.ThemeDefault;
        set { Cfg.WidgetExtraFont = value; AppSettings.Current.Save(); RaiseFonts(); }
    }

    public double ExtraFontSize
    {
        get => Math.Clamp(Cfg.WidgetExtraSize, 8, 28);
        set { Cfg.WidgetExtraSize = Math.Round(Math.Clamp(value, 8, 28)); AppSettings.Current.Save(); RaiseFonts(); }
    }

    /// <summary>Tamaño general del texto de los valores (50 a 250 %).</summary>
    public double ValueSizePercent
    {
        get => Cfg.WidgetValueSize <= 0 ? 100 : Math.Clamp(Cfg.WidgetValueSize, 50, 250);
        set { Cfg.WidgetValueSize = Math.Round(Math.Clamp(value, 50, 250) / 5) * 5; AppSettings.Current.Save(); OnPropertyChanged(); OnPropertyChanged(nameof(ValueSizeText)); ApplyFontFactors(); }
    }
    /// <summary>Tamaño general del texto de las etiquetas (50 a 250 %).</summary>
    public double LabelSizePercent
    {
        get => Cfg.WidgetLabelSize <= 0 ? 100 : Math.Clamp(Cfg.WidgetLabelSize, 50, 250);
        set { Cfg.WidgetLabelSize = Math.Round(Math.Clamp(value, 50, 250) / 5) * 5; AppSettings.Current.Save(); OnPropertyChanged(); OnPropertyChanged(nameof(LabelSizeText)); ApplyFontFactors(); }
    }
    public string ValueSizeText => $"{ValueSizePercent:0} %";
    public string LabelSizeText => $"{LabelSizePercent:0} %";
    public RelayCommand ResetSizesCommand => new(() =>
    {
        Cfg.WidgetItemSizes?.Clear();
        ValueSizePercent = 100; LabelSizePercent = 100;
        foreach (var o in Options) o.SizePercent = 100;
    });

    /// <summary>
    /// Calcula el tamaño del texto de cada fila. Todo está medido sobre el widget al 100 %: si el widget se agranda o achica,
    /// el texto lo acompaña en la misma proporción.
    /// </summary>
    private void ApplyFontFactors()
    {
        double vf = FontCatalog.Scale(FontName) * ValueSizePercent / 100, lf = FontCatalog.Scale(LabelFontName) * LabelSizePercent / 100;
        var sizes = Options.ToDictionary(o => o.Name, o => o.SizePercent / 100);
        foreach (var r in Rows)
        {
            double item = sizes.TryGetValue(r.Key, out var s) ? s : 1;
            r.ValueFactor = vf * item;
            r.LabelFactor = lf * item;
        }
        double cores = sizes.TryGetValue("Núcleos CPU", out var cs) ? cs : 1;
        CoreLabelSize = 9.5 * lf * cores;
        CoreValueSize = 9.5 * vf * cores;
        double zones = sizes.TryGetValue("Zonas GPU", out var zs) ? zs : 1;
        ZoneLabelSize = 9.5 * lf * zones;
        ZoneValueSize = 9.5 * vf * zones;
        RingVersion++;
    }

    public System.Windows.Media.FontFamily WidgetFontFamily => Resolve(FontName);
    public System.Windows.Media.FontFamily LabelFontFamily => Resolve(LabelFontName);
    public System.Windows.Media.FontFamily ExtraFontFamily => Resolve(ExtraFontName);
    public double FontScale => FontCatalog.Scale(FontName);
    public double LabelFontSize => 12 * FontCatalog.Scale(LabelFontName);
    public double ExtraEffectiveSize => ExtraFontSize * FontCatalog.Scale(ExtraFontName);

    private void RaiseFonts()
    {
        foreach (var n in new[] { nameof(FontName), nameof(LabelFontName), nameof(ExtraFontName), nameof(ExtraFontSize),
                                  nameof(WidgetFontFamily), nameof(LabelFontFamily), nameof(ExtraFontFamily),
                                  nameof(FontScale), nameof(LabelFontSize), nameof(ExtraEffectiveSize) })
            OnPropertyChanged(n);
        ApplyFontFactors();
    }

    // ---------- Color de texto y contraste ----------
    public string[] TextColorNames => new[] { "Del tema" }.Concat(ColorPalette.Skip(1).Select(c => c.Name)).ToArray();

    public string TextColorName
    {
        get => Cfg.WidgetTextColor;
        set { Cfg.WidgetTextColor = value; AppSettings.Current.Save(); RaiseTextBrushes(); }
    }

    public static readonly string[] ContrastOptions = { "Suave", "Normal", "Alto", "Máximo" };
    public string[] ContrastNames => ContrastOptions;

    public string Contrast
    {
        get => ContrastOptions.Contains(Cfg.WidgetContrast) ? Cfg.WidgetContrast : "Normal";
        set { Cfg.WidgetContrast = value; AppSettings.Current.Save(); RaiseTextBrushes(); }
    }

    private System.Windows.Media.Brush ThemeBrush(string key)
        => (System.Windows.Application.Current.TryFindResource(key) as System.Windows.Media.Brush) ?? System.Windows.Media.Brushes.White;

    public System.Windows.Media.Brush ValueBrush => BrushFor(TextColorName) ?? ThemeBrush("TextBrush");

    public System.Windows.Media.Brush LabelBrush => Contrast switch
    {
        "Alto" or "Máximo" => ValueBrush,
        _ => TextColorName == "Del tema" ? ThemeBrush("TextDimBrush") : WithOpacity(ValueBrush, 0.7),
    };

    public double LabelOpacity => Contrast == "Suave" ? 0.75 : 1;
    public System.Windows.FontWeight ValueWeight => Contrast is "Alto" or "Máximo" ? System.Windows.FontWeights.Bold : System.Windows.FontWeights.SemiBold;
    /// <summary>Sombra del texto: mejora la lectura sobre fondos transparentes.</summary>
    public double ShadowOpacity => Contrast switch { "Máximo" => 1, "Alto" => 0.75, "Normal" => 0.35, _ => 0 };

    private static System.Windows.Media.Brush WithOpacity(System.Windows.Media.Brush b, double o)
    { var c = b.CloneCurrentValue(); c.Opacity = o; c.Freeze(); return c; }

    private void RaiseTextBrushes()
    {
        foreach (var n in new[] { nameof(TextColorName), nameof(Contrast), nameof(ValueBrush), nameof(LabelBrush), nameof(LabelOpacity), nameof(ValueWeight), nameof(ShadowOpacity), nameof(WidgetFontFamily), nameof(LabelFontFamily), nameof(ExtraFontFamily) })
            OnPropertyChanged(n);
    }

    // ---------- Encabezado ----------
    public bool ShowIcon { get => Cfg.WidgetShowIcon; set { Cfg.WidgetShowIcon = value; AppSettings.Current.Save(); RaiseHeader(); } }
    public bool ShowName { get => Cfg.WidgetShowName; set { Cfg.WidgetShowName = value; AppSettings.Current.Save(); RaiseHeader(); } }
    public bool ShowSignature { get => Cfg.WidgetShowSignature; set { Cfg.WidgetShowSignature = value; AppSettings.Current.Save(); RaiseHeader(); } }
    public static readonly string[] ExtraOptions = { "Nada", "Nombre de la PC", "Usuario" };
    public string[] ExtraNames => ExtraOptions;
    public string Extra { get => ExtraOptions.Contains(Cfg.WidgetExtra) ? Cfg.WidgetExtra : "Nada"; set { Cfg.WidgetExtra = value; AppSettings.Current.Save(); RaiseHeader(); } }
    public string ExtraText => Extra switch { "Nombre de la PC" => Environment.MachineName, "Usuario" => Environment.UserName, _ => "" };
    public bool ShowExtra => Extra != "Nada";

    private void RaiseHeader()
    {
        foreach (var n in new[] { nameof(ShowIcon), nameof(ShowName), nameof(ShowSignature), nameof(Extra), nameof(ExtraText), nameof(ShowExtra) })
            OnPropertyChanged(n);
    }

    public static readonly string[] ChartStyles =
    {
        "Línea", "Área", "Barras", "Medidores", "Barra de progreso", "Sólo números",
        "Tarjetas", "Velocímetros", "Barras verticales", "LED", "Anillos",
    };
    public string[] ChartStyleNames => ChartStyles;

    // ------------------------------------------------------------ núcleos de la CPU
    public static readonly string[] CoreModeNames = { "Temperatura", "Uso" };
    public string[] CoreModes => CoreModeNames;
    /// <summary>Qué muestran los núcleos: temperatura (si el procesador la informa por núcleo) o uso.</summary>
    public string CoreMode
    {
        get => CoreModeNames.Contains(Cfg.WidgetCoreMode) ? Cfg.WidgetCoreMode : "Temperatura";
        set { if (!CoreModeNames.Contains(value)) return; Cfg.WidgetCoreMode = value; AppSettings.Current.Save(); OnPropertyChanged(); OnPropertyChanged(nameof(ShowCoreTemps)); Refresh(); }
    }
    /// <summary>true si se muestran temperaturas (los AMD Ryzen y los equipos sin driver muestran el uso).</summary>
    public bool ShowCoreTemps => CoreMode == "Temperatura" && _live.HasPerCoreTemps;
    /// <summary>Columnas del desglose: más núcleos, más columnas.</summary>
    public int CoreColumns => _live.Cores.Count switch { <= 4 => 2, <= 8 => 2, <= 16 => 3, _ => 4 };
    private double _coreLabelSize = 9.5, _coreValueSize = 9.5;
    public double CoreLabelSize { get => _coreLabelSize; private set => Set(ref _coreLabelSize, value); }
    public double CoreValueSize { get => _coreValueSize; private set => Set(ref _coreValueSize, value); }

    // ------------------------------------------------------------ zonas de la placa de video
    public static readonly string[] GpuModeNames = { "Temperatura", "Uso" };
    public string[] GpuModes => GpuModeNames;
    /// <summary>Qué muestran las zonas de la GPU: la temperatura de cada zona o el uso de cada motor.</summary>
    public string GpuMode
    {
        get => GpuModeNames.Contains(Cfg.WidgetGpuMode) ? Cfg.WidgetGpuMode : "Temperatura";
        set { if (!GpuModeNames.Contains(value)) return; Cfg.WidgetGpuMode = value; AppSettings.Current.Save(); OnPropertyChanged(); Refresh(); }
    }
    /// <summary>Columnas del desglose de la GPU: con pocas zonas, una sola.</summary>
    public int ZoneColumns => (_live.PrimaryGpu is { } g ? (GpuMode == "Uso" ? g.Engines.Count : g.Zones.Count) : 0) > 3 ? 2 : 1;
    private double _zoneLabelSize = 9.5, _zoneValueSize = 9.5;
    public double ZoneLabelSize { get => _zoneLabelSize; private set => Set(ref _zoneLabelSize, value); }
    public double ZoneValueSize { get => _zoneValueSize; private set => Set(ref _zoneValueSize, value); }

    public string ChartStyle
    {
        get => ChartStyles.Contains(Cfg.WidgetStyle) ? Cfg.WidgetStyle : "Línea";
        set
        {
            if (!ChartStyles.Contains(value)) return;
            Cfg.WidgetStyle = value;
            AppSettings.Current.Save();
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsGaugeStyle));
            OnPropertyChanged(nameof(IsListStyle));
            OnPropertyChanged(nameof(Layout));
        }
    }

    public string[] DiskSortOptions => DriveSort.Options.Append(ManualDiskSort).ToArray();

    public string DiskSort
    {
        get => DiskSortOptions.Contains(Cfg.WidgetDiskSort) ? Cfg.WidgetDiskSort : DriveSort.Options[0];
        set
        {
            if (!DiskSortOptions.Contains(value)) return;
            Cfg.WidgetDiskSort = value;
            AppSettings.Current.Save();
            OnPropertyChanged();
            RebuildRows();
        }
    }

    public bool IsGaugeStyle => ChartStyle == "Medidores";
    public bool IsListStyle => Layout == "list";

    /// <summary>Distribución: lista, medidores, velocímetros, tarjetas, barras verticales o anillos.</summary>
    public string Layout => ChartStyle switch
    {
        "Medidores" => "gauge", "Velocímetros" => "speedo", "Tarjetas" => "cards",
        "Barras verticales" => "vbars", "Anillos" => "rings", _ => "list",
    };

    private int _ringVersion;
    public int RingVersion { get => _ringVersion; private set => Set(ref _ringVersion, value); }

    /// <summary>Escala del widget (0,5 a 3). Todo el contenido crece/achica manteniendo proporciones.</summary>
    public double Scale
    {
        get => Math.Clamp(Cfg.WidgetScale, 0.5, 3);
        set
        {
            if (IsLocked) { OnPropertyChanged(); return; }
            Cfg.WidgetScale = Math.Round(Math.Clamp(value, 0.5, 3), 2);
            AppSettings.Current.Save();
            OnPropertyChanged();
            OnPropertyChanged(nameof(ScaleText));
        }
    }

    public string ScaleText => $"{Scale * 100:0} %";

    public static readonly (string Name, double Radius)[] CornerOptions =
        { ("Rectas", 0), ("Suaves", 6), ("Redondeadas", 16), ("Muy redondeadas", 28) };

    public string[] CornerNames { get; } = CornerOptions.Select(c => c.Name).ToArray();

    public double CornerValue
    {
        get => Cfg.WidgetCorner;
        set
        {
            Cfg.WidgetCorner = Math.Clamp(value, 0, 40);
            AppSettings.Current.Save();
            OnPropertyChanged();
            OnPropertyChanged(nameof(Corner));
            OnPropertyChanged(nameof(CornerName));
        }
    }

    public System.Windows.CornerRadius Corner => new(CornerValue);

    public string CornerName
    {
        get => CornerOptions.OrderBy(c => Math.Abs(c.Radius - CornerValue)).First().Name;
        set { var o = CornerOptions.FirstOrDefault(c => c.Name == value); if (o.Name is not null) CornerValue = o.Radius; }
    }

    private System.Windows.Threading.DispatcherTimer? _watchdog;
    private bool _closingByUser;

    /// <summary>Abre o cierra la ventana según la configuración (se llama al iniciar).</summary>
    public void Sync()
    {
        if (SafeMode.Active) return;
        if (IsEnabled && _window is null)
        {
            _window = new Views.DesktopWidget(Cfg) { DataContext = this };
            _window.Closed += (_, _) =>
            {
                _window = null;
                _live.Unsubscribe(this);
                // Si Windows destruyó la ventana (p. ej. se reinició el Explorador) y el widget sigue activo, se recrea.
                if (IsEnabled && !_closingByUser)
                    System.Windows.Application.Current?.Dispatcher.BeginInvoke(Sync, System.Windows.Threading.DispatcherPriority.Background);
                _closingByUser = false;
            };
            _window.Show();
            _live.Subscribe(this);
            Refresh();
        }
        else if (!IsEnabled && _window is not null)
        {
            _closingByUser = true;
            _window.Close();
        }

        // Vigilante: cada 5 s comprueba que el widget siga visible en el escritorio y en su lugar.
        if (_watchdog is null)
        {
            _watchdog = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
            _watchdog.Tick += (_, _) =>
            {
                if (!IsEnabled) return;
                if (_window is null) { Sync(); return; }
                _window.EnsureOnDesktop();
            };
            _watchdog.Start();
        }
    }

    /// <summary>Desconecta el widget (al quitar un widget adicional).</summary>
    public void Detach()
    {
        _watchdog?.Stop();
        _watchdog = null;
        _live.PropertyChanged -= OnLiveChanged;
        Services.PowerScheduleService.Instance.Changed -= Refresh;
        _live.Unsubscribe(this);
        Services.ThemeService.ThemeChanged -= RaiseTextBrushes;
    }

    public void SavePosition(double left, double top)
    {
        Cfg.WidgetLeft = left;
        Cfg.WidgetTop = top;
        AppSettings.Current.Save();
    }

    private void OnOptionsChanged()
    {
        SaveOrder();
        RebuildRows();
    }

    public void RebuildRows()
    {
        Rows.Clear();
        RefreshShown();
        var on = Options.Where(o => o.IsOn).ToList();
        if (DiskSort == ManualDiskSort)
        {
            // Orden personalizado: cada fila (unidades incluidas) va exactamente donde el usuario la puso.
            foreach (var o in on) Rows.Add(MakeRow(o));
            ApplyFontFactors();
            Refresh();
            return;
        }
        var drives = DriveSort.Apply(on.Where(o => o.Name.StartsWith("Disco ") && o.Name.Length == 8).ToList(), DiskSort,
            o => o.Name[6..],
            o => _live.DriveInfo.TryGetValue(o.Name[6..], out var i) ? i.Size : 0,
            o => _live.DriveInfo.TryGetValue(o.Name[6..], out var i) ? i.Health : -1).ToList();
        bool drivesAdded = false;
        foreach (var o in on)
        {
            bool isDrive = drives.Contains(o);
            if (isDrive)
            {
                if (drivesAdded) continue;
                drivesAdded = true;
                foreach (var d in drives) Rows.Add(MakeRow(d));
                continue;
            }
            Rows.Add(MakeRow(o));
        }
        ApplyFontFactors();
        Refresh();
    }

    private WidgetRow MakeRow(WidgetOption o) => new()
    {
        Key = o.Name,
        Glyph = o.Glyph,
        IsTemp = o.Name.StartsWith("Temp"),
        CustomBrush = BrushFor(o.ColorName),
        Cores = o.Name == "Núcleos CPU" ? _live.Cores : null,
        Series = o.Name switch
        {
            "CPU" => _live.Cpu, "RAM" => _live.Ram, "GPU" => _live.Gpu, "Disco" => _live.Disk,
            "Temp. CPU" => _live.CpuTempSeries, "Temp. GPU" => _live.GpuTempSeries, "Red" => _live.NetDown,
            _ when o.Name.StartsWith("Disco ") => _live.DriveSeriesFor(o.Name[6..]),
            _ => null,
        },
    };

    private void OnLiveChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(LiveMonitorViewModel.Version)) Refresh();
        else if (e.PropertyName == nameof(LiveMonitorViewModel.HasPerCoreTemps)) OnPropertyChanged(nameof(ShowCoreTemps));
        else if (e.PropertyName == nameof(LiveMonitorViewModel.HasCores)) OnPropertyChanged(nameof(CoreColumns));
    }

    private static readonly Core.RowBrushConverter BrushLogic = new();

    private void Refresh() { RefreshRows(); RingVersion++; }

    private void RefreshRows()
    {
        foreach (var r in Rows)
        {
            switch (r.Key)
            {
                case "CPU": r.Value = _live.Cpu.Current; r.Percent = _live.Cpu.CurrentValue; break;
                case "RAM": r.Value = $"{_live.Ram.CurrentValue:0} %"; r.Percent = _live.Ram.CurrentValue; break;
                case "GPU": r.Value = _live.HasGpu ? _live.Gpu.Current : "n/d"; r.Percent = _live.Gpu.CurrentValue; break;
                case "Disco": r.Value = _live.Disk.Current; r.Percent = _live.Disk.CurrentValue; break;
                case "Núcleos CPU":
                    if (_live.Cores.Count == 0) { r.Value = "n/d"; r.Hint = L.T("El desglose por núcleo se lee con el motor de sensores (LibreHardwareMonitor)."); }
                    else if (ShowCoreTemps) { r.Value = L.F("máx. {0:0} °C", _live.Cores.Where(c => c.HasTemp).Select(c => c.Temp).DefaultIfEmpty(0).Max()); r.Hint = null; }
                    else { r.Value = L.F("uso {0:0} %", _live.Cores.Average(c => c.Load)); r.Hint = _live.HasPerCoreTemps ? null : (_live.CpuTempHint.Length > 0 ? _live.CpuTempHint : null); }
                    r.Percent = 0; break;
                case "Zonas GPU":
                {
                    var g = _live.PrimaryGpu;
                    bool usage = GpuMode == "Uso";
                    r.Zones = g is null ? null : usage ? g.Engines : g.Zones;
                    if (g is null) { r.Value = "n/d"; r.Hint = L.T("No se encontró ninguna placa de video con sensores."); }
                    else if (usage)
                    {
                        r.Value = g.Engines.Count == 0 ? "n/d" : L.F("uso {0:0} %", g.Engines.FirstOrDefault(e => e.Key == "Uso total")?.Value ?? g.Engines.Max(e => e.Value));
                        r.Hint = g.Name;
                    }
                    else
                    {
                        r.Value = g.Zones.Count == 0 ? "n/d" : L.F("máx. {0:0} °C", g.Zones.Max(z => z.Value));
                        r.Hint = g.Name + "\n" + g.Note;
                    }
                    r.Percent = 0;
                    OnPropertyChanged(nameof(ZoneColumns));
                    break;
                }
                case "Temp. CPU": r.Value = _live.CpuTemp; r.Percent = _live.CpuTempValue; r.Hint = _live.CpuTempHint.Length > 0 ? _live.CpuTempHint : null; break;
                case "Temp. GPU": r.Value = _live.GpuTemp; r.Percent = _live.GpuTempValue; break;
                case "Red": r.Value = $"↓ {_live.NetDown.CurrentValue:0.0}  ↑ {_live.NetUp.CurrentValue:0.0} Mbps"; r.Percent = 0; break;
                case "Batería": r.Value = _live.Battery; r.Percent = _live.BatteryValue; break;
                case "Apagado":
                {
                    var now = DateTime.Now;
                    var next = PowerPhrases.Next(Services.PowerScheduleService.Instance.Plans, now);
                    r.Value = next is not { } n ? "—"
                        : PowerPhrases.Short(n.Plan.Action) + " · " + (n.At is { } at ? PowerPhrases.Left(at - now) : L.T("en espera"));
                    r.Percent = 0; break;
                }
                case "Puntaje": r.Value = _dash.HasScore ? $"{_dash.Score:0} / 100" : "…"; r.Percent = _dash.Score; break;
                case "Hora":
                    r.Value = DateTime.Now.ToString("HH:mm");
                    r.DateText = DateTime.Now.ToString("ddd dd/MM", L.Culture).TrimEnd('.');
                    r.Percent = 0; break;
                case var k when k.StartsWith("Disco ") && r.Series is { } ds:
                    r.Value = ds.Current; r.Percent = ds.CurrentValue; break;
            }
            r.ResolvedBrush = BrushLogic.Convert(new object?[] { r.CustomBrush, r.Percent, r.IsTemp }!, typeof(System.Windows.Media.Brush), null!, System.Globalization.CultureInfo.CurrentCulture) as System.Windows.Media.Brush;
        }
    }
}
