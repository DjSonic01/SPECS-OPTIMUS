using System.Windows;
using System.Windows.Media;
using Specs.Services;

namespace Specs.ViewModels;

/// <summary>Estado y opciones para leer la temperatura real del procesador.</summary>
public sealed class CpuTempHelpViewModel : ObservableObject
{
    public const string WingetCommand = "winget install namazso.PawnIO -e";
    private string _copied = "";

    public CpuTempHelpViewModel()
    {
        RefreshCommand = new RelayCommand(Refresh);
        CopyWingetCommand = new RelayCommand(() =>
        {
            try { Clipboard.SetText(WingetCommand); CopiedText = L.T("Comando copiado: pegalo en la terminal abierta como administrador."); }
            catch (Exception ex) { Log.Warn($"Copiar comando winget: {ex.Message}"); }
        });
        Refresh();
    }

    public RelayCommand RefreshCommand { get; }
    public RelayCommand CopyWingetCommand { get; }
    public RelayCommand OpenPawnCommand { get; } = new(() => DriverService.Open("https://pawnio.eu/"));
    public RelayCommand OpenCoreTempZipCommand { get; } = new(() => DriverService.Open("https://www.alcpu.com/CoreTemp/CoreTemp64.zip"));
    public RelayCommand OpenCoreTempSiteCommand { get; } = new(() => DriverService.Open("https://www.alcpu.com/CoreTemp/"));

    public string CopiedText { get => _copied; private set => Set(ref _copied, value); }

    public string PawnMark { get; private set; } = "";
    public string PawnText { get; private set; } = "";
    public Brush? PawnBrush { get; private set; }
    public string CoreTempMark { get; private set; } = "";
    public string CoreTempText { get; private set; } = "";
    public Brush? CoreTempBrush { get; private set; }
    public string AdminMark { get; private set; } = "";
    public string AdminText { get; private set; } = "";
    public Brush? AdminBrush { get; private set; }
    public string Source { get; private set; } = "";

    private static Brush? Res(string key) => Application.Current?.Resources[key] as Brush;

    private void Refresh()
    {
        bool pawn = SensorService.IsPawnIoInstalled();
        var ct = CoreTempReader.Read();
        bool admin = CleanupService.IsAdmin();
        (PawnMark, PawnBrush, PawnText) = pawn
            ? ("✔", Res("SevGoodBrush"), L.T("Driver PawnIO: instalado."))
            : ("✖", Res("SevWarningBrush"), L.T("Driver PawnIO: no está instalado."));
        (CoreTempMark, CoreTempBrush, CoreTempText) = ct is not null
            ? ("✔", Res("SevGoodBrush"), L.F("Core Temp: abierto, informa {0} núcleos (el más caliente a {1:0} °C).", ct.Cores.Count, ct.Max))
            : ("✖", Res("TextDimBrush"), L.T("Core Temp: no está abierto."));
        (AdminMark, AdminBrush, AdminText) = admin
            ? ("✔", Res("SevGoodBrush"), L.T("SPECS OPTIMUS se está ejecutando como administrador."))
            : ("✖", Res("SevWarningBrush"), L.T("SPECS OPTIMUS no se está ejecutando como administrador (PawnIO lo necesita; Core Temp no)."));
        SensorService.Instance.CpuTemperature();
        Source = L.T(SensorService.Instance.CpuTempSource);
        foreach (var n in new[] { nameof(PawnMark), nameof(PawnText), nameof(PawnBrush), nameof(CoreTempMark), nameof(CoreTempText), nameof(CoreTempBrush),
                                  nameof(AdminMark), nameof(AdminText), nameof(AdminBrush), nameof(Source) })
            OnPropertyChanged(n);
    }
}
