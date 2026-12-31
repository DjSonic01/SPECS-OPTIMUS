using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Threading;
using Specs.Core;
using Specs.Models;
using Specs.Services;

namespace Specs.ViewModels;

public sealed class ProcessRow
{
    public string Name { get; init; } = "";
    public string Memory { get; init; } = "";
    public double Percent { get; init; }
}

/// <summary>Sección «Optimización del sistema»: limpieza de archivos, navegadores, espacio en disco y RAM.</summary>
public sealed class OptimizationViewModel : ObservableObject
{
    private readonly DashboardViewModel _dash;
    private string _tab = "Limpieza";
    private bool _busy;
    private string _summary = "Hacé clic en «Analizar» para ver cuánto espacio se puede liberar.";
    private string _ramResult = "";
    private MemorySnapshot? _mem;
    private readonly DispatcherTimer _memTimer = new() { Interval = TimeSpan.FromSeconds(2) };
    private readonly DispatcherTimer _autoTimer = new() { Interval = TimeSpan.FromSeconds(15) };
    private DateTime _lastAuto = DateTime.MinValue;

    public OptimizationViewModel(DashboardViewModel dash, GameModeService gameMode)
    {
        _dash = dash;
        GameMode = new GameModeViewModel(gameMode);
        UseSelectionCommand = new RelayCommand(() =>
        {
            AppSettings.Current.CleanScheduleTargets = Targets.Where(t => t.IsChecked).Select(t => t.Name).ToList();
            AppSettings.Current.Save(); RaiseSchedule();
        });
        RunScheduleNowCommand = new RelayCommand(async () =>
        {
            if (ScheduledCleanupService.Instance is { } svc) ScheduleStatusExtra = await svc.RunAsync(scheduled: false);
            RaiseSchedule();
        });
        if (ScheduledCleanupService.Instance is { } sc) sc.Finished += () => System.Windows.Application.Current?.Dispatcher.BeginInvoke(RaiseSchedule);
        try { foreach (var t in CleanupService.BuildTargets()) Targets.Add(t); }
        catch (Exception ex) { Log.Error("Cleanup targets failed", ex); }
        AnalyzeCommand = new RelayCommand(async () => await AnalyzeAsync());
        CleanCommand = new RelayCommand(async () => await CleanAsync());
        SelectAllCommand = new RelayCommand(() => { foreach (var t in Targets) if (!t.HasWarning) t.IsChecked = true; });
        SelectNoneCommand = new RelayCommand(() => { foreach (var t in Targets) t.IsChecked = false; });
        FreeRamCommand = new RelayCommand(async () => await FreeRamAsync(manual: true));
        RefreshProcessesCommand = new RelayCommand(RefreshProcesses);
        KillCommand = new RelayCommand<ProcessRow>(Kill);
        DiskCleanupCommand = new RelayCommand(CleanupService.OpenDiskCleanup);
        StorageSenseCommand = new RelayCommand(CleanupService.OpenStorageSense);
        AppsCommand = new RelayCommand(CleanupService.OpenAppsSettings);
        EmptyBinCommand = new RelayCommand(async () => await EmptyBinAsync());
        ComponentCleanupCommand = new RelayCommand(async () => await ComponentCleanupAsync());
        TabCommand = new RelayCommand<string>(t => { if (t is not null) Tab = t; });

        _memTimer.Tick += (_, _) => RefreshMemory();
        _autoTimer.Tick += async (_, _) => await AutoCheckAsync();
        _autoTimer.Start();
    }

    public string Tab
    {
        get => _tab;
        set
        {
            if (!Set(ref _tab, value)) return;
            if (value == "Memoria RAM") { RefreshMemory(); RefreshProcesses(); _memTimer.Start(); }
            else _memTimer.Stop();
            if (value == "Modo juego") GameMode.RefreshRunning();
        }
    }

    public RelayCommand<string> TabCommand { get; }
    public string[] Tabs { get; } = { "Limpieza", "Espacio en disco", "Memoria RAM", "Archivos grandes", "Modo juego" };
    public FileFinderViewModel Finder { get; } = new();
    public GameModeViewModel GameMode { get; }

