using Specs.Core;
using Specs.Services;

namespace Specs.ViewModels;

public sealed class SettingsViewModel : ObservableObject
{
    private ThemePalette _theme;
    private AccentOption _accent;

    public SettingsViewModel()
    {
        _theme = ThemeService.Themes.FirstOrDefault(t => t.Name == AppSettings.Current.Theme) ?? ThemeService.Themes[0];
        _accent = ThemeService.Accents.FirstOrDefault(a => a.Name == AppSettings.Current.Accent) ?? ThemeService.Accents[0];
    }

    public ThemePalette[] Themes => ThemeService.Themes.Where(t => !t.IsSkin).ToArray();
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

    public string InterfaceOpacityText => $"{InterfaceOpacity * 100:0} % de opacidad del fondo";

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

    public bool CompactNav
    {
        get => AppSettings.Current.CompactNav;
        set { AppSettings.Current.CompactNav = value; AppSettings.Current.Save(); OnPropertyChanged(); }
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
