using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Windows;
using Microsoft.Win32;
using Specs.Core;
using Specs.Models;
using Specs.Services;

namespace Specs.ViewModels;

public sealed class NavItem
{
    public string Name { get; init; } = "";
    public string Glyph { get; init; } = "";
    public string Group { get; init; } = "";
    public string Tip { get; init; } = "";
    /// <summary>Ícono vectorial propio (si no hay, se usa el glifo de Segoe).</summary>
    public System.Windows.Media.Geometry? Icon { get; init; }
    public bool HasIcon => Icon is not null;
    public bool HasGlyph => Icon is null;
    public object ViewModel { get; init; } = null!;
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
    public StorageViewModel Storage { get; }
    public BenchmarkViewModel Benchmarks { get; } = new();
    public SectionViewModel SensorsSection { get; } = new("Sensores", "", "Temperaturas, ventiladores, voltajes y consumo");
    public LiveMonitorViewModel LiveMonitor { get; } = new();
    public SectionViewModel NetworkSection { get; } = new("Red", "", "Adaptadores, IP, DNS y Wi-Fi");
    public SectionViewModel PeripheralsSection { get; } = new("USB y audio", "", "Dispositivos USB, audio y batería");
    public ScoreViewModel Score { get; } = new();
    public SettingsViewModel Settings { get; }
    public AboutViewModel About { get; } = new();
    public WidgetViewModel Widget { get; }
    public ConfigViewModel Config { get; }
    public OptimizationViewModel Optimization { get; }
    public FpsViewModel Fps { get; } = new();

    public ObservableCollection<NavItem> NavItems { get; } = new();
    public ObservableCollection<SearchHit> SearchResults { get; } = new();

    public RelayCommand ExportCommand { get; }
    public RelayCommand RefreshCommand { get; }
    public RelayCommand ClearSearchCommand { get; }
    public RelayCommand RunAsAdminCommand { get; }
    public RelayCommand OpenSettingsCommand { get; }
    public RelayCommand<NavItem> NavigateCommand { get; }