    // ================= Limpieza programada =================
    public bool ScheduleEnabled
    {
        get => AppSettings.Current.CleanScheduleEnabled;
        set
        {
            AppSettings.Current.CleanScheduleEnabled = value;
            if (value && AppSettings.Current.CleanScheduleTargets.Count == 0)
                AppSettings.Current.CleanScheduleTargets = Targets.Where(t => t.IsChecked && !t.HasWarning).Select(t => t.Name).ToList();
            if (value && AppSettings.Current.CleanScheduleLast == default) AppSettings.Current.CleanScheduleLast = DateTime.Now;
            AppSettings.Current.Save(); RaiseSchedule();
        }
    }
    public string[] ScheduleFrequencies => ScheduledCleanupService.Frequencies;
    public string ScheduleFreq
    {
        get => ScheduledCleanupService.Frequencies.Contains(AppSettings.Current.CleanScheduleFreq) ? AppSettings.Current.CleanScheduleFreq : "Semanal";
        set { AppSettings.Current.CleanScheduleFreq = value; AppSettings.Current.Save(); RaiseSchedule(); }
    }
    public string ScheduleTargetsText
    {
        get
        {
            var t = AppSettings.Current.CleanScheduleTargets;
            return t.Count == 0 ? "Categorías: las seguras (sin advertencias). Marcá otras arriba y tocá «Usar la selección actual»."
                                : L.F("Categorías ({0}): {1}.", t.Count, string.Join(", ", t.Select(L.T)));
        }
    }
    private string _scheduleExtra = "";
    public string ScheduleStatusExtra { get => _scheduleExtra; set => Set(ref _scheduleExtra, value); }
    public string ScheduleStatus
    {
        get
        {
            var s = AppSettings.Current;
            string last = string.IsNullOrEmpty(s.CleanScheduleSummary) ? "Todavía no se ejecutó." : L.F("Última: {0}", s.CleanScheduleSummary);
            return ScheduledCleanupService.NextRun is { } n ? L.F("{0} Próxima: {1:dd/MM/yyyy}.", last, n) : last;
        }
    }
    public RelayCommand UseSelectionCommand { get; }
    public RelayCommand RunScheduleNowCommand { get; }
    private void RaiseSchedule()
    {
        foreach (var n in new[] { nameof(ScheduleEnabled), nameof(ScheduleFreq), nameof(ScheduleTargetsText), nameof(ScheduleStatus) }) OnPropertyChanged(n);
    }
    public bool IsAdmin => CleanupService.IsAdmin();
    public bool IsNotAdmin => !IsAdmin;
    public bool IsBusy { get => _busy; set => Set(ref _busy, value); }

    // ================= Limpieza =================
    public ObservableCollection<CleanTarget> Targets { get; } = new();
    public string Summary { get => _summary; set => Set(ref _summary, value); }
    public RelayCommand AnalyzeCommand { get; }
    public RelayCommand CleanCommand { get; }
    public RelayCommand SelectAllCommand { get; }
    public RelayCommand SelectNoneCommand { get; }
    public string BrowsersFound
    {
        get
        {
            var b = Targets.Where(t => t.Category.StartsWith("Navegador")).Select(t => t.Category.Replace("Navegador · ", "")).Distinct().ToList();
            return b.Count == 0 ? "No se detectaron navegadores compatibles." : L.F("Navegadores detectados: {0}", string.Join(", ", b));
        }
    }

