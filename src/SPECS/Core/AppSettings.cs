using System.IO;
using System.Text.Json;

namespace Specs.Core;

/// <summary>Preferencias del usuario, guardadas en %APPDATA%\SPECS\settings.json.</summary>
public sealed class AppSettings
{
    public string Theme { get; set; } = "Medianoche";
    public string Accent { get; set; } = "Azul";
    public int LiveIntervalSeconds { get; set; } = 1;
    public bool CompactNav { get; set; }
    /// <summary>Al arrancar con Windows: abrir minimizado (sólo queda el widget si está activo).</summary>
    public bool StartMinimized { get; set; } = true;
    public bool TrayIcon { get; set; } = true;
    public bool MinimizeToTray { get; set; } = true;
    public bool CloseToTray { get; set; }
    public string StartPage { get; set; } = "Panel";

    // Widget flotante de escritorio
    public bool WidgetEnabled { get; set; }
    public bool WidgetTopmost { get; set; } = true; // (obsoleto, se mantiene por compatibilidad)
    /// <summary>"escritorio" = detrás de todas las ventanas; "encima" = siempre visible.</summary>
    public string WidgetMode { get; set; } = "escritorio";
    public bool WidgetLocked { get; set; }
    public double WidgetOpacity { get; set; } = 0.85;
    public double WidgetCorner { get; set; } = 16;
    public string WidgetStyle { get; set; } = "Línea";
    public double WidgetScale { get; set; } = 1.0;
    /// <summary>Restaurar el widget como quedó en la sesión anterior (visible, posición, tamaño y opciones).</summary>
    /// <summary>Obsoleto (2.8): el widget siempre se restaura. Se conserva para leer archivos viejos.</summary>
    public bool WidgetRestore { get; set; } = true;
    // Orden de los elementos del widget (todos, encendidos o no)
    public List<string> WidgetOrder { get; set; } = new();
    // Fuentes de monitoreo (se pueden apagar para diagnosticar o aliviar el equipo)
    public bool MonSensors { get; set; } = true;
    public bool MonNetwork { get; set; } = true;
    public bool MonDiskActivity { get; set; } = true;
    // Contador de FPS (overlay)
    public bool FpsEnabled { get; set; }
    public string FpsCorner { get; set; } = "Arriba a la izquierda";
    public double FpsScale { get; set; } = 1.0;
    public string FpsFont { get; set; } = "Bahnschrift";
    public double FpsFontSize { get; set; } = 22;
    public string FpsColor { get; set; } = "Verde";
    public double FpsTextOpacity { get; set; } = 1.0;
    public double FpsBgOpacity { get; set; } = 0.45;
    public bool FpsShowFrameTime { get; set; } = true;
    public bool FpsShowLow { get; set; }
    public bool FpsShowProcess { get; set; }
    public bool FpsHotkey { get; set; } = true;
    // Optimización de RAM
    public bool RamWorkingSets { get; set; } = true;
    public bool RamSystemCache { get; set; } = true;
    public bool RamStandbyLow { get; set; } = true;
    public bool RamStandby { get; set; }
    public bool RamModified { get; set; }
    public bool RamCombine { get; set; }
    public bool RamAutoEnabled { get; set; }
    public double RamAutoThreshold { get; set; } = 85;
    public int RamAutoIntervalMin { get; set; }
    /// <summary>Orden de las unidades en Almacenamiento / Monitor en vivo y en el widget.</summary>
    public string StorageSort { get; set; } = "Letra (A → Z)";
    public string WidgetDiskSort { get; set; } = "Letra (A → Z)";
    public string WidgetFont { get; set; } = "Del tema";
    public string WidgetLabelFont { get; set; } = "Del tema";
    public string WidgetExtraFont { get; set; } = "Del tema";
    public double WidgetExtraSize { get; set; } = 11;
    /// <summary>Fuente de textos/menús y de títulos de la interfaz ("Del tema" = la del tema o skin).</summary>
    public string UiFontOverride { get; set; } = "Del tema";
    public string HeadFontOverride { get; set; } = "Del tema";
    public string WidgetTextColor { get; set; } = "Del tema";
    public string WidgetContrast { get; set; } = "Normal";
    public Dictionary<string, string> WidgetColors { get; set; } = new();
    public bool WidgetShowIcon { get; set; } = true;
    public bool WidgetShowName { get; set; } = true;
    public bool WidgetShowSignature { get; set; } = true;
    /// <summary>"Nada", "Nombre de la PC" o "Usuario".</summary>
    public string WidgetExtra { get; set; } = "Nada";
    /// <summary>Opacidad del fondo de toda la interfaz (1 = opaca).</summary>
    public double InterfaceOpacity { get; set; } = 1.0;
    public double WidgetLeft { get; set; } = double.NaN;
    public double WidgetTop { get; set; } = double.NaN;
    public List<string> WidgetItems { get; set; } = new() { "CPU", "RAM", "GPU", "Temp. CPU", "Red" };

    /// <summary>
    /// Opciones JSON: se permiten NaN/Infinity (la posición del widget sin definir es NaN; sin esto
    /// System.Text.Json fallaba y no se guardaba ninguna preferencia).
    /// </summary>
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented = true,
        NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.AllowNamedFloatingPointLiterals,
    };

    private static System.Threading.Timer? _saveTimer;
    private static readonly object SaveGate = new();

    private static string FilePath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SPECS", "settings.json");

    public static AppSettings Current { get; } = Load();

    private static AppSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                var st = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath), JsonOpts) ?? new AppSettings();
                if (st.Theme == "Arcade 16 bits · Negro clásico") st.Theme = "Negro 16-BIT";
                return st;
            }
        }
        catch (Exception ex) { Log.Warn($"Settings load: {ex.Message}"); }
        return new AppSettings();
    }

    /// <summary>Guarda en forma diferida (300 ms): mover un control deslizante no escribe el archivo cien veces.</summary>
    public void Save()
    {
        lock (SaveGate)
        {
            _saveTimer ??= new System.Threading.Timer(_ =>
            {
                // Se serializa en el hilo de la interfaz para no chocar con listas que se están modificando.
                var d = System.Windows.Application.Current?.Dispatcher;
                if (d is null) SaveNow(); else d.BeginInvoke(SaveNow);
            }, null, Timeout.Infinite, Timeout.Infinite);
            _saveTimer.Change(300, Timeout.Infinite);
        }
    }

    /// <summary>Guarda inmediatamente (al salir del programa).</summary>
    public void SaveNow()
    {
        lock (SaveGate)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
                var tmp = FilePath + ".tmp";
                File.WriteAllText(tmp, JsonSerializer.Serialize(this, JsonOpts));
                File.Move(tmp, FilePath, overwrite: true);   // escritura atómica: nunca queda un archivo a medio escribir
            }
            catch (Exception ex) { Log.Warn($"Settings save: {ex.Message}"); }
        }
    }
}
