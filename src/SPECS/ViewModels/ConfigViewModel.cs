namespace Specs.ViewModels;

/// <summary>Página «Configuración»: opciones del sistema (inicio, bandeja, widget).</summary>
public sealed class ConfigViewModel
{
    public ConfigViewModel(SettingsViewModel settings, WidgetViewModel widget, ConfigExtrasViewModel extras) { S = settings; Widget = widget; Extras = extras; }
    public ConfigExtrasViewModel Extras { get; }
    public HistoryViewModel? History { get; init; }
    public ProfilesViewModel? Profiles { get; init; }
    public SettingsViewModel S { get; }
    public WidgetViewModel Widget { get; }
    public LanguageViewModel Language { get; } = new();
}

/// <summary>
/// Idioma de la interfaz (Configuración → Idioma). Al elegir otro, se ofrece reiniciar en el momento: así cambian
/// todos los menús, ventanas, widgets y la bandeja.
/// </summary>
public sealed class LanguageViewModel : ObservableObject
{
    /// <summary>Los nombres de los idiomas se muestran siempre en su propio idioma.</summary>
    public string[] Names { get; } = L.Languages.Select(l => l.Name).ToArray();

    public string Selected
    {
        get
        {
            string code = L.IsValid(AppSettings.Current.Language) ? AppSettings.Current.Language : L.Lang;
            return L.Languages.First(l => l.Code == code).Name;
        }
        set
        {
            var lang = L.Languages.FirstOrDefault(l => l.Name == value);
            if (lang.Code is null || lang.Code == AppSettings.Current.Language) return;
            AppSettings.Current.Language = lang.Code;
            AppSettings.Current.SaveNow();
            L.RememberForInstaller(lang.Code);
            OnPropertyChanged();
            OnPropertyChanged(nameof(NeedsRestart));
            if (!NeedsRestart) return;
            // Se pregunta en el idioma elegido, después de que se cierre la lista desplegable.
            string code = lang.Code;
            System.Windows.Application.Current?.Dispatcher.BeginInvoke(() =>
            {
                var (text, title) = code switch
                {
                    "en" => ("To change the language, SPECS OPTIMUS needs to restart. Restart now?", "Language"),
                    "pt" => ("Para mudar o idioma, o SPECS OPTIMUS precisa reiniciar. Reiniciar agora?", "Idioma"),
                    _ => ("Para cambiar el idioma, SPECS OPTIMUS se tiene que reiniciar. ¿Reiniciar ahora?", "Idioma"),
                };
                // MessageBox de Windows directo (no Msg.Show): el texto ya está en el idioma elegido.
                var owner = System.Windows.Application.Current?.MainWindow;
                var answer = owner is { IsVisible: true }
                    ? System.Windows.MessageBox.Show(owner, text, "SPECS OPTIMUS · " + title, System.Windows.MessageBoxButton.YesNo,
                        System.Windows.MessageBoxImage.Question, System.Windows.MessageBoxResult.Yes)
                    : System.Windows.MessageBox.Show(text, "SPECS OPTIMUS · " + title, System.Windows.MessageBoxButton.YesNo,
                        System.Windows.MessageBoxImage.Question, System.Windows.MessageBoxResult.Yes);
                if (answer == System.Windows.MessageBoxResult.Yes)
                    RestartCommand.Execute(null);
            }, System.Windows.Threading.DispatcherPriority.Background);
        }
    }

    /// <summary>El idioma elegido todavía no es el que se está usando.</summary>
    public bool NeedsRestart => L.IsValid(AppSettings.Current.Language) && AppSettings.Current.Language != L.Lang;

    /// <summary>Aviso en los tres idiomas, para que se entienda aunque se haya elegido uno que no se lee.</summary>
    public string RestartNote => "Reiniciá SPECS OPTIMUS para aplicar el idioma · Restart SPECS OPTIMUS to apply the language · Reinicie o SPECS OPTIMUS para aplicar o idioma";

    public RelayCommand RestartCommand { get; } = new(() =>
    {
        // La instancia nueva espera a que esta guarde las preferencias y se cierre antes de leerlas.
        try { App.Restart(); }
        catch (Exception ex) { Log.Error("Restart for language failed", ex); }
    });
}
