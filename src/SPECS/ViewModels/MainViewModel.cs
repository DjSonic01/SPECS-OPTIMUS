using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Windows;
using Microsoft.Win32;
using Specs.Core;
using Specs.Models;
using Specs.Services;

namespace Specs.ViewModels;

public sealed class NavItem : ObservableObject
{
    private bool _hidden, _dot, _tabStop;
    public string Name { get; init; } = "";
    public string Glyph { get; init; } = "";
    public string Group { get; init; } = "";
    public string Tip { get; init; } = "";
    /// <summary>Ícono vectorial propio (si no hay, se usa el glifo de Segoe).</summary>
    public System.Windows.Media.Geometry? Icon { get; init; }
    public bool HasIcon => Icon is not null;
    public bool HasGlyph => Icon is null;
    public object ViewModel { get; init; } = null!;
    public NavSection Section { get; set; } = null!;
    /// <summary>Está en una sección plegada.</summary>
    public bool IsHidden { get => _hidden; set => Set(ref _hidden, value); }
    /// <summary>Donde entra el Tab al menú: la opción de la página abierta.</summary>
    public bool IsTabStop { get => _tabStop; set => Set(ref _tabStop, value); }
    /// <summary>Punto de versión nueva.</summary>
    public bool HasDot { get => _dot; set { if (Set(ref _dot, value)) OnPropertyChanged(nameof(Spoken)); } }
    public string Spoken => HasDot ? L.T(Name) + ", " + L.T("hay una versión nueva") : L.T(Name);
}

public sealed class MainViewModel : ObservableObject
{
    private object? _currentViewModel;
    private NavItem? _selectedNav;
    private string _searchText = "";
    private string _status = "Recopilando información del sistema…";
    private string _toast = "";
    private bool _isBusy = true;
    private List<StorageDevice> _storageDevices = new();
    private CancellationTokenSource? _toastCts;

    public DashboardViewModel Dashboard { get; }
    public SectionViewModel CpuSection { get; } = new("Procesador (CPU)", "", "Modelo, frecuencias, caché e instrucciones");
    public SectionViewModel BoardSection { get; } = new("Placa madre", "", "Placa base, BIOS/UEFI, arranque seguro y TPM");
    public SectionViewModel MemorySection { get; } = new("Memoria", "", "Módulos instalados, velocidad y uso");
    public SectionViewModel GpuSection { get; } = new("Gráficos", "", "Placa de video, controladores y monitores");
    public SectionViewModel OsSection { get; } = new("Sistema operativo", "", "Windows, activación, energía y seguridad");
    public WindowsHubViewModel WindowsHub { get; }
    public NetworkHubViewModel NetworkHub { get; }
    public StorageViewModel Storage { get; }
    public BenchmarkViewModel Benchmarks { get; }
    public SectionViewModel SensorsSection { get; } = new("Sensores", "", "Temperaturas, ventiladores, voltajes y consumo");
    public LiveMonitorViewModel LiveMonitor { get; } = new();
    public ProgramUsageViewModel Programs { get; } = new();
    public HistoryService HistoryRecorder { get; }
    public HistoryViewModel History { get; }
    public SectionViewModel NetworkSection { get; } = new NetworkSectionViewModel("Red", "", "Adaptadores, IP, DNS, Wi-Fi y prueba de velocidad");
    public SectionViewModel PeripheralsSection { get; } = new("USB y audio", "", "Dispositivos USB, audio y batería");
    public ScoreViewModel Score { get; } = new();
    public SettingsViewModel Settings { get; }
    public AboutViewModel About { get; } = new();
    public WidgetViewModel Widget { get; }
    public WidgetsViewModel Widgets { get; }
    public AlertService Alerts { get; }
    public GameModeService GameMode { get; }
    public ScheduledCleanupService CleanupScheduler { get; }
    public HotkeyService Hotkeys { get; }
    public ConfigExtrasViewModel ConfigExtras { get; }
    public DriversViewModel Drivers { get; } = new();
    public ConfigViewModel Config { get; }
    public OptimizationViewModel Optimization { get; }
    public FpsViewModel Fps { get; }
    public PowerViewModel Power { get; } = new();
    public SkinScheduleService SkinSchedule { get; }
    public ProfileService Profiles { get; }
    /// <summary>Franja de modo seguro (null en un arranque normal).</summary>
    public SafeModeViewModel? SafeStrip { get; }

