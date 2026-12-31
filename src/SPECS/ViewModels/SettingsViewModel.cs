using System.Collections.ObjectModel;
using Specs.Core;
using Specs.Services;

namespace Specs.ViewModels;

/// <summary>Una skin en la lista de Apariencia.</summary>
public sealed class SkinCard : ObservableObject
{
    private readonly Action<SkinCard> _marked;
    private bool _favorite;

    public SkinCard(ThemePalette theme, bool favorite, Action<SkinCard> marked) { Theme = theme; _favorite = favorite; _marked = marked; }

    public ThemePalette Theme { get; }
    public bool Favorite
    {
        get => _favorite;
        set { if (Set(ref _favorite, value)) _marked(this); }
    }
    public string FavoriteName => L.F("Favorita: {0}", L.T(Theme.Name));
    public override string ToString() => Theme.ToString();
}

/// <summary>Ficha de filtro de las skins.</summary>
public sealed class SkinFilter : ObservableObject
{
    private readonly Action<string> _choose;
    private bool _chosen;
    private string _label = "";

    public SkinFilter(string key, Action<string> choose) { Key = key; _choose = choose; }

    public string Key { get; }
    public string Label { get => _label; set => Set(ref _label, value); }
    public bool Chosen
    {
        get => _chosen;
        set { if (Set(ref _chosen, value) && value) _choose(Key); }
    }
}

/// <summary>Opción de una lista desplegable: el valor que se guarda y el texto traducido.</summary>
public sealed record PickItem(string Value, string Label)
{
    public override string ToString() => Label;

    /// <summary>Horas en punto y medias, más la que ya esté puesta.</summary>
    public static PickItem[] Times(params string[] extra)
        => Enumerable.Range(0, 48).Select(i => $"{i / 2:00}:{i % 2 * 30:00}").Concat(extra).Distinct().OrderBy(t => t, StringComparer.Ordinal)
            .Select(t => new PickItem(t, t)).ToArray();

    public static IEnumerable<PickItem> AllThemes()
        => ThemeService.Themes.Select(t => t.Name).Append(ThemeService.CustomName).Select(n => new PickItem(n, L.T(n)));
}

public sealed partial class SettingsViewModel : ObservableObject
{
    private ThemePalette _theme;
    private AccentOption _accent;

    public SettingsViewModel()
    {
        _theme = AppSettings.Current.Theme == ThemeService.CustomName ? ThemeService.CustomPalette
               : ThemeService.Themes.FirstOrDefault(t => t.Name == AppSettings.Current.Theme) ?? ThemeService.Themes[0];
        Editor = new ThemeEditorViewModel(this);
        _accent = ThemeService.Accents.FirstOrDefault(a => a.Name == AppSettings.Current.Accent) ?? ThemeService.Accents[0];
        InitSkins();
    }

    public ThemePalette[] Themes => ThemeService.Themes.Where(t => !t.IsSkin).Append(ThemeService.CustomPalette).ToArray();
    public ThemeEditorViewModel Editor { get; }

    /// <summary>El editor cambió el tema personalizado: se reconstruye y, si está en uso, se vuelve a aplicar.</summary>
    public void CustomChanged(bool select)
    {
        bool inUse = _theme.Name == ThemeService.CustomName;
        ThemeService.RebuildCustom();
        if (inUse || select)
        {
            _theme = ThemeService.CustomPalette;
            AppSettings.Current.Theme = ThemeService.CustomName;
            Persist();
        }
        OnPropertyChanged(nameof(Themes));
        OnPropertyChanged(nameof(SelectedTheme));
        SkinInUseChanged();
    }
    public ThemePalette[] Skins => ThemeService.Themes.Where(t => t.IsSkin).ToArray();
    public WidgetViewModel? Widget { get; set; }
    public AccentOption[] Accents => ThemeService.Accents;

    public ThemePalette SelectedTheme
    {
        get => _theme;
        set
        {
            if (value is null || !Set(ref _theme, value)) return;
            AppSettings.Current.Theme = value.Name;
            Persist();
            SkinInUseChanged();
        }
    }

    public AccentOption SelectedAccent
    {
        get => _accent;
        set
        {
            if (value is null || !Set(ref _accent, value)) return;
            AppSettings.Current.Accent = value.Name;
            Persist();
        }
    }

    // Cambios hechos por los perfiles y por el horario: pasan por acá para que la pantalla se entere.
    public void UseTheme(string name)
    {
        var t = name == ThemeService.CustomName ? ThemeService.CustomPalette : ThemeService.Themes.FirstOrDefault(x => x.Name == name);
        if (t is not null) SelectedTheme = t;
    }

    public void UseAccent(string name)
    {
        if (ThemeService.Accents.FirstOrDefault(a => a.Name == name) is { } a) SelectedAccent = a;
    }

    public void UseAnimation(bool? value)
    {
        AppSettings.Current.AnimateSkins = value;
        Persist();
        OnPropertyChanged(nameof(AnimateSkins));
        OnPropertyChanged(nameof(AnimateHint));
    }

    // ---------- vista previa sin guardar (medidor de consumo) ----------

    /// <summary>Se está recorriendo skins: el cambio por hora y los perfiles esperan.</summary>
    public bool Measuring { get; private set; }
    public event Action? MeasuringEnded;

    /// <summary>Pone una skin, animada, sin tocar lo elegido ni las preferencias.</summary>
    public void Preview(string themeName)
    {
        Measuring = true;
        Controls.SkinBackdrop.ForceAnimation = true;
        ThemeService.Apply(themeName, _accent.Name);
    }