    public MainViewModel()
    {
        Dashboard = new DashboardViewModel(LiveMonitor);
        Storage = new StorageViewModel(LiveMonitor);
        Settings = new SettingsViewModel();
        Widget = new WidgetViewModel(LiveMonitor, Dashboard);
        Settings.Widget = Widget;
        Config = new ConfigViewModel(Settings, Widget);
        Optimization = new OptimizationViewModel(Dashboard);

        void Nav(string group, string name, string glyph, object vm, string tip)
            => NavItems.Add(new NavItem { Group = group, Name = name, Glyph = glyph, ViewModel = vm, Tip = tip });

        Nav("GENERAL", "Panel", "", Dashboard, "Resumen visual del equipo y su estado");
        Nav("GENERAL", "Monitor en vivo", "", LiveMonitor, "Gráficos en tiempo real de uso, red y temperaturas");
        Nav("GENERAL", "Contador de FPS", "", Fps, "Contador de cuadros por segundo superpuesto sobre juegos y programas");
        Nav("GENERAL", "Puntaje del sistema", "", Score, "Calificación 0–100 y recomendaciones");
        Nav("HARDWARE", "Procesador", "", CpuSection, CpuSection.Subtitle);
        Nav("HARDWARE", "Placa madre", "", BoardSection, BoardSection.Subtitle);
        Nav("HARDWARE", "Memoria", "", MemorySection, MemorySection.Subtitle);
        Nav("HARDWARE", "Gráficos", "", GpuSection, GpuSection.Subtitle);
        Nav("HARDWARE", "Almacenamiento", "", Storage, "Discos, salud SMART y vida útil");
        Nav("HARDWARE", "Sensores", "", SensorsSection, SensorsSection.Subtitle);
        Nav("SISTEMA", "Windows", "", OsSection, OsSection.Subtitle);
        Nav("SISTEMA", "Red", "", NetworkSection, NetworkSection.Subtitle);
        Nav("SISTEMA", "USB y audio", "", PeripheralsSection, PeripheralsSection.Subtitle);
        NavItems.Add(new NavItem { Group = "HERRAMIENTAS", Name = "Optimización del sistema", ViewModel = Optimization,
            Icon = (System.Windows.Media.Geometry)System.Windows.Application.Current.FindResource("OptimizeIconGeometry"),
            Tip = "Limpiar archivos basura, caché y cookies de navegadores, liberar espacio en disco y memoria RAM" });
        Nav("HERRAMIENTAS", "Pruebas de rendimiento", "", Benchmarks, "Pruebas de disco, CPU y RAM");
        Nav("HERRAMIENTAS", "Apariencia", "", Settings, "Temas, skins, transparencia y widget");
        Nav("HERRAMIENTAS", "Widget", "", Widget, "Contenido, gráficos, fuentes y aspecto del widget de escritorio");
        Nav("HERRAMIENTAS", "Configuración", "", Config, "Inicio con Windows, bandeja del sistema y widget");
        Nav("HERRAMIENTAS", "Acerca de", "", About, "Versión, créditos y licencia");

        _selectedNav = NavItems.FirstOrDefault(n => n.Name == AppSettings.Current.StartPage) ?? NavItems[0];
        _currentViewModel = _selectedNav.ViewModel;
        if (_currentViewModel is DashboardViewModel or LiveMonitorViewModel or StorageViewModel) LiveMonitor.Subscribe(_currentViewModel);

        ExportCommand = new RelayCommand(Export);
        RefreshCommand = new RelayCommand(() => _ = LoadAsync());
        ClearSearchCommand = new RelayCommand(() => SearchText = "");
        RunAsAdminCommand = new RelayCommand(RelaunchAsAdmin);
        OpenSettingsCommand = new RelayCommand(() => SelectedNav = NavItems.First(n => n.ViewModel == Settings));
        NavigateCommand = new RelayCommand<NavItem>(n => { if (n is not null) SelectedNav = n; });
        Settings.PageNames = NavItems.Select(n => n.Name).ToArray();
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
            var old = _selectedNav?.ViewModel;
            if (Set(ref _selectedNav, value) && value is not null)
            {
                SearchText = "";
                if (old is not null) LiveMonitor.Unsubscribe(old);
                CurrentViewModel = value.ViewModel;
                if (value.ViewModel is DashboardViewModel or LiveMonitorViewModel or StorageViewModel) LiveMonitor.Subscribe(value.ViewModel);
                OnPropertyChanged(nameof(CurrentTitle));
                if (value.ViewModel is ScoreViewModel && !Score.IsLoading &&
                    (Benchmarks.CpuResult ?? (object?)Benchmarks.RamResult ?? Benchmarks.DiskResult) is not null)
                    RecomputeScore();
            }
        }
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
        try { await Task.Delay(3500, cts.Token); Toast = ""; } catch (TaskCanceledException) { }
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
    public string Signature => AboutViewModel.SignatureText;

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
            Application.Current.Shutdown();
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
            ShowToast($"No se pudo reiniciar como administrador: {ex.Message}");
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
        NetworkSection.SetGroups(await netTask);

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

        try { BuildDashboard(); }
        catch (Exception ex) { Log.Error("Dashboard build failed", ex); Dashboard.IsLoading = false; }
        Status = $"Listo — análisis completado en {sw.Elapsed.TotalSeconds:0.0} s";
        IsBusy = false;

        var sensorGroups = await Safe(() => SensorService.Instance.CollectAll().ToList(), new List<InfoGroup>(), "sensors");
        bool pawn = SensorService.IsPawnIoInstalled();
        sensorGroups.Insert(0, new InfoGroup("Driver de sensores")
            .Add("PawnIO", pawn ? "Instalado" : "No instalado — sin él no se leen temperatura de CPU, ventiladores ni voltajes",
                 pawn ? Severity.Good : Severity.Warning)
            .AddIf(!pawn, "Cómo instalarlo", "Descargalo del sitio oficial (pawnio.eu) desde Acerca de → «Descargar driver PawnIO». Es un driver firmado que reemplaza a WinRing0, el que Windows Defender bloquea.")
            .Add("Origen de la temperatura de CPU", SensorService.Instance.CpuTempSource)
            .Add("Permisos", IsAdministrator ? "Administrador" : "Usuario estándar — usá «Ejecutar como administrador» para todos los sensores",
                 IsAdministrator ? Severity.Good : Severity.None));
        SensorsSection.SetGroups(sensorGroups);

