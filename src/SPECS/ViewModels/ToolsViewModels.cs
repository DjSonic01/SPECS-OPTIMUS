using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using Specs.Core;
using Specs.Models;
using Specs.Services;

namespace Specs.ViewModels;

// =====================================================================
// Archivos grandes y duplicados
// =====================================================================
public sealed class FileFinderViewModel : ObservableObject
{
    private string _mode = "Archivos grandes", _progress = "", _result = "";
    private bool _busy;
    private CancellationTokenSource? _cts;

    public string[] Modes { get; } = { "Archivos grandes", "Duplicados" };
    public string Mode { get => _mode; set { if (Set(ref _mode, value)) { Results.Clear(); Result = ""; OnPropertyChanged(nameof(IsDuplicates)); } } }
    public bool IsDuplicates => Mode == "Duplicados";

    public string Folder
    {
        get => string.IsNullOrEmpty(AppSettings.Current.FinderFolder) ? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) : AppSettings.Current.FinderFolder;
        set { AppSettings.Current.FinderFolder = value; AppSettings.Current.Save(); OnPropertyChanged(); }
    }

    public double MinMb
    {
        get => Math.Clamp(AppSettings.Current.FinderMinMb, 1, 100000);
        set { AppSettings.Current.FinderMinMb = Math.Round(Math.Clamp(value, 1, 100000)); AppSettings.Current.Save(); OnPropertyChanged(); }
    }

    public ObservableCollection<FoundFile> Results { get; } = new();
    public bool HasResults => Results.Count > 0;
    public string Progress { get => _progress; set => Set(ref _progress, value); }
    public string Result { get => _result; set => Set(ref _result, value); }
    public bool IsBusy { get => _busy; set { Set(ref _busy, value); OnPropertyChanged(nameof(IsIdle)); } }
    public bool IsIdle => !IsBusy;

    public RelayCommand BrowseCommand { get; }
    public RelayCommand ScanCommand { get; }
    public RelayCommand CancelCommand { get; }
    public RelayCommand RecycleCommand { get; }
    public RelayCommand<FoundFile> OpenCommand { get; }

    public FileFinderViewModel()
    {
        Results.CollectionChanged += (_, _) => OnPropertyChanged(nameof(HasResults));
        BrowseCommand = new RelayCommand(() =>
        {
            using var d = new System.Windows.Forms.FolderBrowserDialog { SelectedPath = Folder, Description = "Carpeta donde buscar", UseDescriptionForTitle = true };
            if (d.ShowDialog() == System.Windows.Forms.DialogResult.OK) Folder = d.SelectedPath;
        });
        ScanCommand = new RelayCommand(async () => await ScanAsync());
        CancelCommand = new RelayCommand(() => _cts?.Cancel());
        RecycleCommand = new RelayCommand(async () => await RecycleAsync());
        OpenCommand = new RelayCommand<FoundFile>(f =>
        {
            if (f is null) return;
            try { Process.Start(System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"), $"/select,\"{f.Path}\""); } catch (Exception ex) { Log.Warn($"Show in Explorer: {Log.Cause(ex)}"); }
        });
    }

    private async Task ScanAsync()
    {
        if (IsBusy) return;
        if (!Directory.Exists(Folder)) { Result = "La carpeta no existe."; return; }
        IsBusy = true; Results.Clear(); Result = "";
        _cts = new CancellationTokenSource();
        var prog = new Progress<string>(p => Progress = p);
        string folder = Folder; bool dup = IsDuplicates;
        long min = (long)(MinMb * 1024 * 1024);
        try
        {
            var list = await Task.Run(() => dup
                ? FileFinderService.Duplicates(folder, Math.Max(1024 * 1024, min / 100), prog, _cts.Token)
                : FileFinderService.Largest(folder, min, 200, prog, _cts.Token));
            foreach (var f in list) Results.Add(f);
            if (dup)
            {
                long wasted = list.Where(f => !f.IsFirstOfGroup).Sum(f => f.Size);
                Result = list.Count == 0 ? "No se encontraron duplicados." : L.F("{0} grupos de archivos idénticos: {1} ocupados por copias. Quedan marcadas las copias (se conserva un archivo de cada grupo).", list.Max(f => f.Group), Format.Bytes((ulong)wasted));
            }
            else Result = list.Count == 0 ? L.F("No hay archivos de más de {0:0} MB.", MinMb) : L.F("Los {0} archivos más grandes suman {1}.", list.Count, Format.Bytes((ulong)list.Sum(f => f.Size)));
        }
        catch (OperationCanceledException) { Result = "Búsqueda cancelada."; }
        catch (Exception ex) { Result = $"Error: {ex.Message}"; Log.Warn($"Finder: {ex.Message}"); }
        finally { IsBusy = false; Progress = ""; }
    }

    private async Task RecycleAsync()
    {
        if (IsBusy) return;
        var sel = Results.Where(f => f.IsChecked).ToList();
        if (sel.Count == 0) { Result = "Marcá primero los archivos que querés enviar a la papelera."; return; }
        if (IsDuplicates)
        {
            // nunca se borran todas las copias de un grupo
            foreach (var g in Results.Where(f => f.Group > 0).GroupBy(f => f.Group))
            {
                if (g.All(f => f.IsChecked)) { Result = L.F("En el grupo {0} marcaste todas las copias: dejá al menos una sin marcar.", g.Key); return; }
                // ni si la copia que se conservaba ya no está o cambió desde la búsqueda
                if (g.Any(f => f.IsChecked) && !g.Any(f => !f.IsChecked && Unchanged(f)))
                { Result = L.F("La copia que se conservaba del grupo {0} ya no está o cambió: volvé a buscar.", g.Key); return; }
            }
        }
        long size = sel.Sum(f => f.Size);
        string question = L.F("¿Enviar {0} archivo(s) ({1}) a la Papelera de reciclaje?\nSe pueden recuperar desde la Papelera.", sel.Count, Format.Bytes((ulong)size));
        int inPrograms = sel.Count(f => f.Protected);
        if (inPrograms > 0) question += "\n\n" + L.F("Atención: {0} están en carpetas de programas o de Windows y algo puede dejar de funcionar.", inPrograms);
        if (Msg.Show(question, "SPECS OPTIMUS", MessageBoxButton.YesNo, inPrograms > 0 ? MessageBoxImage.Warning : MessageBoxImage.Question,
                inPrograms > 0 ? MessageBoxResult.No : MessageBoxResult.Yes) != MessageBoxResult.Yes) return;
        IsBusy = true;
        try
        {
            var paths = sel.Select(f => f.Path).ToList();
            var r = await Task.Run(() => RecycleService.Recycle(paths));
            int moved = r.Moved.Count, deleted = 0;
            if (!r.Unavailable && r.NoFit.Count > 0 && PermanentDelete.Confirm(r.NoFit))
                deleted = (await Task.Run(() => RecycleService.DeletePermanently(r.NoFit.Select(n => n.Path)))).deleted.Count;
            foreach (var f in sel.Where(f => !File.Exists(f.Path))) Results.Remove(f);
            if (r.Unavailable) Result = "No se pudo usar la Papelera: no se borró nada.";
            else
            {
                string text = L.F("{0} de {1} archivo(s) enviados a la Papelera.", moved, sel.Count);
                if (deleted > 0) text += " " + L.F("Borrados para siempre: {0}.", deleted);
                if (r.NoFit.Count > deleted) text += " " + L.F("No entran en la Papelera y quedaron donde estaban: {0}.", r.NoFit.Count - deleted);
                Result = text;
            }
        }
        catch (Exception ex) { Result = $"Error: {ex.Message}"; Log.Warn($"Finder delete: {ex.Message}"); }
        finally { IsBusy = false; }
    }

    private static bool Unchanged(FoundFile f)
    {
        try { var i = new FileInfo(f.Path); return i.Exists && i.Length == f.Size && i.LastWriteTime == f.Modified; }
        catch { return false; }
    }
}

