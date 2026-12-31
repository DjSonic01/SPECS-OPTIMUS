using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using Specs.Core;
using Specs.Services;
using Specs.ViewModels;

namespace Specs.Views;

/// <summary>
/// Bienvenida de tres pasos: idioma, apariencia, y avisos y arranque. Todo se aplica en el momento, salvo el idioma,
/// que al cerrar reinicia el programa como en Configuración.
/// </summary>
public partial class WelcomeWindow : Window
{
    /// <summary>Está abierta: el aviso de versión nueva espera.</summary>
    public static bool IsShowing { get; private set; }

    private int _step;

    private WelcomeWindow(SettingsViewModel settings, ConfigExtrasViewModel extras)
    {
        InitializeComponent();
        AccessibleNames.Translate(this);
        Title = L.T("Bienvenida a SPECS OPTIMUS");

        Languages.ItemsSource = L.Languages.Select(l => l.Name).ToArray();
        Languages.SelectedIndex = Array.FindIndex(L.Languages, l => l.Code == L.Lang);
        Languages.SelectionChanged += (_, _) => RestartNote.Text = Chosen == L.Lang ? "" : new LanguageViewModel().RestartNote;

        // La misma tarjeta que en Apariencia.
        Looks.ItemTemplate = (DataTemplate)new SettingsView().Resources["ThemeCard"];
        Looks.ItemsSource = WelcomeRules.Looks
            .Select(name => ThemeService.Themes.FirstOrDefault(t => t.Name == name))
            .Where(t => t is not null).ToArray();
        Looks.SelectedItem = settings.SelectedTheme;
        Looks.SelectionChanged += (_, _) => { if (Looks.SelectedItem is ThemePalette look) settings.SelectedTheme = look; };

        Step3.DataContext = new Options(settings, extras);
        if (SafeMode.Active)
        {
            SafeNote.Visibility = Visibility.Visible;
            Switches.IsEnabled = false;
        }
        Loaded += (_, _) => NextButton.Focus();
        GoTo(0);
    }

    private string Chosen => Languages.SelectedIndex is var i && i >= 0 ? L.Languages[i].Code : L.Lang;

    /// <summary>Abre la bienvenida sobre la ventana principal; al cerrarse queda marcada como vista.</summary>
    public static void ShowFor(SettingsViewModel settings, ConfigExtrasViewModel extras)
    {
        if (IsShowing) return;
        var window = new WelcomeWindow(settings, extras);
        if (Application.Current.MainWindow is { IsVisible: true } owner) window.Owner = owner;
        else window.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        window.MaxHeight = SystemParameters.WorkArea.Height;
        window.MaxWidth = SystemParameters.WorkArea.Width;
        IsShowing = true;
        try { window.ShowDialog(); }
        finally { IsShowing = false; }

        AppSettings.Current.WelcomeDone = true;
        var code = window.Chosen;
        if (code == L.Lang) { AppSettings.Current.Save(); return; }
        AppSettings.Current.Language = code;
        AppSettings.Current.SaveNow();
        L.RememberForInstaller(code);
        try { App.Restart(); }
        catch (Exception ex) { Log.Error("Restart for language failed", ex); }
    }

    private void GoTo(int step)
    {
        _step = step;
        var steps = new[] { Step1, Step2, Step3 };
        for (int i = 0; i < steps.Length; i++)
        {
            steps[i].Visibility = i == step ? Visibility.Visible : Visibility.Collapsed;
            ((Ellipse)Dots.Children[i]).SetResourceReference(Shape.FillProperty, i == step ? "AccentBrush" : "LineBrush");
        }
        Scroll.ScrollToTop();
        BackButton.Visibility = step == 0 ? Visibility.Collapsed : Visibility.Visible;
        NextButton.Content = L.T(step == WelcomeRules.Steps - 1 ? "Terminar" : "Siguiente");
        System.Windows.Automation.AutomationProperties.SetName(NextButton, (string)NextButton.Content);
        StepText.Text = L.F("Paso {0} de {1}", step + 1, WelcomeRules.Steps);
        AccessibleNames.Announce(StepText);
    }

    private void Next_Click(object sender, RoutedEventArgs e)
    {
        if (_step == WelcomeRules.Steps - 1) Close();
        else GoTo(WelcomeRules.Step(_step, 1));
    }

    private void Back_Click(object sender, RoutedEventArgs e)
    {
        GoTo(WelcomeRules.Step(_step, -1));
        NextButton.Focus();
    }

    private void Skip_Click(object sender, RoutedEventArgs e) => Close();

    /// <summary>Lo que muestran los interruptores del tercer paso.</summary>
    private sealed class Options : ObservableObject
    {
        private readonly SettingsViewModel _settings;
        private readonly ConfigExtrasViewModel _extras;

        public Options(SettingsViewModel settings, ConfigExtrasViewModel extras) { _settings = settings; _extras = extras; }

        private WelcomeRules.Alerts Alerts
            => new(_extras.AlertsEnabled, _extras.AlertCpu, _extras.AlertGpu, _extras.AlertDisk, _extras.AlertSpace);

        private void Set(WelcomeRules.Alerts a)
        {
            (_extras.AlertCpu, _extras.AlertGpu, _extras.AlertDisk, _extras.AlertSpace, _extras.AlertsEnabled) = (a.Cpu, a.Gpu, a.Disk, a.Space, a.Enabled);
            OnPropertyChanged(string.Empty);
        }

        public bool Temperature { get => Alerts.Temperature; set => Set(Alerts.WithTemperature(value)); }
        public bool DiskHealth { get => Alerts.DiskHealth; set => Set(Alerts.WithDiskHealth(value)); }
        public bool LowSpace { get => Alerts.LowSpace; set => Set(Alerts.WithLowSpace(value)); }

        public bool NewVersion
        {
            get => _extras.Updates.Mode != UpdateMode.Off;
            set { _extras.Updates.Mode = WelcomeRules.Notify(_extras.Updates.Mode, value); OnPropertyChanged(); }
        }

        public bool StartWithWindows
        {
            get => _settings.StartWithWindows;
            set { _settings.StartWithWindows = value; OnPropertyChanged(string.Empty); }
        }

        public string StartupMessage => _settings.StartupMessage;
    }
}
