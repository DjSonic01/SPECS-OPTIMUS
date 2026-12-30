using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;
using System.Windows.Data;
using Specs.Core;
using Specs.Models;
using Specs.Services;

namespace Specs.ViewModels;

/// <summary>Sección Windows: información del sistema, inicio automático, desinstalador y problemas.</summary>
public sealed class WindowsHubViewModel : ObservableObject
{
    private string _tab = "Información";
    public WindowsHubViewModel(SectionViewModel section) { Section = section; }

    public SectionViewModel Section { get; }
    public AutorunsViewModel Autoruns { get; } = new();
    public UninstallerViewModel Uninstaller { get; } = new();
    public ProblemsViewModel Problems { get; } = new();
    public string[] Tabs { get; } = { "Información", "Inicio automático", "Desinstalar programas", "Problemas" };
    public string Tab
    {
        get => _tab;
        set
        {
            if (value is null || !Set(ref _tab, value)) return;
            if (value == "Inicio automático") Autoruns.EnsureLoaded();
            if (value == "Desinstalar programas") Uninstaller.EnsureLoaded();
            if (value == "Problemas") Problems.EnsureLoaded();
        }
    }
}

// =====================================================================
// Inicio automático (estilo Autoruns)
// =====================================================================
public sealed class AutorunsViewModel : ObservableObject
{
    private bool _loaded, _busy, _hideMicrosoft = true;
    private string _message = "", _filter = "", _sort = "Programa";
    private bool _sortDesc;

    public ObservableCollection<AutorunEntry> Entries { get; } = new();
    public ICollectionView View { get; }
    public bool IsBusy { get => _busy; set => Set(ref _busy, value); }
    public string Message { get => _message; set => Set(ref _message, value); }
    public string Summary => Entries.Count == 0 ? "" : L.F("{0} de {1} programas arrancan con Windows.", Entries.Count(e => e.Enabled), Entries.Count);
    public bool IsNotAdmin => !CleanupService.IsAdmin();
    public string Filter { get => _filter; set { if (Set(ref _filter, value)) View.Refresh(); } }
    public bool HideMicrosoft { get => _hideMicrosoft; set { if (Set(ref _hideMicrosoft, value)) View.Refresh(); } }

    public RelayCommand RefreshCommand { get; }
    public RelayCommand<AutorunEntry> ToggleCommand { get; }
    public RelayCommand<AutorunEntry> OpenCommand { get; }
    public RelayCommand<string> SortCommand { get; }
    public RelayCommand<AutorunEntry> DeleteCommand { get; }
    public RelayCommand DeleteMissingCommand { get; }
    public RelayCommand OpenBackupsCommand { get; } = new(() =>
    {
        System.IO.Directory.CreateDirectory(UninstallService.BackupDir);
        AutorunsService.OpenFolder(UninstallService.BackupDir);
    });

    /// <summary>Entradas cuyo archivo ya no existe (se pueden eliminar).</summary>
    public int MissingCount => Entries.Count(e => e.Missing);
    public bool HasMissing => MissingCount > 0;
    public string DeleteMissingText => L.F("Eliminar entradas rotas ({0})", MissingCount);