// =====================================================================
// Modo juego
// =====================================================================
public sealed class GameModeViewModel : ObservableObject
{
    private readonly GameModeService _svc;
    private string _newApp = "";

    public GameModeViewModel(GameModeService svc)
    {
        _svc = svc;
        _svc.StatusChanged += () => OnPropertyChanged(nameof(Status));
        foreach (var a in AppSettings.Current.GameModeApps) Apps.Add(a);
        AddAppCommand = new RelayCommand(AddApp);
        RemoveAppCommand = new RelayCommand<string>(a => { if (a is null) return; Apps.Remove(a); SaveApps(); });
        PickRunningCommand = new RelayCommand<string>(a => { if (!string.IsNullOrEmpty(a)) { NewApp = a; AddApp(); } });
    }

    private static void Save() => AppSettings.Current.Save();
    public bool Enabled { get => AppSettings.Current.GameModeEnabled; set { AppSettings.Current.GameModeEnabled = value; Save(); OnPropertyChanged(); _svc.Sync(); } }
    public bool Power { get => AppSettings.Current.GameModePower; set { AppSettings.Current.GameModePower = value; Save(); OnPropertyChanged(); } }
    public bool Ram { get => AppSettings.Current.GameModeRam; set { AppSettings.Current.GameModeRam = value; Save(); OnPropertyChanged(); } }
    public bool CloseApps { get => AppSettings.Current.GameModeCloseApps; set { AppSettings.Current.GameModeCloseApps = value; Save(); OnPropertyChanged(); } }
    public bool ForceClose { get => AppSettings.Current.GameModeForceClose; set { AppSettings.Current.GameModeForceClose = value; Save(); OnPropertyChanged(); } }
    public bool Notify { get => AppSettings.Current.GameModeNotify; set { AppSettings.Current.GameModeNotify = value; Save(); OnPropertyChanged(); } }
    public string Status => _svc.Status;

