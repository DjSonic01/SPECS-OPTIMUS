using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using Specs.Core;
using Specs.Services;

namespace Specs.Views;

/// <summary>Configuración → Copia de preferencias.</summary>
public partial class PreferencesView : UserControl
{
    public PreferencesView()
    {
        InitializeComponent();
        AccessibleNames.Translate(this);
        Loaded += (_, _) => RestoreButton.IsEnabled = PreferencesFile.LastBackup() is not null;
    }

    private static string Filter => $"{L.T("Preferencias de SPECS OPTIMUS")} (*.{PreferencesFile.Extension})|*.{PreferencesFile.Extension}";

    private void Say(string text)
    {
        Status.Text = text;
        Status.Visibility = Visibility.Visible;
        AccessibleNames.Announce(Status);
    }

    private void Export_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new SaveFileDialog { Title = L.T("Exportar preferencias"), FileName = $"SPECS-OPTIMUS-{L.T("preferencias")}-{DateTime.Now:yyyyMMdd}", DefaultExt = PreferencesFile.Extension, Filter = Filter };
        if (dlg.ShowDialog() != true) return;
        try
        {
            PreferencesFile.Export(dlg.FileName);
            Say(L.F("Preferencias guardadas en {0}", dlg.FileName));
        }
        catch (Exception ex)
        {
            Log.Error("Preferences export", ex);
            Say(L.F("No se pudieron guardar: {0}", ex.Message));
        }
    }

    private void Import_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog { Title = L.T("Importar preferencias"), Filter = Filter };
        if (dlg.ShowDialog() == true) Load(dlg.FileName, restoring: false);
    }

    private void Restore_Click(object sender, RoutedEventArgs e)
    {
        if (PreferencesFile.LastBackup() is { } file) Load(file, restoring: true);
    }

    private void Load(string file, bool restoring)
    {
        // Reiniciar cortaría lo que se esté haciendo.
        if (UpdateService.Instance.Work?.Invoke() is { } busy) { Say(L.T(busy) + " " + L.T("Probá cuando termine.")); return; }
        PreferencesPackage package;
        try { package = PreferencesFile.Read(file); }
        catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException)
        {
            Log.Warn($"Preferences import: {ex.Message} {ex.InnerException?.Message}");
            Say(L.T("No se pudo importar: el archivo no es una copia de preferencias válida."));
            return;
        }

        var text = restoring
            ? L.T("Se vuelve a las preferencias que tenías antes de la última importación.")
            : L.F("Copia hecha con SPECS OPTIMUS {0}. Trae:", package.Version) + "\n\n• " + string.Join("\n• ", Contents(package))
              + (package.Ignored > 0 ? "\n\n" + L.F("Valores que se ignoran porque no se pueden importar: {0}", package.Ignored) : "")
              + "\n\n" + L.T("Antes se guarda una copia de tus preferencias actuales.");
        text += "\n\n" + L.T("SPECS OPTIMUS se va a reiniciar. ¿Continuar?");
        if (MessageBox.Show(Window.GetWindow(this)!, text, "SPECS OPTIMUS", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;

        PowerFlow.Leave(() =>
        {
            try
            {
                PreferencesFile.Apply(package, backup: !restoring);
                App.Restart();
            }
            catch (Exception ex)
            {
                Log.Error("Preferences apply", ex);
                Say(L.F("No se pudo importar: {0}", ex.Message));
            }
        });
    }

    private static List<string> Contents(PreferencesPackage p)
    {
        bool Has(Func<string, bool> match) => p.Values.Keys.Any(match);
        var list = new List<string>();
        void Add(bool present, string name) { if (present) list.Add(L.T(name)); }
        Add(Has(k => k is "Theme" or "Accent" or "InterfaceOpacity" || k.StartsWith("Custom")), "Apariencia");
        Add(p.Image is not null, "Imagen de fondo");
        Add(Has(k => k.StartsWith("Widget") || k == "ExtraWidgets"), "Widgets");
        Add(Has(k => k.StartsWith("Fps")), "Contador de FPS");
        Add(Has(k => k.StartsWith("Alert")), "Alertas");
        Add(p.Values.TryGetValue("Profiles", out var own) && own is List<Profile> { Count: > 0 }, "Perfiles");
        Add(Has(k => k.StartsWith("Dashboard")), "Panel");
        Add(Has(k => k == "Hotkeys"), "Atajos de teclado");
        Add(Has(k => k == "Language"), "Idioma");
        Add(Has(k => k == "StartPage"), "Página de inicio");
        Add(Has(k => k == "CleanScheduleTargets"), "Limpieza elegida");
        return list;
    }
}