    public AutorunsViewModel()
    {
        View = CollectionViewSource.GetDefaultView(Entries);
        View.Filter = o => o is AutorunEntry e && (!HideMicrosoft || !e.IsMicrosoft) &&
            (Filter.Length == 0 || $"{e.Name} {e.Description} {e.Publisher} {e.ExePath}".Contains(Filter, StringComparison.OrdinalIgnoreCase));
        RefreshCommand = new RelayCommand(async () => await LoadAsync());
        ToggleCommand = new RelayCommand<AutorunEntry>(e =>
        {
            if (e is null) return;
            var err = AutorunsService.SetEnabled(e, !e.Enabled);
            if (err is not null) e.Notify();
            Message = err ?? L.F("«{0}» {1} con Windows. Se aplica en el próximo inicio de sesión.", e.Name, (e.Enabled ? L.T("vuelve a arrancar") : L.T("ya no arranca")));
            OnPropertyChanged(nameof(Summary));
        });
        OpenCommand = new RelayCommand<AutorunEntry>(e => { if (e is not null) AutorunsService.OpenFolder(e.ExePath); });
        DeleteCommand = new RelayCommand<AutorunEntry>(e =>
        {
            if (e is null || IsBusy) return;
            if (Msg.Show(L.F("¿Eliminar «{0}» del inicio automático?\n\nEl archivo al que apunta ya no existe:\n{1}\n\nSe guarda un respaldo antes de borrar la entrada.", e.Name, e.ExePath),
                    "SPECS OPTIMUS", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
            var err = AutorunsService.Delete(e);
            if (err is null) { Entries.Remove(e); Message = L.F("Se eliminó «{0}» del inicio automático (con respaldo en la carpeta de respaldos).", e.Name); }
            else Message = L.T(err);
            RaiseCounts();
        });
        DeleteMissingCommand = new RelayCommand(() =>
        {
            var broken = Entries.Where(x => x.Missing).ToList();
            if (broken.Count == 0 || IsBusy) return;
            if (Msg.Show(L.F("¿Eliminar {0} entradas de inicio automático cuyo archivo ya no existe?\n\n{1}\n\nSe guarda un respaldo antes de borrarlas.", broken.Count,
                        string.Join("\n", broken.Take(15).Select(x => "• " + x.Name)) + (broken.Count > 15 ? "\n…" : "")),
                    "SPECS OPTIMUS", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
            int ok = 0, failed = 0; string? lastErr = null;
            foreach (var x in broken)
            {
                var err = AutorunsService.Delete(x);
                if (err is null) { Entries.Remove(x); ok++; } else { failed++; lastErr = err; }
            }
            Message = L.F("Se eliminaron {0} entradas rotas.", ok) + (failed > 0 ? " " + L.F("No se pudieron eliminar {0}: {1}", failed, L.T(lastErr)) : "");
            RaiseCounts();
        });
        SortCommand = new RelayCommand<string>(col =>
        {
            if (col is null) return;
            _sortDesc = col == _sort && !_sortDesc;
            _sort = col;
            ApplySort();
        });
    }

    private void ApplySort()
    {
        View.SortDescriptions.Clear();
        string prop = _sort switch { "Descripción" => nameof(AutorunEntry.Description), "Publisher" => nameof(AutorunEntry.Publisher),
                                     "Ruta" => nameof(AutorunEntry.InstallFolder), "Última vez" => nameof(AutorunEntry.LastRun), _ => nameof(AutorunEntry.Name) };
        View.SortDescriptions.Add(new SortDescription(prop, _sortDesc ? ListSortDirection.Descending : ListSortDirection.Ascending));
    }

    public void EnsureLoaded() { if (!_loaded) _ = LoadAsync(); }

    private void RaiseCounts()
    {
        OnPropertyChanged(nameof(Summary)); OnPropertyChanged(nameof(MissingCount));
        OnPropertyChanged(nameof(HasMissing)); OnPropertyChanged(nameof(DeleteMissingText));
    }

    private async Task LoadAsync()
    {
        if (IsBusy) return;
        _loaded = true; IsBusy = true; Message = "";
        try
        {
            var list = await Task.Run(() => AutorunsService.Collect(ExecHistory.Load()));
            Entries.Clear();
            foreach (var e in list) Entries.Add(e);
            ApplySort();
            RaiseCounts();
            if (list.All(e => e.LastRun is null) && IsNotAdmin)
                Message = "Para ver «Última vez abierto» de la mayoría de los programas, abrí SPECS OPTIMUS como administrador.";
        }
        catch (Exception ex) { Message = L.F("No se pudo leer la lista: {0}", ex.Message); }
        finally { IsBusy = false; OnPropertyChanged(nameof(Summary)); }
    }
}

// =====================================================================
// Desinstalador con búsqueda de restos
// =====================================================================
public sealed class UninstallerViewModel : ObservableObject
{
    private bool _loaded, _busy;
    private string _filter = "", _status = "", _warning = "";
    private InstalledProgram? _selected;
    private CancellationTokenSource? _cts;

    public ObservableCollection<InstalledProgram> Programs { get; } = new();
    public ICollectionView View { get; }
    public ObservableCollection<Leftover> Leftovers { get; } = new();
    public bool HasLeftovers => Leftovers.Count > 0;
    public string Filter { get => _filter; set { if (Set(ref _filter, value)) View.Refresh(); } }
    public string Status { get => _status; set => Set(ref _status, value); }
    public string Warning { get => _warning; set => Set(ref _warning, value); }
    public bool IsBusy { get => _busy; set { Set(ref _busy, value); OnPropertyChanged(nameof(IsIdle)); } }
    public bool IsIdle => !IsBusy;
    public string Count => L.F("{0} programas instalados", Programs.Count);
    public bool IsNotAdmin => !CleanupService.IsAdmin();

    public InstalledProgram? Selected
    {
        get => _selected;
        set
        {
            if (!Set(ref _selected, value)) return;
            Leftovers.Clear(); Status = ""; Warning = "";
            OnPropertyChanged(nameof(HasSelection)); OnPropertyChanged(nameof(HasLeftovers));
        }
    }
    public bool HasSelection => Selected is not null;

    public RelayCommand RefreshCommand { get; }
    public RelayCommand UninstallCommand { get; }
    public RelayCommand ScanCommand { get; }
    public RelayCommand RemoveCommand { get; }
    public RelayCommand CancelCommand { get; }
    public RelayCommand OpenBackupsCommand { get; }
    public RelayCommand<Leftover> OpenLeftoverCommand { get; }

    public UninstallerViewModel()
    {
        View = CollectionViewSource.GetDefaultView(Programs);
        View.Filter = o => o is InstalledProgram p && (Filter.Length == 0 || $"{p.Name} {p.Publisher}".Contains(Filter, StringComparison.OrdinalIgnoreCase));
        Leftovers.CollectionChanged += (_, _) => OnPropertyChanged(nameof(HasLeftovers));
        RefreshCommand = new RelayCommand(async () => await LoadAsync());
        UninstallCommand = new RelayCommand(async () => await UninstallAsync());
        ScanCommand = new RelayCommand(async () => await ScanAsync(afterUninstall: false));
        RemoveCommand = new RelayCommand(async () => await RemoveAsync());
        CancelCommand = new RelayCommand(() => _cts?.Cancel());
        OpenBackupsCommand = new RelayCommand(() => { System.IO.Directory.CreateDirectory(UninstallService.BackupDir); AutorunsService.OpenFolder(UninstallService.BackupDir); });
        OpenLeftoverCommand = new RelayCommand<Leftover>(l =>
        {
            if (l is null || l.Kind is "Registro" or "Inicio automático" or "Tarea programada") return;
            AutorunsService.OpenFolder(l.Path);
        });
    }

    public void EnsureLoaded() { if (!_loaded) _ = LoadAsync(); }

    private async Task LoadAsync()
    {
        if (IsBusy) return;
        _loaded = true; IsBusy = true;
        try
        {
            var list = await Task.Run(UninstallService.Collect);
            var keep = Selected?.KeyName;
            Programs.Clear();
            foreach (var p in list) Programs.Add(p);
            Selected = Programs.FirstOrDefault(p => p.KeyName == keep);
        }
        catch (Exception ex) { Status = L.F("No se pudo leer la lista: {0}", ex.Message); }
        finally { IsBusy = false; OnPropertyChanged(nameof(Count)); }
    }

    private async Task UninstallAsync()
    {
        var p = Selected;
        if (p is null || IsBusy) return;
        if (Msg.Show(L.F("¿Desinstalar «{0}»?\n\nSe abre el desinstalador del propio programa. Cuando termine, SPECS OPTIMUS busca los restos y te muestra la lista antes de borrar nada.", p.Name),
                "SPECS OPTIMUS", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        IsBusy = true; Leftovers.Clear(); Warning = "";
        _cts = new CancellationTokenSource();
        try
        {
            Status = await UninstallService.RunUninstallerAsync(p, new Progress<string>(s => Status = s), _cts.Token);
        }
        catch (OperationCanceledException) { Status = "Dejaste de esperar al desinstalador."; }
        catch (Exception ex) { Status = L.F("No se pudo abrir el desinstalador: {0}", ex.Message); IsBusy = false; return; }
        IsBusy = false;
        await ScanAsync(afterUninstall: true);
    }

    private async Task ScanAsync(bool afterUninstall)
    {
        var p = Selected;
        if (p is null || IsBusy) return;
        IsBusy = true; Leftovers.Clear();
        _cts = new CancellationTokenSource();
        string before = afterUninstall ? Status + " " : "";
        Status = before + L.T("Buscando restos…");
        try
        {
            bool installed = UninstallService.StillInstalled(p) && (p.InstallLocation.Length == 0 || System.IO.Directory.Exists(p.InstallLocation));
            Warning = installed ? "El programa todavía figura como instalado: borrar sus restos equivale a eliminarlo a la fuerza. Si podés, desinstalalo primero." : "";
            var list = await Task.Run(() => UninstallService.FindLeftovers(p, _cts.Token));
            if (installed) foreach (var l in list) l.IsChecked = false;   // nada marcado si sigue instalado
            foreach (var l in list) Leftovers.Add(l);
            Status = before + (list.Count == 0 ? L.T("No quedaron restos.") : L.F("Se encontraron {0} restos. Revisá la lista: lo marcado se envía a la Papelera y el registro se respalda antes de borrarlo.", list.Count));
            if (afterUninstall && list.Count == 0 && !UninstallService.StillInstalled(p)) DropProgram(p);
        }
        catch (OperationCanceledException) { Status = before + L.T("Búsqueda cancelada."); }
        catch (Exception ex) { Status = L.F("Error al buscar restos: {0}", ex.Message); }
        finally { IsBusy = false; }
    }

    /// <summary>Saca de la lista un programa que ya no está instalado, sin perder el mensaje de estado.</summary>
    private void DropProgram(InstalledProgram p)
    {
        string status = Status;
        Programs.Remove(p);   // la lista deselecciona el elemento y eso limpia el estado
        Status = status;
        OnPropertyChanged(nameof(Count));
    }

    private async Task RemoveAsync()
    {
        if (IsBusy) return;
        var p = Selected;
        var sel = Leftovers.Where(l => l.IsChecked).ToList();
        if (p is null || sel.Count == 0) { Status = "Marcá primero los restos que querés eliminar."; return; }
        bool needAdmin = sel.Any(l => l.Path.StartsWith("HKEY_LOCAL_MACHINE", StringComparison.OrdinalIgnoreCase) || l.Kind == "Tarea programada");
        if (needAdmin && IsNotAdmin)
        {
            Status = "Algunos restos están en el registro del equipo o son tareas: para borrarlos, abrí SPECS OPTIMUS como administrador (o desmarcalos).";
            return;
        }
        if (Msg.Show(L.F("¿Eliminar {0} restos de «{1}»?\n\n• Carpetas y accesos directos → Papelera de reciclaje\n• Registro y tareas → se guarda un respaldo antes de borrar", sel.Count, p.Name),
                "SPECS OPTIMUS", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
        IsBusy = true; Status = "Eliminando restos…";
        try
        {
            var (removed, failed, backup, noFit) = await Task.Run(() => UninstallService.Remove(p, sel));
            int kept = noFit.Count;
            if (noFit.Count > 0 && PermanentDelete.Confirm(noFit.Select(l => (l.Path, l.SizeBytes)).ToList()))
            {
                var (deleted, notDeleted) = await Task.Run(() => RecycleService.DeletePermanently(noFit.Select(l => l.Path)));
                removed.AddRange(noFit.Where(l => deleted.Contains(l.Path)));
                failed += notDeleted.Count;
                kept = 0;
            }
            foreach (var l in removed) Leftovers.Remove(l);
            Status = L.F("Eliminados: {0}", removed.Count) + (failed > 0 ? L.F(" · no se pudieron eliminar: {0} (pueden estar en uso)", failed) : "") + (kept > 0 ? " · " + L.F("No entran en la Papelera y quedaron donde estaban: {0}.", kept) : "") + (backup.Length > 0 ? L.T(" · respaldo del registro guardado.") : ".");
            if (Leftovers.Count == 0 && !UninstallService.StillInstalled(p)) DropProgram(p);
        }
        catch (Exception ex) { Status = L.F("Error al eliminar: {0}", ex.Message); }
        finally { IsBusy = false; }
    }
}