    public ObservableCollection<NavItem> NavItems { get; } = new();
    public List<NavSection> NavSections { get; } = new();
    public ObservableCollection<SearchHit> SearchResults { get; } = new();

    public UpdateService Updates => UpdateService.Instance;
    public RelayCommand OpenUpdateCommand { get; } = new(Views.UpdateWindow.Open);

    public RelayCommand ExportCommand { get; }
    public RelayCommand RefreshCommand { get; }
    public RelayCommand ClearSearchCommand { get; }
    public RelayCommand RunAsAdminCommand { get; }
    public RelayCommand OpenSettingsCommand { get; }
    public RelayCommand<NavItem> NavigateCommand { get; }

    public MainViewModel()
    {
        Dashboard = new DashboardViewModel(LiveMonitor);
        Dashboard.LayoutChanged += SyncActivity;
        Benchmarks = new BenchmarkViewModel(LiveMonitor, DiskModel);
        Storage = new StorageViewModel(LiveMonitor);
        Settings = new SettingsViewModel();
        WindowsHub = new WindowsHubViewModel(OsSection);
        NetworkHub = new NetworkHubViewModel(NetworkSection);
        Widget = new WidgetViewModel(LiveMonitor, Dashboard);
        Widgets = new WidgetsViewModel(Widget, LiveMonitor, Dashboard);
        Fps = new FpsViewModel(LiveMonitor);
        Settings.Widget = Widget;
        Alerts = new AlertService(LiveMonitor);
        HistoryRecorder = new HistoryService(LiveMonitor);
        History = new HistoryViewModel(HistoryRecorder);
        HistoryRecorder.MonthReady += month => NoticeService.Instance.Post(L.T("Resumen del mes"),
            L.F("El resumen de {0} está listo.", MonthlyViewModel.MonthName(month)), quiet: true, action: () =>
            {
                History.ShowMonth(month);
                SelectedNav = NavItems.First(n => n.ViewModel == History);
            });
        GameMode = new GameModeService();
        CleanupScheduler = new ScheduledCleanupService();
        Hotkeys = new HotkeyService(new HotkeyAction[]
        {
            new("fps", "Mostrar u ocultar el contador de FPS", "Ctrl+Shift+F", () => Fps.IsEnabled = !Fps.IsEnabled),
            new("widget", "Mostrar u ocultar los widgets", "", () => Widgets.ToggleAll()),
            new("ram", "Liberar memoria RAM", "", () => Optimization!.FreeRamCommand.Execute(null)),
            new("clean", "Limpieza rápida (categorías de la limpieza programada)", "", () => _ = CleanupScheduler.RunAsync(scheduled: false)),
            new("gamemode", "Activar o desactivar el modo juego", "", () => Optimization!.GameMode.Enabled = !Optimization.GameMode.Enabled),
            new("open", "Abrir SPECS OPTIMUS", "", () => App.Tray?.ShowWindow()),
            new("power-cancel", "Cancelar apagados programados", "", () => PowerLock.Require(PowerScheduleService.Instance.CancelAll)),
        });
        ConfigExtras = new ConfigExtrasViewModel(Alerts, Hotkeys);
        ConfigExtras.HotkeysChanged += () => Fps.RefreshHotkey();
        SkinSchedule = new SkinScheduleService(Settings);
        Settings.Schedule = SkinSchedule;
        Profiles = new ProfileService(Settings, Widgets, Fps, ConfigExtras, GameMode, SkinSchedule);
        Config = new ConfigViewModel(Settings, Widget, ConfigExtras) { History = History, Profiles = new ProfilesViewModel(Profiles) };
        Optimization = new OptimizationViewModel(Dashboard, GameMode);

        void Nav(string group, string name, string glyph, object vm, string tip)
            => NavItems.Add(new NavItem { Group = group, Name = name, Glyph = glyph, ViewModel = NotInSafeModeViewModel.Replace(vm), Tip = tip });

        Nav("GENERAL", "Panel", "", Dashboard, "Resumen visual del equipo y su estado");
        Nav("GENERAL", "Monitor en vivo", "", LiveMonitor, "Gráficos en tiempo real de uso, red y temperaturas");
        Nav("GENERAL", "Consumo por programa", "\uE9D9", Programs, "Qué programas están usando el procesador, la memoria, el disco y la placa de video");
        Nav("GENERAL", "Historial", "\uE81C", History, "Uso, temperaturas, salud de discos y batería a lo largo del tiempo");
        Dashboard.ProgramsTarget = NavItems.First(n => n.ViewModel == Programs);
        Nav("GENERAL", "Contador de FPS", "", Fps, "Contador de cuadros por segundo superpuesto sobre juegos y programas");
        Nav("GENERAL", "Puntaje del sistema", "", Score, "Calificación 0–100 y recomendaciones");
        Nav("HARDWARE", "Procesador", "", CpuSection, CpuSection.Subtitle);
        Nav("HARDWARE", "Placa madre", "", BoardSection, BoardSection.Subtitle);
        Nav("HARDWARE", "Memoria", "", MemorySection, MemorySection.Subtitle);
        Nav("HARDWARE", "Gráficos", "", GpuSection, GpuSection.Subtitle);
        Nav("HARDWARE", "Almacenamiento", "", Storage, "Discos, salud SMART y vida útil");
        Nav("HARDWARE", "Sensores", "", SensorsSection, SensorsSection.Subtitle);
        Nav("SISTEMA", "Windows", "", WindowsHub, "Información de Windows, inicio automático y desinstalador de programas");
        Nav("SISTEMA", "Red", "", NetworkHub, NetworkSection.Subtitle);
        Nav("SISTEMA", "USB y audio", "", PeripheralsSection, PeripheralsSection.Subtitle);
        Nav("SISTEMA", "Controladores", "\uE950", Drivers, "Versión y antigüedad de los controladores, con enlace al fabricante");
        NavItems.Add(new NavItem { Group = "HERRAMIENTAS", Name = "Optimización del sistema", ViewModel = Optimization,
            Icon = (System.Windows.Media.Geometry)System.Windows.Application.Current.FindResource("OptimizeIconGeometry"),
            Tip = "Limpiar archivos basura, caché y cookies de navegadores, liberar espacio en disco y memoria RAM" });
        Nav("HERRAMIENTAS", "Pruebas de rendimiento", "", Benchmarks, "Pruebas de disco, CPU y RAM");
        Nav("HERRAMIENTAS", "Apagado programado", "\uE7E8", Power, "Apagar, reiniciar o suspender el equipo más tarde, y mantenerlo despierto");
        Nav("HERRAMIENTAS", "Apariencia", "", Settings, "Temas, skins, transparencia y widget");
        Nav("HERRAMIENTAS", "Widget", "", Widgets, "Contenido, gráficos, fuentes y aspecto del widget de escritorio");
        Nav("HERRAMIENTAS", "Configuración", "", Config, "Inicio con Windows, bandeja del sistema y widget");
        Nav("HERRAMIENTAS", "Acerca de", "", About, "Versión, créditos y licencia");

        _selectedNav = (App.OpenConfigOnStart ? NavItems.FirstOrDefault(n => n.ViewModel == Config) : null)
                       ?? NavItems.FirstOrDefault(n => n.Name == AppSettings.Current.StartPage) ?? NavItems[0];
        _currentViewModel = _selectedNav.ViewModel;
        BuildSections();

        ExportCommand = new RelayCommand(Export);
        RefreshCommand = new RelayCommand(() => _ = LoadAsync());
        ClearSearchCommand = new RelayCommand(() => SearchText = "");
        RunAsAdminCommand = new RelayCommand(() => PowerFlow.Leave(RelaunchAsAdmin));
        OpenSettingsCommand = new RelayCommand(() => SelectedNav = NavItems.First(n => n.ViewModel == Settings));
        NavigateCommand = new RelayCommand<NavItem>(n => { if (n is not null) SelectedNav = n; });
        Settings.PageNames = NavItems.Select(n => n.Name).ToArray();
        if (SafeMode.Active) SafeStrip = new SafeModeViewModel(this);
        UpdateService.Instance.Work = CurrentWork;
    }