    private async Task AnalyzeAsync()
    {
        if (IsBusy) return;
        IsBusy = true;
        try
        {
            Summary = "Analizando…";
            foreach (var t in Targets) t.Status = "";
            await Task.Run(() =>
            {
                Parallel.ForEach(Targets, new ParallelOptions { MaxDegreeOfParallelism = 3 }, t =>
                {
                    try { CleanupService.Measure(t); } catch (Exception ex) { Log.Once("Cleanup measure", ex); t.Bytes = 0; }
                });
            });
            long total = Targets.Where(t => t.IsChecked && t.Bytes > 0).Sum(t => t.Bytes);
            long all = Targets.Where(t => t.Bytes > 0).Sum(t => t.Bytes);
            Summary = L.F("Se pueden liberar {0} con lo seleccionado ({1} en total).", Format.Bytes((ulong)total), Format.Bytes((ulong)all));
        }
        catch (Exception ex) { Log.Error("Cleanup analyze failed", ex); Summary = $"El análisis falló: {ex.Message}"; }
        finally { IsBusy = false; }
    }

    private async Task CleanAsync()
    {
        if (IsBusy) return;
        var selected = Targets.Where(t => t.IsChecked).ToList();
        if (selected.Count == 0) { Summary = "No hay nada tildado."; return; }

        var blocked = selected.Select(t => (t, p: CleanupService.RunningBlocker(t))).Where(x => x.p is not null).ToList();
        string warn = string.Join("\n", selected.Where(t => t.HasWarning).Select(t => $"• {L.T(t.Name)}: {L.T(t.Warning)}"));
        string msg = L.F("Se van a borrar {0} elementos:\n\n", selected.Count) + string.Join("\n", selected.Select(t => $"• {L.T(t.Name)}  ({t.SizeText})")) +
                     (warn.Length > 0 ? L.F("\n\nAtención:\n{0}", warn) : "") +
                     (blocked.Count > 0 ? L.F("\n\nNavegadores abiertos (se saltean; cerralos y volvé a limpiar):\n{0}", string.Join("\n", blocked.Select(b => $"• {L.T(b.t.Name)}"))) : "") +
                     "\n\nLos archivos en uso se saltean. ¿Continuar?";
        if (Msg.Show(msg, "SPECS OPTIMUS — Confirmar limpieza", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;

        IsBusy = true;
        Summary = "Limpiando…";
        long freed = 0;
        try
        {
        await Task.Run(() =>
        {
            foreach (var t in selected)
            {
                if (blocked.Any(b => b.t == t)) { t.Status = "Saltado: el navegador está abierto"; continue; }
                if (t.RequiresAdmin && !CleanupService.IsAdmin()) { t.Status = "Saltado: requiere administrador"; continue; }
                try { freed += CleanupService.Clean(t).freed; CleanupService.Measure(t); }
                catch (Exception ex) { t.Status = L.F("Error: {0}", ex.Message); }
            }
        });
        Summary = L.F("Listo: se liberaron {0}.", Format.Bytes((ulong)freed));
        Log.Info($"Cleanup freed {freed} bytes");
        }
        catch (Exception ex) { Log.Error("Cleanup failed", ex); Summary = $"La limpieza se interrumpió: {ex.Message}"; }
        finally { IsBusy = false; }
    }

    // ================= Espacio en disco =================
    public ObservableCollection<VolumeUsage> Volumes => _dash.Volumes;
    public RelayCommand DiskCleanupCommand { get; }
    public RelayCommand StorageSenseCommand { get; }
    public RelayCommand AppsCommand { get; }
    public RelayCommand EmptyBinCommand { get; }
    public RelayCommand ComponentCleanupCommand { get; }
    private string _diskResult = "";
    public string DiskResult { get => _diskResult; set => Set(ref _diskResult, value); }

    private async Task EmptyBinAsync()
    {
        var bin = Targets.FirstOrDefault(t => t.Name == "Papelera de reciclaje");
        if (bin is null) return;
        if (Msg.Show("¿Vaciar la papelera de reciclaje de todas las unidades? No se puede deshacer.", "SPECS OPTIMUS",
                MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
        try
        {
            var (freed, _, _) = await Task.Run(() => CleanupService.Clean(bin));
            DiskResult = L.F("Papelera vaciada: {0} liberados.", Format.Bytes((ulong)freed));
        }
        catch (Exception ex) { Log.Error("Empty bin failed", ex); DiskResult = $"No se pudo vaciar la papelera: {ex.Message}"; }
    }

    private async Task ComponentCleanupAsync()
    {
        if (!IsAdmin) { DiskResult = "La limpieza de componentes de Windows requiere ejecutar SPECS OPTIMUS como administrador."; return; }
        if (Msg.Show("Se va a ejecutar la limpieza de componentes de Windows (DISM /StartComponentCleanup).\n" +
                            "Elimina versiones viejas de componentes que ya fueron reemplazadas por actualizaciones.\n" +
                            "Puede tardar varios minutos y después no se pueden desinstalar esas actualizaciones. ¿Continuar?",
                "SPECS OPTIMUS", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        IsBusy = true;
        try
        {
            DiskResult = "Limpiando componentes de Windows… (puede tardar varios minutos)";
            int code = await CleanupService.RunComponentCleanupAsync();
            DiskResult = code == 0 ? "Limpieza de componentes de Windows terminada." : L.F("DISM terminó con código {0}.", code);
        }
        catch (Exception ex) { Log.Error("DISM failed", ex); DiskResult = $"No se pudo ejecutar DISM: {ex.Message}"; }
        finally { IsBusy = false; }
    }

    // ================= Memoria RAM =================
    public MemorySnapshot? Memory { get => _mem; private set { Set(ref _mem, value); OnPropertyChanged(nameof(MemText)); OnPropertyChanged(nameof(UsedPercent)); } }
    public double UsedPercent => Memory?.UsedPercent ?? 0;
    public string MemText => Memory is null ? "" :
        L.F("En uso {0} de {1}  ·  Disponible {2}\n", Format.Bytes(Memory.UsedBytes), Format.Bytes(Memory.TotalBytes), Format.Bytes(Memory.AvailableBytes)) +
        L.F("Lista en espera (caché) {0}  ·  Modificada {1}  ·  Caché del sistema {2}\n", Format.Bytes(Memory.StandbyBytes), Format.Bytes(Memory.ModifiedBytes), Format.Bytes(Memory.CacheBytes)) +
        L.F("Memoria confirmada {0} de {1}", Format.Bytes(Memory.CommitBytes), Format.Bytes(Memory.CommitLimitBytes));
    public string RamResult { get => _ramResult; set => Set(ref _ramResult, value); }
    public ObservableCollection<ProcessRow> Processes { get; } = new();
    public RelayCommand FreeRamCommand { get; }
    public RelayCommand RefreshProcessesCommand { get; }
    public RelayCommand<ProcessRow> KillCommand { get; }

    private static void SaveSettings() => AppSettings.Current.Save();
    public bool OptWorkingSets { get => AppSettings.Current.RamWorkingSets; set { AppSettings.Current.RamWorkingSets = value; SaveSettings(); OnPropertyChanged(); } }
    public bool OptSystemCache { get => AppSettings.Current.RamSystemCache; set { AppSettings.Current.RamSystemCache = value; SaveSettings(); OnPropertyChanged(); } }
    public bool OptStandbyLow { get => AppSettings.Current.RamStandbyLow; set { AppSettings.Current.RamStandbyLow = value; SaveSettings(); OnPropertyChanged(); } }
    public bool OptStandby { get => AppSettings.Current.RamStandby; set { AppSettings.Current.RamStandby = value; SaveSettings(); OnPropertyChanged(); } }
    public bool OptModified { get => AppSettings.Current.RamModified; set { AppSettings.Current.RamModified = value; SaveSettings(); OnPropertyChanged(); } }
    public bool OptCombine { get => AppSettings.Current.RamCombine; set { AppSettings.Current.RamCombine = value; SaveSettings(); OnPropertyChanged(); } }

    public bool AutoEnabled { get => AppSettings.Current.RamAutoEnabled; set { AppSettings.Current.RamAutoEnabled = value; SaveSettings(); OnPropertyChanged(); } }
    public double AutoThreshold
    {
        get => AppSettings.Current.RamAutoThreshold;
        set { AppSettings.Current.RamAutoThreshold = Math.Round(Math.Clamp(value, 50, 95)); SaveSettings(); OnPropertyChanged(); }
    }
    public int[] IntervalOptions { get; } = { 0, 5, 10, 15, 30, 60 };
    public int AutoInterval { get => AppSettings.Current.RamAutoIntervalMin; set { AppSettings.Current.RamAutoIntervalMin = value; SaveSettings(); OnPropertyChanged(); } }

    private void RefreshMemory()
    {
        try { Memory = MemoryOptimizer.Snapshot(); } catch (Exception ex) { Log.Once("Memory snapshot", ex); }
    }

    private void RefreshProcesses()
    {
        var total = Memory?.TotalBytes ?? 1;
        List<(int Pid, string Name, ulong Bytes)> top;
        try { top = MemoryOptimizer.TopProcesses(12); } catch (Exception ex) { Log.Warn($"Top processes: {ex.Message}"); return; }
        Processes.Clear();
        foreach (var (_, name, bytes) in top)
            Processes.Add(new ProcessRow { Name = name, Memory = Format.Bytes(bytes), Percent = bytes * 100.0 / Math.Max(1, total) });
    }

    private void Kill(ProcessRow? row)
    {
        if (row is null) return;
        if (Msg.Show(L.F("¿Cerrar todos los procesos «{0}»? Se puede perder el trabajo no guardado en ese programa.", row.Name),
                "SPECS OPTIMUS", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
        int n = 0;
        foreach (var p in System.Diagnostics.Process.GetProcessesByName(row.Name))
        {
            try { p.Kill(); n++; } catch (Exception ex) { Log.Once("Close processes", ex); }
            finally { p.Dispose(); }
        }
        RamResult = n > 0 ? L.F("Se cerraron {0} proceso(s) de «{1}».", n, row.Name) : L.F("No se pudo cerrar «{0}» (protegido o requiere administrador).", row.Name);
        RefreshProcesses();
    }

    private async Task FreeRamAsync(bool manual)
    {
        if (IsBusy) return;
        IsBusy = true;
        try
        {
            var before = MemoryOptimizer.Snapshot();
            var opts = new MemoryOptimizer.Options(OptWorkingSets, OptSystemCache, OptStandbyLow, OptStandby, OptModified, OptCombine);
            var log = await Task.Run(() => MemoryOptimizer.Optimize(opts));
            await Task.Delay(600);
            var after = MemoryOptimizer.Snapshot();
            long freed = (long)after.AvailableBytes - (long)before.AvailableBytes;
            string head = freed > 0 ? L.F("Se liberaron {0} de RAM.", Format.Bytes((ulong)freed)) : L.T("La memoria ya estaba optimizada (no hubo cambios significativos).");
            RamResult = (manual ? "" : L.F("[Automático {0:HH:mm}] ", DateTime.Now)) + head + "\n" + string.Join("\n", log.Select(l => "• " + l));
            Memory = after;
            if (manual) RefreshProcesses();
        }
        catch (Exception ex) { Log.Error("RAM optimize failed", ex); RamResult = $"No se pudo liberar la memoria: {ex.Message}"; }
        finally
        {
            _lastAuto = DateTime.Now;
            IsBusy = false;
        }
    }

    /// <summary>Limpieza automática (como «Clean when above» / «Clean every» de Mem Reduct).</summary>
    private async Task AutoCheckAsync()
    {
        if (!AutoEnabled || IsBusy) return;
        MemorySnapshot snap;
        try { snap = MemoryOptimizer.Snapshot(); } catch (Exception ex) { Log.Once("Memory auto clean", ex); return; }
        bool overThreshold = snap.UsedPercent >= AutoThreshold && (DateTime.Now - _lastAuto).TotalMinutes >= 2;
        bool interval = AutoInterval > 0 && (DateTime.Now - _lastAuto).TotalMinutes >= AutoInterval;
        if (overThreshold || interval) await FreeRamAsync(manual: false);
    }
}
