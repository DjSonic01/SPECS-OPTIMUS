using System.Diagnostics;
using System.Reflection;
using Specs.Core;

namespace Specs.ViewModels;

public sealed class AboutViewModel : ObservableObject
{
    public const string SignatureText = "Edición Dj Sonic";

    public string Version =>
        Assembly.GetExecutingAssembly().GetName().Version is { } v ? $"Versión {v.Major}.{v.Minor}.{v.Build}" : "Versión 2.9";

    public string Signature => "Dj Sonic";

    public string Description =>
        "Herramienta todo-en-uno para analizar el hardware de tu PC: procesador, placa madre, memoria, " +
        "gráficos, almacenamiento con salud SMART, sensores, red, monitor en vivo con gráficos, pruebas de " +
        "rendimiento y un puntaje general con recomendaciones.";

    public string Credits =>
        "Versión en español con interfaz rediseñada, gráficos, temas e instalador: Dj Sonic.\n" +
        "Basado en SPECS — System Insight © 2026 unupunct (licencia MIT).\n" +
        "Sensores provistos por LibreHardwareMonitor 0.9.6 (licencia MPL-2.0), que usa el driver PawnIO en lugar de WinRing0.\n" +
        "Fuentes incluidas (SIL Open Font License): Press Start 2P, VT323, Orbitron, Audiowide, Bebas Neue, Righteous, Russo One, Exo 2, " +
        "Rajdhani, Teko, Oxanium, Share Tech Mono, Silkscreen, Pixelify Sans, Monoton, Bungee, Michroma, Zen Dots y Chakra Petch.\n" +
        "La optimización del sistema toma como modelo a BleachBit (limpieza) y Mem Reduct (memoria), proyectos de código abierto.";

    public string DataFolder => System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SPECS");

    public RelayCommand OpenRepoCommand { get; } = new(() => Open("https://github.com/unupunct/SPECS"));
    public RelayCommand OpenPawnCommand { get; } = new(() => Open("https://pawnio.eu/"));
    public bool PawnInstalled => Services.SensorService.IsPawnIoInstalled();
    public string PawnStatus => PawnInstalled ? "Driver de sensores PawnIO: instalado ✓" : "Driver de sensores PawnIO: no instalado (opcional, para temperaturas y ventiladores)";
    public RelayCommand OpenLogsCommand { get; } = new(() => Open(System.IO.Path.GetDirectoryName(Log.LogPath) ?? ""));

    private static void Open(string target)
    {
        try { Process.Start(new ProcessStartInfo(target) { UseShellExecute = true }); }
        catch (Exception ex) { Log.Warn($"Open {target}: {ex.Message}"); }
    }
}