    /// <summary>Tarea en curso que una actualización cortaría, o null.</summary>
    private string? CurrentWork()
    {
        if (Benchmarks.IsRunning) return "Hay una prueba de rendimiento en curso.";
        if (NetworkHub.SpeedTest is SpeedTestViewModel { IsRunning: true }) return "Hay un Speed test en curso.";
        if (NetworkHub.Diagnostics is NetDiagViewModel { IsRunning: true }) return "Hay un diagnóstico de red en curso.";
        if (Optimization.IsBusy || CleanupScheduler.IsRunning) return "Hay una limpieza en curso.";
        if (Drivers.IsWorking) return "Se están actualizando controladores.";
        if (WindowsHub.Uninstaller.IsBusy) return "Hay una desinstalación en curso.";
        if (FpsMonitor.Instance.HasSession || GameMode.IsActive) return "Hay una partida en curso.";
        return null;
    }

    public object? CurrentViewModel
    {
        get => _currentViewModel;
        set => Set(ref _currentViewModel, value);
    }

    public string CurrentTitle => SelectedNav?.Name ?? "";

    public NavItem? SelectedNav
    {
        get => _selectedNav;
        set
        {
            if (Set(ref _selectedNav, value) && value is not null)
            {
                SearchText = "";
                CurrentViewModel = value.ViewModel;
                ShowSections();
                SyncActivity();
                OnPropertyChanged(nameof(CurrentTitle));
                if (value.ViewModel is ScoreViewModel && !Score.IsLoading &&
                    (Benchmarks.CpuResult ?? (object?)Benchmarks.RamResult ?? Benchmarks.DiskResult) is not null)
                    RecomputeScore();
            }
        }
    }