    public ObservableCollection<string> Apps { get; } = new();
    public string NewApp { get => _newApp; set => Set(ref _newApp, value); }
    public RelayCommand AddAppCommand { get; }
    public RelayCommand<string> RemoveAppCommand { get; }
    public RelayCommand<string> PickRunningCommand { get; }

    public void RefreshRunning() => OnPropertyChanged(nameof(RunningApps));

    /// <summary>Programas abiertos con ventana (para elegir cuáles cerrar).</summary>
    public string[] RunningApps
    {
        get
        {
            try
            {
                return Process.GetProcesses().Where(p => { try { return p.MainWindowHandle != IntPtr.Zero && p.Id != Environment.ProcessId; } catch { return false; } })
                    .Select(p => p.ProcessName).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(n => n).ToArray();
            }
            catch { return Array.Empty<string>(); }
        }
    }

    private void AddApp()
    {
        var n = Path.GetFileNameWithoutExtension(NewApp.Trim());
        if (n.Length == 0 || Apps.Contains(n, StringComparer.OrdinalIgnoreCase)) return;
        Apps.Add(n); NewApp = ""; SaveApps();
    }

    private void SaveApps() { AppSettings.Current.GameModeApps = Apps.ToList(); Save(); }
}

// =====================================================================
// Controladores
// =====================================================================
public sealed class DriversViewModel : ObservableObject
{
    private bool _busy, _loaded, _wuBusy;
    private string _summary = "";
    private List<DriverUpdate>? _cache;
    private DateTime _cacheTime;
    public ObservableCollection<DriverInfo> Drivers { get; } = new();
    public bool IsBusy { get => _busy; set => Set(ref _busy, value); }
    public string Summary { get => _summary; set => Set(ref _summary, value); }
    /// <summary>Hay una búsqueda o instalación en curso (Windows Update atiende una a la vez).</summary>
    public bool IsWorking { get => _wuBusy; set { if (Set(ref _wuBusy, value)) OnPropertyChanged(nameof(CanUpdate)); } }
    public bool CanUpdate => !IsWorking;
    public RelayCommand RefreshCommand { get; }
    /// <summary>Busca la actualización de ESE controlador en Windows Update y, si hay, la instala.</summary>
    public RelayCommand<DriverInfo> AutoUpdateCommand { get; }
    public RelayCommand<DriverInfo> OpenCommand { get; } = new(d => { if (d is not null) DriverService.Open(d.DownloadUrl); });
    public RelayCommand WindowsUpdateCommand { get; } = new(() => DriverService.Open("ms-settings:windowsupdate-optionalupdates"));
    public RelayCommand DeviceManagerCommand { get; } = new(() => DriverService.Open(System.IO.Path.Combine(Environment.SystemDirectory, "devmgmt.msc")));

