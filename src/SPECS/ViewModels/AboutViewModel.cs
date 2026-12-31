using System.Diagnostics;
using Specs.Core;

namespace Specs.ViewModels;

public sealed class AboutViewModel : ObservableObject
{
    public string Version => L.F("Versión {0}", AppInfo.Version);

    public string Signature => "Dj Sonic";

    /// <summary>Aportes de esta edición (cada línea se traduce por separado).</summary>
    private static readonly string[] Contributions =
    {
        "Aportes de esta edición a SPECS — System Insight:",
        "• Actualizaciones: ventana de aviso de versiones nuevas y actualización desde el programa, con un instalador que no deja una versión a medias.",
        "• Apagado programado: apagar, reiniciar o suspender a una hora, en un rato o cuando se cumplan condiciones, con aviso para cancelar o posponer; contraseña opcional, mantener despierto y línea de comandos.",
        "• Modo seguro: reinicio de una sola vez (el siguiente vuelve al modo normal) y SPECS OPTIMUS funcionando dentro, con funciones limitadas.",
        "• Apariencia: 7 temas, editor de temas con imagen de fondo, 42 skins por categorías (31 animadas; catorce reaccionan al uso de la PC), con buscador, favoritas, cambio según la hora y medición de consumo, 31 fuentes y transparencia.",
        "• Perfiles de Juego, Trabajo y Noche, y propios: skin, widgets, contador de FPS, alertas y energía de una vez, a mano, por horario o al abrir un juego.",
        "• Consumo por programa e Historial de uso, temperaturas, discos y batería, con resumen de cada mes, guardado solo en tu PC.",
        "• Problemas de Windows explicados en palabras simples y diagnóstico de red con detección de cortes.",
        "• Informe sin datos personales, copia de preferencias, campana de avisos y reporte de problemas.",
        "• Monitor en vivo con gráficos de CPU, RAM, GPU, red y discos; temperatura real del procesador (con PawnIO o, como alternativa, Core Temp), uso y temperatura por núcleo (al estilo de SpeedFan) y temperatura por zona de la placa de video sobre un mapa de la placa (NVIDIA, AMD e Intel Arc).",
        "• Contador de FPS sobre los juegos (método de PresentMon) con tiempo de cuadro, 1 % bajo, datos de CPU, GPU y RAM e historial de partidas.",
        "• Optimización: limpieza de basura y navegadores (también programada), liberación de RAM, archivos grandes y duplicados, y modo juego.",
        "• Sistema → Windows: gestor de inicio automático y desinstalador con búsqueda de restos, ambos con respaldo.",
        "• Controladores: antigüedad, sitio oficial y actualización automática de cada uno desde Windows Update, con punto de restauración.",
        "• Red: Speed test con Cloudflare (bajada, subida, latencia con carga, calificación por uso, plan contratado e historial).",
        "• Widgets de escritorio: varios a la vez, 11 estilos, reloj de agujas, núcleos de la CPU, zonas de la GPU, color, orden y tamaño por elemento, bloqueo, transparencia y estirado suave.",
        "• Interfaz con gráficos: Panel con medidores en vivo que se arma a gusto, menú que se pliega, bienvenida, puntaje del sistema, estado y espacio de los discos y núcleos del procesador.",
        "• Español, inglés y portugués (Brasil): se elige al instalar o en Configuración, que reinicia el programa y lo aplica al instante.",
        "• Instalador propio (menú Inicio, escritorio, desinstalador y actualización desde versiones anteriores), nombre SPECS OPTIMUS e ícono nuevo.",
        "• Pruebas de rendimiento con historial y comparación de antes y después, puntaje con recomendaciones, alertas, atajos de teclado, bandeja del sistema e inicio con Windows.",
        "• Informes en HTML, PDF con gráficos, JSON, CSV y TXT.",
    };

    /// <summary>Se traduce al mostrarse, línea por línea.</summary>
    public string SignatureDetail => string.Join("\n", Contributions);

    public string Description =>
        "Herramienta todo-en-uno para analizar y optimizar tu PC: procesador, placa madre, memoria, " +
        "gráficos con temperatura por zona, almacenamiento con salud SMART, sensores, red, monitor en vivo con gráficos, núcleos del procesador, contador de FPS, " +
        "historial de partidas, varios widgets de escritorio, alertas, modo juego, perfiles, gestor de inicio automático, " +
        "desinstalador con búsqueda de restos, limpieza programada, buscador de archivos grandes y duplicados, " +
        "consumo por programa, historial de uso y temperaturas, problemas de Windows explicados, diagnóstico de red, " +
        "controladores con actualización automática, apagado programado y reinicio en modo seguro, pruebas de rendimiento con historial y un puntaje general con recomendaciones.";