    // ---------------- secciones del menú ----------------

    private void BuildSections()
    {
        foreach (var name in NavRules.Groups)
        {
            var section = new NavSection(name, ToggleSection, FoldAll);
            NavSections.Add(section);
            foreach (var item in NavItems.Where(n => n.Group == name)) item.Section = section;
        }
        Settings.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(SettingsViewModel.CompactNav) or nameof(SettingsViewModel.NavFolding)) ShowSections();
        };
        UpdateService.Instance.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName != nameof(UpdateService.Progress)) ShowSections();
        };
        ShowSections();
    }

    private void ToggleSection(string name) => SetFolded(NavRules.Toggle(AppSettings.Current.NavFolded, name));
    private void FoldAll(bool fold) => SetFolded(fold ? NavRules.Groups.ToList() : new());

    private void SetFolded(List<string> folded)
    {
        AppSettings.Current.NavFolded = folded;
        AppSettings.Current.Save();
        ShowSections();
    }

    private void ShowSections()
    {
        var s = AppSettings.Current;
        // El punto va en Configuración, que es donde está la actualización.
        foreach (var item in NavItems.Where(n => ReferenceEquals(n.ViewModel, Config))) item.HasDot = Updates.HasNotice;
        foreach (var section in NavSections)
        {
            bool folded = NavRules.IsFolded(section.Name, s.NavFolded, s.NavFolding, s.CompactNav), dot = false;
            foreach (var item in NavItems.Where(n => ReferenceEquals(n.Section, section)))
            {
                item.IsHidden = folded;
                item.IsTabStop = !folded && ReferenceEquals(item, SelectedNav);
                dot |= item.HasDot;
            }
            section.Show(s.NavFolding && !s.CompactNav, folded, ReferenceEquals(SelectedNav?.Section, section), dot);
        }
    }

    private bool _windowShown;
    private object? _liveView;

    /// <summary>La ventana principal está a la vista (ni oculta ni minimizada).</summary>
    public void SetWindowShown(bool shown)
    {
        if (shown == _windowShown) return;
        _windowShown = shown;
        SyncActivity();
    }

    /// <summary>Sólo mide lo que se está mirando: lo demás queda detenido o en segundo plano.</summary>
    private void SyncActivity()
    {
        var view = _windowShown ? SelectedNav?.ViewModel : null;
        var live = view is LiveMonitorViewModel or StorageViewModel || view is DashboardViewModel { NeedsLive: true } ? view : null;
        if (live != _liveView)
        {
            // primero la suscripción nueva: así el muestreo no se detiene y vuelve a arrancar
            if (live is not null) LiveMonitor.Subscribe(live);
            if (_liveView is not null) LiveMonitor.Unsubscribe(_liveView);
            _liveView = live;
        }
        Dashboard.SetActive(ReferenceEquals(view, Dashboard));
        Programs.SetActive(ReferenceEquals(view, Programs));
        History.SetActive(ReferenceEquals(view, History));
    }

    public string Status { get => _status; set => Set(ref _status, value); }
    public bool IsBusy { get => _isBusy; set => Set(ref _isBusy, value); }

    /// <summary>Mensaje flotante breve (se oculta solo).</summary>
    public string Toast { get => _toast; set { Set(ref _toast, value); OnPropertyChanged(nameof(HasToast)); } }
    public bool HasToast => !string.IsNullOrEmpty(Toast);


    public async void ShowToast(string message)
    {
        _toastCts?.Cancel();
        var cts = _toastCts = new CancellationTokenSource();
        Toast = message;
        try { await Task.Delay(3500, cts.Token); Toast = ""; } catch (TaskCanceledException) { /* otro aviso reemplazó a este */ }
    }

    public bool IsAdministrator
    {
        get
        {
            try
            {
                using var identity = System.Security.Principal.WindowsIdentity.GetCurrent();
                return new System.Security.Principal.WindowsPrincipal(identity)
                    .IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);
            }
            catch { return false; }
        }
    }

    public bool IsNotAdministrator => !IsAdministrator;
    public string PrivilegeNote => IsAdministrator ? "Administrador — acceso completo a sensores" : "Usuario estándar — algunos sensores limitados";

    private void RelaunchAsAdmin()
    {
        try
        {
            var exe = Environment.ProcessPath;
            if (string.IsNullOrEmpty(exe)) return;
            AppSettings.Current.SaveNow();
            // Se libera la instancia única ANTES de lanzar la nueva: si no, la instancia elevada podía creer
            // que ya había otra abierta y cerrarse sola.
            App.ReleaseSingleInstance();
            Process.Start(new ProcessStartInfo(exe, App.RelaunchArg) { UseShellExecute = true, Verb = "runas" });
            if (App.Tray is { } tray) tray.Exit(); else Application.Current.Shutdown();
        }
        catch (System.ComponentModel.Win32Exception)
        {
            App.ReacquireSingleInstance();
            ShowToast("Se canceló la elevación a administrador.");
        }
        catch (Exception ex)
        {
            App.ReacquireSingleInstance();
            Log.Error("Relaunch as admin failed", ex);
            ShowToast(L.F("No se pudo reiniciar como administrador: {0}", ex.Message));
        }
    }

    // ---------------- carga de datos ----------------

    /// <summary>Ejecuta un recolector en segundo plano; si falla, registra el error y devuelve un valor de reemplazo.</summary>
    private static async Task<T> Safe<T>(Func<T> work, T fallback, string what)
    {
        try { return await Task.Run(work); }
        catch (Exception ex)
        {
            Log.Error($"Collector '{what}' failed", ex);
            return fallback;
        }
    }

    private static InfoGroup ErrorGroup(string title) =>
        new InfoGroup(title).Add("Estado", "No se pudo leer esta información (ver registro)", Severity.Warning);

    public async Task LoadAsync()
    {
        IsBusy = true;
        Status = "Recopilando información del sistema…";
        var sw = Stopwatch.StartNew();

        var cpuTask = Safe(CpuService.Collect, ErrorGroup("Procesador"), "cpu");
        var boardTask = Safe(BoardService.Collect, ErrorGroup("Placa madre y firmware"), "board");
        var memTask = Safe(() => MemoryService.Collect().ToList(), new List<InfoGroup> { ErrorGroup("Memoria") }, "memory");
        var gpuTask = Safe(() => GpuService.Collect().ToList(), new List<InfoGroup> { ErrorGroup("Gráficos") }, "gpu");
        var osTask = Safe(OsInfoService.Collect, ErrorGroup("Sistema operativo"), "os");
        var netTask = Safe(() => NetworkService.Collect().ToList(), new List<InfoGroup> { ErrorGroup("Red") }, "network");
        var usbTask = Safe(UsbService.Collect, ErrorGroup("Dispositivos USB"), "usb");
        var audioTask = Safe(AudioService.Collect, ErrorGroup("Dispositivos de audio"), "audio");
        var batteryTask = Safe(BatteryService.Collect, null, "battery");
        var storageTask = Safe(() =>
        {
            var devices = StorageService.Collect();
            try { SmartService.Enrich(devices); } catch (Exception ex) { Log.Error("SMART enrich failed", ex); }
            try { SensorService.Instance.Open(); SensorService.Instance.EnrichStorage(devices); } catch (Exception ex) { Log.Error("Sensor enrich failed", ex); }
            foreach (var d in devices)
                try { HealthAnalyzer.Analyze(d); } catch (Exception ex) { Log.Error("Health analyze failed", ex); }
            return devices;
        }, new List<StorageDevice>(), "storage");

        CpuSection.SetGroups(new[] { await cpuTask });
        BoardSection.SetGroups(new[] { await boardTask });
        MemorySection.SetGroups(await memTask);
        GpuSection.SetGroups(await gpuTask);
        OsSection.SetGroups(new[] { await osTask });
        var netGroups = await netTask;
        try
        {
            if (SpeedTestViewModel.LastResultGroup() is { } speedGroup) netGroups.Insert(Math.Min(1, netGroups.Count), speedGroup);
        }
        catch (Exception ex) { Log.Error("Speed test result failed", ex); }
        NetworkSection.SetGroups(netGroups);

        var peripherals = new List<InfoGroup> { await usbTask, await audioTask };
        var battery = await batteryTask;
        if (battery is not null) peripherals.Insert(0, battery);
        PeripheralsSection.SetGroups(peripherals);

        _storageDevices = await storageTask;
        try
        {
            Storage.SetDevices(_storageDevices);
            Widget.RebuildRows(); // ordena las unidades del widget con tamaño y salud ya conocidos
        }
        catch (Exception ex) { Log.Error("Storage view failed", ex); }

        HistoryRecorder.RecordDisks(_storageDevices);

        try { BuildDashboard(); }
        catch (Exception ex) { Log.Error("Dashboard build failed", ex); Dashboard.IsLoading = false; }
        Status = L.F("Listo — análisis completado en {0:0.0} s", sw.Elapsed.TotalSeconds);
        IsBusy = false;

        var sensorGroups = await Safe(() => SensorService.Instance.CollectAll().ToList(), new List<InfoGroup>(), "sensors");
        try
        {
        bool pawn = SensorService.IsPawnIoInstalled();
        SensorService.Instance.CpuTemperature();   // deja calculado el origen de la lectura
        sensorGroups.Insert(0, new InfoGroup("Driver de sensores")
            .Add("PawnIO", pawn ? "Instalado" : "No instalado — sin él no se leen temperatura de CPU, ventiladores ni voltajes",
                 pawn ? Severity.Good : Severity.Warning)
            .AddIf(!pawn && !SafeMode.Active, "Cómo instalarlo", "Descargalo del sitio oficial (pawnio.eu) desde Acerca de → «Descargar driver PawnIO». Es un driver firmado que reemplaza a WinRing0, el que Windows Defender bloquea. Si no se puede instalar, abrí Core Temp (alcpu.com) y SPECS OPTIMUS toma la temperatura de ahí.")
            .Add("Origen de la temperatura de CPU", SensorService.Instance.CpuTempSource,
                 SensorService.Instance.CpuTempIsReal ? Severity.Good : Severity.Warning)
            .AddIf(!SensorService.Instance.CpuTempIsReal, "Temperatura real del procesador", SensorService.Instance.CpuTempHint)
            .Add("Permisos", IsAdministrator ? "Administrador" : "Usuario estándar — usá «Ejecutar como administrador» para todos los sensores",
                 IsAdministrator ? Severity.Good : Severity.None));
        }
        catch (Exception ex) { Log.Error("Sensor driver info failed", ex); }
        SensorsSection.SetGroups(sensorGroups);

        var score = await Safe(() => ScoreService.Compute(_storageDevices, null, null, null), null, "score");
        if (score is not null)
        {
            Score.SetScore(score);
            Dashboard.SetScore(score.Overall);
        }
    }

    /// <summary>Modelo del disco de una unidad ("" si no se sabe).</summary>
    private string DiskModel(string root) =>
        _storageDevices.FirstOrDefault(d => d.Volumes.Any(v => v.DriveLetter.Length > 0 && root.StartsWith(v.DriveLetter.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)))?.Model ?? "";

    public void RecomputeScore()
    {
        var score = ScoreService.Compute(_storageDevices, Benchmarks.CpuResult, Benchmarks.RamResult, Benchmarks.DiskResult);
        Score.SetScore(score);
        Dashboard.SetScore(score.Overall);
    }

    private static string Get(SectionViewModel s, string name)
        => s.Groups.SelectMany(g => g.Items).FirstOrDefault(i => i.Name == name)?.Value ?? "—";

    private void BuildDashboard()
    {
        var os = OsSection;
        var gpuGroup = GpuSection.Groups.FirstOrDefault();
        var cards = new List<DashboardCard>
        {
            new() { Title = "Equipo", Value = Environment.MachineName, Sub = L.F("Usuario: {0}", Environment.UserName), Glyph = "", Target = NavItems.First(n => n.ViewModel == WindowsHub) },
            new() { Title = "Windows", Value = Get(os, "Edición").Replace("Microsoft ", ""), Sub = L.F("Compilación {0}", Get(os, "Compilación")), Glyph = "", Target = NavItems.First(n => n.ViewModel == WindowsHub) },
            new() { Title = "Procesador", Value = Get(CpuSection, "Modelo"), Sub = Get(CpuSection, "Núcleos / Hilos"), Glyph = "", Target = NavItems.First(n => n.ViewModel == CpuSection) },
            new() { Title = "Gráficos", Value = gpuGroup?.Items.FirstOrDefault(i => i.Name == "Modelo")?.Value ?? "—", Sub = L.F("Controlador {0}", gpuGroup?.Items.FirstOrDefault(i => i.Name == "Versión del controlador")?.Value ?? "—"), Glyph = "", Target = NavItems.First(n => n.ViewModel == GpuSection) },
            new() { Title = "Memoria", Value = Get(MemorySection, "RAM instalada"), Sub = L.F("En uso: {0}", Get(MemorySection, "Uso actual")), Glyph = "", Target = NavItems.First(n => n.ViewModel == MemorySection) },
            new() { Title = "Placa madre", Value = $"{Get(BoardSection, "Fabricante")} {Get(BoardSection, "Modelo")}", Sub = $"BIOS {Get(BoardSection, "Versión del BIOS")}", Glyph = "", Target = NavItems.First(n => n.ViewModel == BoardSection) },
            new() { Title = "Almacenamiento", Value = L.F("{0} unidad(es), {1}", _storageDevices.Count, Format.Bytes(_storageDevices.Aggregate(0UL, (a, d) => a + d.SizeBytes))), Sub = string.Join(" · ", _storageDevices.Take(3).Select(d => d.TypeDisplay)), Glyph = "", Target = NavItems.First(n => n.ViewModel == Storage) },
            new() { Title = "Encendido hace", Value = Get(os, "Tiempo encendido"), Sub = L.F("Instalado el {0}", Get(os, "Fecha de instalación")), Glyph = "", Target = NavItems.First(n => n.ViewModel == WindowsHub) },
        };

        double worstHealth = _storageDevices.Where(d => d.HealthPercent >= 0).Select(d => d.HealthPercent).DefaultIfEmpty(-1).Min();
        var healthSev = worstHealth < 0 ? Severity.None :
            worstHealth >= 90 ? Severity.Excellent : worstHealth >= 70 ? Severity.Good :
            worstHealth >= 40 ? Severity.Warning : Severity.Critical;

        float? cpuTemp = null;
        try { SensorService.Instance.Update(); cpuTemp = SensorService.Instance.CpuTemperature(); }
        catch (Exception ex) { Log.Error("CPU temperature failed", ex); }
        double? maxDiskTemp = _storageDevices.Where(d => d.TemperatureC is not null).Select(d => d.TemperatureC).Max();
        double? hottest = new[] { (double?)cpuTemp, maxDiskTemp }.Where(t => t is not null).Max();
        var tempSev = hottest is null ? Severity.None :
            hottest >= 85 ? Severity.Critical : hottest >= 70 ? Severity.Warning : Severity.Good;

        bool anyCritical = _storageDevices.Any(d => d.HealthSeverity == Severity.Critical);
        var overallSev = anyCritical ? Severity.Critical : healthSev == Severity.None ? Severity.Good : healthSev;
        var perf = _storageDevices.Where(d => d.PerformancePercent >= 0).Select(d => d.PerformancePercent).DefaultIfEmpty(-1).Min();

        var health = new List<DashboardCard>
        {
            new() { Title = "Estado general", Value = overallSev switch { Severity.Critical => "Requiere atención", Severity.Warning => "Degradado", _ => "Saludable" }, Sub = "Resumen del sistema", Glyph = "", Severity = overallSev },
            new() { Title = "Salud de discos", Value = worstHealth >= 0 ? $"{worstHealth:0}%" : "n/d", Sub = "Unidad más gastada", Glyph = "", Severity = healthSev, Target = NavItems.First(n => n.ViewModel == Storage) },
            new() { Title = "Rendimiento de discos", Value = perf >= 0 ? $"{perf:0}%" : "n/d", Sub = "Estimado", Glyph = "", Severity = perf < 0 ? Severity.None : perf >= 80 ? Severity.Good : Severity.Warning, Target = NavItems.First(n => n.ViewModel == Benchmarks) },
            new() { Title = "Temperatura", Value = hottest is { } h ? $"{h:0} °C" : "n/d", Sub = "Sensor más caliente", Glyph = "", Severity = tempSev, Target = NavItems.First(n => n.ViewModel == SensorsSection) },
        };

        Dashboard.SetCards(cards, health);
        Dashboard.SetVolumes(_storageDevices.SelectMany(d => d.Volumes));
        Dashboard.Greeting = DateTime.Now.Hour switch
        {
            < 12 => L.F("Buen día, {0}", Environment.UserName),
            < 20 => L.F("Buenas tardes, {0}", Environment.UserName),
            _ => L.F("Buenas noches, {0}", Environment.UserName),
        };
    }

    // ---------------- búsqueda ----------------

    public string SearchText
    {
        get => _searchText;
        set
        {
            if (!Set(ref _searchText, value)) return;
            RunSearch(value);
            OnPropertyChanged(nameof(IsSearchActive));
        }
    }

    public bool IsSearchActive => !string.IsNullOrWhiteSpace(SearchText);

    private void RunSearch(string query)
    {
        SearchResults.Clear();
        if (string.IsNullOrWhiteSpace(query) || query.Length < 2) return;

        var sections = new (string Name, IEnumerable<InfoGroup> Groups)[]
        {
            ("Procesador", CpuSection.Groups),
            ("Placa madre", BoardSection.Groups),
            ("Memoria", MemorySection.Groups),
            ("Gráficos", GpuSection.Groups),
            ("Sistema operativo", OsSection.Groups),
            ("Almacenamiento", Storage.Devices.Select(d => d.Details)),
            ("Sensores", SensorsSection.Groups),
            ("Red", NetworkSection.Groups),
            ("USB y audio", PeripheralsSection.Groups),
        };

        foreach (var (name, groups) in sections)
            foreach (var g in groups)
                foreach (var i in g.Items)
                    if (i.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                        i.Value.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                        g.Title.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                        name.Contains(query, StringComparison.OrdinalIgnoreCase))
                    {
                        SearchResults.Add(new SearchHit(name, g.Title, i));
                        if (SearchResults.Count >= 200) return;
                    }
    }

    // ---------------- export ----------------

    private async void Export()
    {
        if (Views.ExportWindow.Ask() is not { } options) return;
        bool hide = options.HidePersonal;
        var dlg = new SaveFileDialog
        {
            Title = L.T("Exportar informe de SPECS OPTIMUS"),
            // sin el nombre de la PC cuando se ocultan los datos
            FileName = $"SPECS-OPTIMUS-{(hide ? L.T("informe") : Environment.MachineName)}-{DateTime.Now:yyyyMMdd-HHmm}",
            DefaultExt = options.Extension,
            Filter = options.Filter
        };
        if (dlg.ShowDialog() != true) return;

        try
        {
            Status = L.T("Preparando el informe…");
            var known = hide ? await Task.Run(PersonalData.Collect) : null;
            RecomputeScore();
            var data = new ReportData
            {
                Sections = new Dictionary<string, List<InfoGroup>>
                {
                    ["CPU"] = CpuSection.Groups.ToList(),
                    ["Placa madre y firmware"] = BoardSection.Groups.ToList(),
                    ["Memoria"] = MemorySection.Groups.ToList(),
                    ["Gráficos"] = GpuSection.Groups.ToList(),
                    ["Sistema operativo"] = OsSection.Groups.ToList(),
                    ["Red"] = NetworkSection.Groups.ToList(),
                    ["USB y audio"] = PeripheralsSection.Groups.ToList(),
                    ["Sensores"] = SensorsSection.Groups.ToList(),
                },
                Storage = _storageDevices,
                DiskBenchmark = Benchmarks.DiskResult,
                CpuBenchmark = Benchmarks.CpuResult,
                RamBenchmark = Benchmarks.RamResult,
                Score = new SystemScore
                {
                    Overall = Score.Overall,
                    Entries = Score.Entries.ToList(),
                    Recommendations = Score.Recommendations.ToList(),
                },
            };
            if (known is null) ReportService.Export(data, dlg.FileName);
            else if (ReportService.ExportPrivate(data, dlg.FileName, known) is { Count: > 0 } leaks)
            {
                Log.Warn($"Report not saved, personal data left: {string.Join(", ", leaks)}");
                Status = L.T("El informe no se guardó.");
                Msg.Show(L.F("No se guardó el informe: todavía quedaban datos personales ({0}).", string.Join(", ", leaks.Select(L.T))),
                    "SPECS OPTIMUS", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            Status = L.F("Informe exportado: {0}", dlg.FileName);
            Links.Open(dlg.FileName);
            ShowToast(L.F("Informe exportado: {0}", System.IO.Path.GetFileName(dlg.FileName)));
        }
        catch (Exception ex)
        {
            Log.Error("Export failed", ex);
            Status = L.F("Falló la exportación: {0}", ex.Message);
        }
    }
}