    public DriversViewModel()
    {
        RefreshCommand = new RelayCommand(async () => await LoadAsync());
        AutoUpdateCommand = new RelayCommand<DriverInfo>(async d => { if (d is not null) await AutoUpdateAsync(d); });
    }

    public void EnsureLoaded() { if (!_loaded) _ = LoadAsync(); }

    private async Task LoadAsync()
    {
        if (IsBusy) return;
        _loaded = true; IsBusy = true; Summary = "Leyendo los controladores instalados…";
        try
        {
            var list = await Task.Run(DriverService.Collect);
            Drivers.Clear();
            foreach (var d in list) Drivers.Add(d);
            int old = list.Count(d => d.Severity == Models.Severity.Warning), generic = list.Count(d => d.IsGeneric && d.Category is "Video" or "Audio" or "Red");
            Summary = L.F("{0} controladores. ", list.Count) + (old > 0 ? L.F("{0} tienen más de 3 años. ", old) : L.T("Ninguno tiene más de 3 años. "))
                      + (generic > 0 ? L.F("{0} de video, audio o red son genéricos de Windows.", generic) : "");
        }
        catch (Exception ex) { Summary = L.F("No se pudo leer la lista: {0}", ex.Message); }
        finally { IsBusy = false; }
    }

    /// <summary>
    /// Un clic: busca en Windows Update la versión nueva de este controlador (la consulta se guarda 15 minutos,
    /// así los demás botones responden enseguida), y si existe pide confirmación, la descarga y la instala.
    /// </summary>
    private async Task AutoUpdateAsync(DriverInfo d)
    {
        if (IsWorking) return;
        IsWorking = true; d.IsInstalling = true;
        try
        {
            if (_cache is null || (DateTime.Now - _cacheTime).TotalMinutes > 15)
            {
                d.UpdateStatus = L.T("Buscando en Windows Update… (la primera búsqueda puede tardar uno o dos minutos)");
                _cache = await Task.Run(DriverUpdateService.Search);
                _cacheTime = DateTime.Now;
            }
            var u = DriverUpdateService.MatchFor(d, _cache);
            d.Update = u;
            if (u is null)
            {
                d.UpdateStatus = L.T("Windows Update no tiene una versión más nueva para este dispositivo. Si querés buscarla igual, usá «Sitio de descarga».");
                return;
            }
            if (!CleanupService.IsAdmin())
            {
                d.UpdateStatus = L.T("Hay una versión nueva. Para instalarla automáticamente, abrí SPECS OPTIMUS como administrador.");
                return;
            }
            if (Msg.Show(L.F("Hay una versión nueva de «{0}» en Windows Update:\n\n{1}\nFecha: {2}\n\n¿Descargarla e instalarla ahora? Antes se crea un punto de restauración (si la Protección del sistema está activada). Durante la instalación la pantalla o la red pueden cortarse unos segundos, y puede hacer falta reiniciar.", d.Device, u.Title, u.DateText),
                    "SPECS OPTIMUS", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            {
                d.UpdateStatus = L.T("Hay una versión nueva disponible (no se instaló).");
                return;
            }
            var progress = new Progress<string>(m => d.UpdateStatus = m);
            var (installed, failed, reboot, msg) = await Task.Run(() => DriverUpdateService.Install(new[] { u }, progress));
            d.UpdateStatus = msg;
            if (installed > 0)
            {
                d.Update = null;
                _cache?.Remove(u);
                if (reboot) Msg.Show(msg, "SPECS OPTIMUS", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }
        catch (Exception ex) { d.UpdateStatus = L.F("No se pudo consultar Windows Update: {0}", ex.Message); Log.Warn($"Driver auto update: {ex}"); }
        finally { d.IsInstalling = false; IsWorking = false; }
    }
}