    /// <summary>Vuelve a lo que estaba.</summary>
    public void EndPreview()
    {
        if (!Measuring) return;
        Measuring = false;
        Controls.SkinBackdrop.ForceAnimation = false;
        ThemeService.Apply(_theme.Name, _accent.Name);
        MeasuringEnded?.Invoke();
    }

    public bool CanMeasure => !SafeMode.Active;
    public bool InSafeMode => SafeMode.Active;

    public string[] PageNames { get; set; } = Array.Empty<string>();

    public string StartPage
    {
        get => AppSettings.Current.StartPage;
        set { AppSettings.Current.StartPage = value; AppSettings.Current.Save(); OnPropertyChanged(); }
    }

    private bool? _startCache;
    private string _startStatus = "";

    public bool StartWithWindows
    {
        get => _startCache ??= StartupService.IsEnabled;
        set
        {
            StartupMessage = StartupService.Set(value);
            _startCache = StartupService.IsEnabled;
            StartupStatus = StartupService.Describe();
            OnPropertyChanged();
        }
    }

    /// <summary>Cómo quedó configurado el inicio automático.</summary>
    public string StartupStatus
    {
        get { if (_startStatus.Length == 0) _startStatus = StartupService.Describe(); return _startStatus; }
        private set => Set(ref _startStatus, value);
    }

    private string _startMsg = "";
    public string StartupMessage { get => _startMsg; private set => Set(ref _startMsg, value); }

    // Fuentes del monitoreo en vivo (widget, Monitor en vivo)
    public bool MonSensors { get => AppSettings.Current.MonSensors; set { AppSettings.Current.MonSensors = value; AppSettings.Current.Save(); OnPropertyChanged(); } }
    public bool ShowIntegratedGpu { get => AppSettings.Current.ShowIntegratedGpu; set { AppSettings.Current.ShowIntegratedGpu = value; AppSettings.Current.Save(); OnPropertyChanged(); } }
    public bool MonNetwork { get => AppSettings.Current.MonNetwork; set { AppSettings.Current.MonNetwork = value; AppSettings.Current.Save(); OnPropertyChanged(); } }
    public bool MonDiskActivity { get => AppSettings.Current.MonDiskActivity; set { AppSettings.Current.MonDiskActivity = value; AppSettings.Current.Save(); OnPropertyChanged(); } }

    public bool StartMinimized
    {
        get => AppSettings.Current.StartMinimized;
        set { AppSettings.Current.StartMinimized = value; AppSettings.Current.Save(); OnPropertyChanged(); }
    }

    public bool TrayIcon
    {
        get => AppSettings.Current.TrayIcon;
        set { AppSettings.Current.TrayIcon = value; AppSettings.Current.Save(); App.Tray?.Apply(); OnPropertyChanged(); }
    }

    public bool MinimizeToTray
    {
        get => AppSettings.Current.MinimizeToTray;
        set { AppSettings.Current.MinimizeToTray = value; AppSettings.Current.Save(); OnPropertyChanged(); }
    }

    public bool CloseToTray
    {
        get => AppSettings.Current.CloseToTray;
        set { AppSettings.Current.CloseToTray = value; AppSettings.Current.Save(); OnPropertyChanged(); }
    }


    public double InterfaceOpacity
    {
        get => AppSettings.Current.InterfaceOpacity;
        set
        {
            AppSettings.Current.InterfaceOpacity = Math.Round(Math.Clamp(value, 0.3, 1), 2);
            AppSettings.Current.Save();
            ThemeService.Apply(_theme.Name, _accent.Name);
            OnPropertyChanged();
            OnPropertyChanged(nameof(InterfaceOpacityText));
        }
    }

    public string InterfaceOpacityText => L.F("{0:0} % de opacidad del fondo", InterfaceOpacity * 100);

    public string[] FontNames => FontCatalog.Names;

    public string UiFont
    {
        get => AppSettings.Current.UiFontOverride;
        set { AppSettings.Current.UiFontOverride = value; AppSettings.Current.Save(); ThemeService.Apply(_theme.Name, _accent.Name); OnPropertyChanged(); }
    }

    public string HeadFont
    {
        get => AppSettings.Current.HeadFontOverride;
        set { AppSettings.Current.HeadFontOverride = value; AppSettings.Current.Save(); ThemeService.Apply(_theme.Name, _accent.Name); OnPropertyChanged(); }
    }

    public bool AnimateSkins
    {
        get => AppSettings.Current.AnimateSkins ?? System.Windows.SystemParameters.ClientAreaAnimation;
        set
        {
            AppSettings.Current.AnimateSkins = value;
            Persist();
            OnPropertyChanged();
            OnPropertyChanged(nameof(AnimateHint));
        }
    }

    public string AnimateHint => L.T(!AnimateSkins && AppSettings.Current.AnimateSkins is null
        ? "Windows tiene las animaciones desactivadas. Activá esta opción para ver los fondos en movimiento igual."
        : "Fondos en movimiento de las skins que los traen. Apagalo para dejarlos quietos y gastar menos.");

    public bool CompactNav
    {
        get => AppSettings.Current.CompactNav;
        set { AppSettings.Current.CompactNav = value; AppSettings.Current.Save(); OnPropertyChanged(); }
    }

    public bool NavFolding
    {
        get => AppSettings.Current.NavFolding;
        set { AppSettings.Current.NavFolding = value; AppSettings.Current.Save(); OnPropertyChanged(); }
    }

    public RelayCommand ResetCommand => new(() =>
    {
        SelectedTheme = ThemeService.Themes[0];
        SelectedAccent = ThemeService.Accents[0];
        CompactNav = false;
    });

    private void Persist()
    {
        ThemeService.Apply(_theme.Name, _accent.Name);
        AppSettings.Current.Save();
    }
}
