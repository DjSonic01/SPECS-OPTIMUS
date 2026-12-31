using System.IO;
using System.Text.Json;

namespace Specs.Core;

/// <summary>Preferencias del usuario, guardadas en %APPDATA%\SPECS\settings.json.</summary>
public sealed class AppSettings : IWidgetConfig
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
    /// <summary>Panel: mostrar el desglose por núcleo.</summary>
    public bool DashboardShowCores { get; set; } = true;
    /// <summary>Panel: mostrar la temperatura por zona de la placa de video.</summary>
    public bool DashboardShowGpuZones { get; set; } = true;
    /// <summary>Idioma de la interfaz: "es", "en" o "pt" ("" = el de Windows).</summary>
    public string Language { get; set; } = "";
    /// <summary>Marca del archivo idioma.txt del instalador ya aplicado (para adoptar sólo una elección nueva).</summary>
    public long InstallerLanguageStamp { get; set; }

    // 3.3 · Programas e Historial
    /// <summary>Guardar el historial de uso, discos y batería.</summary>
    public bool HistoryEnabled { get; set; } = true;


    // ======== Funciones de la versión 3.0 ========
    // Widgets adicionales
    public List<WidgetConfig> ExtraWidgets { get; set; } = new();

    // Alertas
    public bool AlertsEnabled { get; set; } = true;
    public bool AlertCpuTemp { get; set; } = true;
    public double AlertCpuTempLimit { get; set; } = 90;
    public bool AlertGpuTemp { get; set; } = true;
    public double AlertGpuTempLimit { get; set; } = 85;
    public bool AlertDiskHealth { get; set; } = true;
    public bool AlertLowSpace { get; set; } = true;
    public double AlertLowSpacePercent { get; set; } = 10;
    public Dictionary<string, double> DiskHealthSeen { get; set; } = new();
    public DateTime DiskHealthChecked { get; set; }

    // Contador de FPS: datos extra e historial
    public bool FpsShowCpu { get; set; }
    public bool FpsShowGpu { get; set; }
    public bool FpsShowRam { get; set; }
    public bool FpsRecordSessions { get; set; } = true;
    public bool FpsBackground { get; set; }

    // Modo juego
    public bool GameModeEnabled { get; set; }
    public bool GameModePower { get; set; } = true;
    public bool GameModeRam { get; set; } = true;
    public bool GameModeCloseApps { get; set; }
    public List<string> GameModeApps { get; set; } = new();
    public bool GameModeForceClose { get; set; }
    public bool GameModeNotify { get; set; } = true;

    // Limpieza programada
    public bool CleanScheduleEnabled { get; set; }
    public string CleanScheduleFreq { get; set; } = "Semanal";
    public List<string> CleanScheduleTargets { get; set; } = new();
    public DateTime CleanScheduleLast { get; set; }
    public string CleanScheduleSummary { get; set; } = "";

    // Archivos grandes y duplicados
    public string FinderFolder { get; set; } = "";
    public double FinderMinMb { get; set; } = 100;

    // Atajos de teclado (acción → combinación, vacío = sin atajo)
    public Dictionary<string, string> Hotkeys { get; set; } = new();

    // Actualizaciones
    /// <summary>Nombre de un <see cref="UpdateMode"/>; "" = lo que diga <see cref="UpdateAuto"/>.</summary>
    public string UpdateModeName { get; set; } = "";
    /// <summary>Casilla de la 3.1: solo se lee para elegir el modo la primera vez.</summary>
    public bool UpdateAuto { get; set; } = true;
    public DateTime UpdateLastCheck { get; set; }
    /// <summary>Última versión nueva vista (para el acceso de la barra de estado tras reabrir).</summary>
    public string UpdateSeen { get; set; } = "";
    public string UpdateSkipped { get; set; } = "";
    public DateTime UpdateRemindFrom { get; set; }
    /// <summary>Versión que se mandó a instalar, hasta saber cómo terminó.</summary>
    public string UpdatePending { get; set; } = "";
    /// <summary>El modo automático no insiste antes de esta fecha.</summary>
    public DateTime UpdateAutoWaitUntil { get; set; }
    /// <summary>Versión que no se pudo instalar: el automático no la vuelve a intentar.</summary>
    public string UpdateFailed { get; set; } = "";
    /// <summary>Al instalar, la ventana no estaba a la vista: se vuelve a abrir igual.</summary>
    public bool UpdateReopenHidden { get; set; }

    // Tema personalizado
    public string CustomBg { get; set; } = "#101418";
    public string CustomPanel { get; set; } = "#161B22";
    public string CustomCard { get; set; } = "#1C232D";
    public string CustomLine { get; set; } = "#2A3442";
    public string CustomText { get; set; } = "#E8EDF3";
    public string CustomTextDim { get; set; } = "#8D97A5";
    public string CustomAccent { get; set; } = "#22C3E6";
    public double CustomCorner { get; set; } = 12;
    public string CustomImage { get; set; } = "";
    public double CustomImageOpacity { get; set; } = 0.35;
    /// <summary>Fondos animados de las skins; null = lo que diga Windows.</summary>
    public bool? AnimateSkins { get; set; }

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
    /// <summary>
    /// Mostrar los gráficos integrados al procesador aunque haya placa de video dedicada. Apagado por defecto: con una
    /// dedicada activa, la integrada casi no trabaja y su temperatura repite la del procesador.
    /// </summary>
    public bool ShowIntegratedGpu { get; set; } = false;
    /// <summary>Prueba de velocidad corta (usa menos datos).</summary>
    public bool SpeedTestShort { get; set; }
    /// <summary>Velocidad contratada en Mbps (0 = no cargada), para comparar con la prueba.</summary>
    public double SpeedPlanDown { get; set; }
    public double SpeedPlanUp { get; set; }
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
    public double WidgetValueSize { get; set; } = 100;
    public double WidgetLabelSize { get; set; } = 100;
    public Dictionary<string, double> WidgetItemSizes { get; set; } = new();
    public string WidgetCoreMode { get; set; } = "Temperatura";
    public string WidgetGpuMode { get; set; } = "Temperatura";

    // 3.3 · borrado
    /// <summary>Salud de cada disco (clave: <see cref="DiskHealthRules.Key"/>). Reemplaza a <see cref="DiskHealthSeen"/>.</summary>
    public Dictionary<string, DiskHealthMark> DiskHealthMarks { get; set; } = new();
    /// <summary>Plan y modo de energía que había antes del modo juego, hasta restaurarlos ("" = nada pendiente).</summary>
    public string GameModePrevScheme { get; set; } = "";
    public string GameModePrevOverlay { get; set; } = "";
    // 3.3 · informe
    /// <summary>Exportar informe: ocultar los datos personales y último formato elegido.</summary>
    public bool ReportHidePersonal { get; set; } = true;
    public string ReportFormat { get; set; } = "html";

    // 3.4 · resumen del mes, antes y después, Panel
    /// <summary>Avisar en la campana cuando está el resumen del mes anterior.</summary>
    public bool MonthlyNotice { get; set; } = true;
    /// <summary>Último mes anunciado ("aaaa-MM").</summary>
    public string MonthlyNoticeLast { get; set; } = "";
    /// <summary>Panel: orden de los bloques y cuáles están ocultos (ver <see cref="DashboardRules"/>).</summary>
    public List<string> DashboardOrder { get; set; } = new();
    public List<string> DashboardHidden { get; set; } = new();
    // 3.4 · apariencia y perfiles
    public List<string> FavoriteSkins { get; set; } = new();
    /// <summary>Cambiar de tema o skin según la hora.</summary>
    public bool SkinSchedule { get; set; }
    public string SkinDay { get; set; } = "Claro";
    public string SkinDayAt { get; set; } = "07:00";
    public string SkinNight { get; set; } = "Medianoche";
    public string SkinNightAt { get; set; } = "20:00";
    /// <summary>Perfiles guardados (vacío = los tres de fábrica sin cambios).</summary>
    public List<Profile> Profiles { get; set; } = new();
    /// <summary>Perfil elegido a mano ("" = ninguno).</summary>
    public string ActiveProfile { get; set; } = "";
    /// <summary>Lo que había antes del perfil activo, hasta restaurarlo.</summary>
    public List<BackupEntry> ProfileBackup { get; set; } = new();
    // 3.4 · ventana y menú
    /// <summary>Última versión nueva anotada en la campana: cada una se anota una sola vez.</summary>
    public string UpdateBellVersion { get; set; } = "";
    /// <summary>La bienvenida ya se vio (o se saltó).</summary>
    public bool WelcomeDone { get; set; }
    /// <summary>Se pueden plegar las secciones del menú.</summary>
    public bool NavFolding { get; set; } = true;
    /// <summary>Secciones plegadas (nombres de <see cref="NavRules.Groups"/>).</summary>
    public List<string> NavFolded { get; set; } = new();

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

    /// <summary>true si al arrancar no había archivo de preferencias: instalación nueva.</summary>
    public static bool IsNew { get; private set; }

    /// <summary>Procesos cortos (apagado programado): leen las preferencias pero nunca las guardan.</summary>
    public static bool ReadOnly { get; set; }

    /// <summary>true si el archivo de preferencias existe pero no se pudo leer (no se reemplaza a ciegas).</summary>
    public static bool LoadFailed { get; private set; }

    private static AppSettings Load()
    {
        if (!File.Exists(FilePath))
        {
            IsNew = true;
            return new AppSettings();
        }
        // Reintentos: al reiniciar, la instancia anterior puede estar terminando de guardar el archivo.
        for (int attempt = 0; attempt < 10; attempt++)
        {
            try
            {
                var st = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath), JsonOpts) ?? new AppSettings();
                if (st.Theme == "Arcade 16 bits · Negro clásico") st.Theme = "Negro 16-BIT";
                return st;
            }
            catch (IOException ex) when (attempt < 9) { Log.Warn($"Settings load (intento {attempt + 1}): {ex.Message}"); Thread.Sleep(150); }
            catch (Exception ex)
            {
                Log.Warn($"Settings load: {ex.Message}");
                // archivo dañado: se guarda una copia antes de que se escriba uno nuevo
                try { File.Copy(FilePath, FilePath + ".danado", overwrite: true); } catch (Exception copy) { Log.Warn($"Settings: no se pudo copiar el archivo dañado: {Log.Cause(copy)}"); }
                break;
            }
        }
        LoadFailed = true;
        return new AppSettings();
    }

    /// <summary>Guarda en forma diferida (300 ms): mover un control deslizante no escribe el archivo cien veces.</summary>
    public void Save()
    {
        if (ReadOnly) return;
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
        if (ReadOnly) return;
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