    /// <summary>
    /// Créditos y referencias, una línea por entrada (cada una se traduce por separado). Cada función nueva
    /// que se inspire en otro proyecto suma su línea acá y su aporte en <see cref="Contributions"/>.
    /// </summary>
    private static readonly string[] CreditLines =
    {
        "Basado en SPECS — System Insight © 2026 unupunct (licencia MIT).",
        "Copyright (c) 2026 unupunct · Copyright (c) 2026 Dj Sonic (modifications)",
        "Revisión de código: sawady (github.com/sawady).",
        "Sensores provistos por LibreHardwareMonitor 0.9.6 (licencia MPL-2.0), que usa el driver PawnIO en lugar de WinRing0.",
        "Fuentes incluidas (SIL Open Font License): Press Start 2P, VT323, Orbitron, Audiowide, Bebas Neue, Righteous, Russo One, Exo 2, Rajdhani, Teko, Oxanium, Share Tech Mono, Silkscreen, Pixelify Sans, Monoton, Bungee, Michroma, Zen Dots, Chakra Petch, Jost, Almendra, JetBrains Mono, Jersey 15, IM Fell English SC, Bangers, Rye, Bowlby One, Comic Neue, Knewave, Poppins y Ranchers.",
        "La optimización del sistema toma como modelo a BleachBit (limpieza) y Mem Reduct (memoria), proyectos de código abierto.",
        "El contador de FPS usa el mismo método que PresentMon (Intel, licencia MIT): eventos de Windows ETW.",
        "",
        "Referencias para la versión 3.1 (ideas; no se copió código de ninguno):",
        "• AMP WinOFF — AMPsoft: la idea de las funciones de apagado programado (hora, cuenta regresiva, inactividad, procesador y red, con aviso).",
        "• KShutdown — GPL-2.0: ideas, como actuar cuando se cierra un programa.",
        "• Shutter — den4b, gratuito (código cerrado): ideas para los disparadores y sus combinaciones.",
        "• Shutdown Timer Classic — Lukas Langrock, licencia MIT: ideas para la cuenta regresiva y la línea de comandos.",
        "• PowerToys Awake — Microsoft, licencia MIT: ideas para mantener el equipo despierto.",
        "",
        "Referencias para la versión 3.0 (ideas y documentación; no se copió su código):",
        "• Bulk Crap Uninstaller — Marcin Szeniak (Klocman), licencia Apache 2.0: búsqueda de restos después de desinstalar, con niveles de confianza y respaldo antes de borrar.",
        "• Autoruns — Mark Russinovich, Sysinternals (Microsoft): ubicaciones de inicio automático y columnas Descripción y Publisher.",
        "• winreg-kb — Joachim Metz, y documentación forense pública: formato de los registros BAM y UserAssist usados para «Última vez abierto».",
        "• 98.css — Jordan Scales y XP.css — Adam Hammad, licencia MIT: referencia visual de las skins clásicas estilo 98 y XP.",
        "• Estética «Frutiger Aero»: nombre acuñado por Sofi Lee (Consumer Aesthetics Research Institute). Los fondos de las skins se dibujan con formas propias.",
        "• Windows Update Agent API (Microsoft): búsqueda, descarga e instalación automática de controladores. WuMgr — David Xanatos (GPL-3.0) sirvió de referencia de uso de esa API.",
        "• SpeedFan — Alfredo Milani Comparetti: inspiración para la vista de temperatura por núcleo (las lecturas vienen de LibreHardwareMonitor).",
        "• GPU-Z — TechPowerUp: referencia de las zonas de temperatura que informa cada placa de video (chip, punto caliente y memoria) y de qué datos da cada modelo.",
        "• amdgpu_top — Umio Yasuno, licencia MIT: referencia de las zonas de las Radeon (Edge, Junction, memoria y reguladores de voltaje).",
        "• LibreHardwareMonitor: lectura de las zonas de la placa de video a través de NVAPI (NVIDIA), ADL (AMD) e IGCL (Intel).",
        "• Cloudflare Speed Test — Cloudflare, licencia MIT: método de medición del Speed test (latencia en reposo y con carga, bajada y subida) y servidores de speed.cloudflare.com.",
        "• Core Temp — ALCPU (Arthur Liberman), gratuito: su memoria compartida documentada como fuente alternativa de la temperatura del procesador cuando no se puede instalar PawnIO.",
    };

    public string Credits => string.Join("\n", CreditLines);

    public string DataFolder => System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SPECS");

    public RelayCommand OpenRepoCommand { get; } = new(() => Open("https://github.com/DjSonic01/SPECS-OPTIMUS"));
    public RelayCommand OpenReviewerCommand { get; } = new(() => Open("https://github.com/sawady"));
    public RelayCommand OpenOriginalCommand { get; } = new(() => Open("https://github.com/unupunct/SPECS"));
    public RelayCommand OpenPawnCommand { get; } = new(() => Open("https://pawnio.eu/"));
    public RelayCommand CpuTempHelpCommand { get; } = new(Views.CpuTempHelpWindow.ShowHelp);
    public bool PawnInstalled => Services.SensorService.IsPawnIoInstalled();
    public string PawnStatus => PawnInstalled ? "Driver de sensores PawnIO: instalado ✓" : "Driver de sensores PawnIO: no instalado (opcional, para temperaturas y ventiladores)";
    public RelayCommand OpenLogsCommand { get; } = new(() => Open(System.IO.Path.GetDirectoryName(Log.LogPath) ?? ""));

    private static void Open(string target) => Services.Links.Open(target);
}
