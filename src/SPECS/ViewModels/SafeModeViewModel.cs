using System.ComponentModel;
using System.Windows;
using Specs.Core;
using Specs.Services;

namespace Specs.ViewModels;

/// <summary>Lo que se muestra en lugar de una sección que no funciona en modo seguro.</summary>
public sealed record NotInSafeModeViewModel(string Title, string Why, string Todo)
{
    private const string NormalMode = "Volvé al modo normal con el botón de arriba.";
    private const string NetworkOrNormal = "Reiniciá en modo seguro con red o volvé al modo normal con el botón de arriba.";

    /// <summary>La sección tal cual, o su aviso si en este arranque no puede funcionar.</summary>
    public static object Replace(object section) => !SafeMode.Active ? section : section switch
    {
        FpsViewModel => new NotInSafeModeViewModel("Contador de FPS",
            "El contador necesita servicios de Windows que no se inician en modo seguro.", NormalMode),
        WidgetsViewModel => new NotInSafeModeViewModel("Widget",
            "En modo seguro no se abren los widgets de escritorio. Tu configuración se conserva.", NormalMode),
        DriversViewModel when !SafeMode.Network => new NotInSafeModeViewModel("Controladores",
            "Para actualizar los controladores hace falta conexión de red, y este modo seguro no la tiene.", NetworkOrNormal),
        SpeedTestViewModel => SpeedTestWithoutNetwork,
        _ => section,
    };

    public static NotInSafeModeViewModel SpeedTestWithoutNetwork { get; } = new("Speed test",
        "La prueba de velocidad necesita internet, y este modo seguro no tiene red.", NetworkOrNormal);

    public static NotInSafeModeViewModel DiagnosisWithoutNetwork { get; } = new("Diagnóstico de red",
        "Estás en modo seguro sin red: no hay conexión que probar.", "Para usarlo, reiniciá en modo seguro con red o en modo normal.");
}

/// <summary>Franja de modo seguro: estado, aviso de la sección abierta y regreso al modo normal.</summary>
public sealed class SafeModeViewModel : ObservableObject
{
    private readonly MainViewModel _vm;
    private string _note = "";

    public SafeModeViewModel(MainViewModel vm)
    {
        _vm = vm;
        ReturnCommand = new RelayCommand(ReturnToNormal);
        vm.PropertyChanged += OnSectionChanged;
        vm.WindowsHub.PropertyChanged += OnSectionChanged;
        UpdateNote();
    }

    public string Title => SafeMode.Network ? "Modo seguro con red: funciones limitadas" : "Modo seguro: funciones limitadas";
    public string Note { get => _note; private set => Set(ref _note, value); }
    public RelayCommand ReturnCommand { get; }

    private void OnSectionChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(MainViewModel.CurrentViewModel) or nameof(WindowsHubViewModel.Tab)) UpdateNote();
    }

    private void UpdateNote()
    {
        var page = _vm.CurrentViewModel;
        if (page == _vm.LiveMonitor || page == _vm.SensorsSection)
            Note = "Faltan las lecturas que dependen de un controlador (temperaturas, ventiladores, zonas de la placa de video): en modo seguro no se cargan.";
        else if (page == _vm.WindowsHub && _vm.WindowsHub.Tab == "Desinstalar programas")
            Note = "Los programas instalados con MSI necesitan el servicio Windows Installer, que no se inicia en modo seguro: desinstalalos en el modo normal.";
        else Note = "";
    }

    private void ReturnToNormal() => PowerLock.Require(ReturnUnlocked);

    private void ReturnUnlocked()
    {
        if (Msg.Show("¿Volver al modo normal?\n\nSi Windows quedó configurado para arrancar siempre en modo seguro, se quita esa marca (puede pedir permiso de administrador). Después se reinicia el equipo: guardá antes tu trabajo.",
                "SPECS OPTIMUS", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        Log.Info("Modo seguro: volver al modo normal.");
        if (!ClearSafeBootMark())
        {
            Log.Warn("Modo seguro: no se pudo quitar la marca; no se reinicia.");
            Msg.Show("No se pudo comprobar la marca de modo seguro, así que no se reinició.\n\nPresioná Windows + R, escribí msconfig, abrí la pestaña «Arranque», destildá «Arranque a prueba de errores», aceptá y reiniciá.",
                "SPECS OPTIMUS", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        PowerScheduleService.Instance.RunNow(PowerAction.Restart);
    }

    /// <summary>Comprueba y quita la marca permanente (la de msconfig). Sin administrador lo hace un proceso elevado.</summary>
    private static bool ClearSafeBootMark()
    {
        try
        {
            return CleanupService.IsAdmin()
                ? BootConfigService.ClearPermanent()
                : PowerActionService.RunElevated(new[] { "--energia-admin", "quitar-permanente" }) == 0;
        }
        catch (Exception ex) { Log.Error("Safe mode mark", ex); return false; }
    }
}