        var score = await Safe(() => ScoreService.Compute(_storageDevices, null, null, null), null, "score");
        if (score is not null)
        {
            Score.SetScore(score);
            Dashboard.SetScore(score.Overall);
        }
    }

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
            new() { Title = "Equipo", Value = Environment.MachineName, Sub = $"Usuario: {Environment.UserName}", Glyph = "", Target = NavItems.First(n => n.ViewModel == OsSection) },
            new() { Title = "Windows", Value = Get(os, "Edición").Replace("Microsoft ", ""), Sub = $"Compilación {Get(os, "Compilación")}", Glyph = "", Target = NavItems.First(n => n.ViewModel == OsSection) },
            new() { Title = "Procesador", Value = Get(CpuSection, "Modelo"), Sub = Get(CpuSection, "Núcleos / Hilos"), Glyph = "", Target = NavItems.First(n => n.ViewModel == CpuSection) },
            new() { Title = "Gráficos", Value = gpuGroup?.Items.FirstOrDefault(i => i.Name == "Modelo")?.Value ?? "—", Sub = $"Controlador {gpuGroup?.Items.FirstOrDefault(i => i.Name == "Versión del controlador")?.Value ?? "—"}", Glyph = "", Target = NavItems.First(n => n.ViewModel == GpuSection) },
            new() { Title = "Memoria", Value = Get(MemorySection, "RAM instalada"), Sub = $"En uso: {Get(MemorySection, "Uso actual")}", Glyph = "", Target = NavItems.First(n => n.ViewModel == MemorySection) },
            new() { Title = "Placa madre", Value = $"{Get(BoardSection, "Fabricante")} {Get(BoardSection, "Modelo")}", Sub = $"BIOS {Get(BoardSection, "Versión del BIOS")}", Glyph = "", Target = NavItems.First(n => n.ViewModel == BoardSection) },
            new() { Title = "Almacenamiento", Value = $"{_storageDevices.Count} unidad(es), {Format.Bytes(_storageDevices.Aggregate(0UL, (a, d) => a + d.SizeBytes))}", Sub = string.Join(" · ", _storageDevices.Take(3).Select(d => d.TypeDisplay)), Glyph = "", Target = NavItems.First(n => n.ViewModel == Storage) },
            new() { Title = "Encendido hace", Value = Get(os, "Tiempo encendido"), Sub = $"Instalado el {Get(os, "Fecha de instalación")}", Glyph = "", Target = NavItems.First(n => n.ViewModel == OsSection) },
        };

        double worstHealth = _storageDevices.Where(d => d.HealthPercent >= 0).Select(d => d.HealthPercent).DefaultIfEmpty(-1).Min();
        var healthSev = worstHealth < 0 ? Severity.None :
            worstHealth >= 90 ? Severity.Excellent : worstHealth >= 70 ? Severity.Good :
            worstHealth >= 40 ? Severity.Warning : Severity.Critical;

        SensorService.Instance.Update();
        float? cpuTemp = SensorService.Instance.CpuTemperature();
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
            < 12 => $"Buen día, {Environment.UserName}",
            < 20 => $"Buenas tardes, {Environment.UserName}",
            _ => $"Buenas noches, {Environment.UserName}",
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

    private void Export()
    {
        var dlg = new SaveFileDialog
        {
            Title = "Exportar informe de SPECS",
            FileName = $"SPECS-{Environment.MachineName}-{DateTime.Now:yyyyMMdd-HHmm}",
            Filter = "Informe HTML (*.html)|*.html|Informe PDF (*.pdf)|*.pdf|JSON (*.json)|*.json|Texto (*.txt)|*.txt|CSV (*.csv)|*.csv"
        };
        if (dlg.ShowDialog() != true) return;

        try
        {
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
            ReportService.Export(data, dlg.FileName);
            Status = $"Informe exportado: {dlg.FileName}";
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(dlg.FileName) { UseShellExecute = true });
            ShowToast($"Informe exportado: {System.IO.Path.GetFileName(dlg.FileName)}");
        }
        catch (Exception ex)
        {
            Log.Error("Export failed", ex);
            Status = $"Falló la exportación: {ex.Message}";
        }
    }
}
