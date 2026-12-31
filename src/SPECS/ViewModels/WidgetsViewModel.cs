using System.Collections.ObjectModel;
using System.Windows;
using Specs.Core;

namespace Specs.ViewModels;

/// <summary>Varios widgets de escritorio a la vez: el principal más los adicionales que agregue el usuario.</summary>
public sealed class WidgetsViewModel : ObservableObject
{
    private readonly LiveMonitorViewModel _live;
    private readonly DashboardViewModel _dash;
    private WidgetViewModel _selected;

    public WidgetsViewModel(WidgetViewModel main, LiveMonitorViewModel live, DashboardViewModel dash)
    {
        _live = live; _dash = dash;
        Main = main;
        All.Add(main);
        foreach (var cfg in AppSettings.Current.ExtraWidgets) All.Add(new WidgetViewModel(live, dash, cfg));
        _selected = main;
        AddCommand = new RelayCommand(Add);
        RemoveCommand = new RelayCommand(Remove);
    }

    public WidgetViewModel Main { get; }
    public ObservableCollection<WidgetViewModel> All { get; } = new();

    public WidgetViewModel Selected
    {
        get => _selected;
        set { if (value is null) return; Set(ref _selected, value); OnPropertyChanged(nameof(CanRemove)); }
    }

    public bool CanRemove => Selected.IsExtra;
    public RelayCommand AddCommand { get; }
    public RelayCommand RemoveCommand { get; }

    private void Add()
    {
        int k = All.Count;
        var wa = SystemParameters.WorkArea;
        var cfg = new WidgetConfig
        {
            Name = $"Widget {k + 1}",
            WidgetEnabled = true,
            WidgetItems = new() { "CPU", "RAM", "GPU" },
            WidgetLeft = Math.Max(wa.Left, wa.Right - 310 - 320 * (k % 4)),
            WidgetTop = wa.Top + 40 + 30 * (k / 4),
            WidgetStyle = Main.Cfg.WidgetStyle,
            WidgetOpacity = Main.Cfg.WidgetOpacity,
            WidgetCorner = Main.Cfg.WidgetCorner,
            WidgetMode = Main.Cfg.WidgetMode,
        };
        AppSettings.Current.ExtraWidgets.Add(cfg);
        AppSettings.Current.Save();
        var vm = new WidgetViewModel(_live, _dash, cfg);
        All.Add(vm);
        vm.Sync();
        Selected = vm;
    }

    /// <summary>Se quitó el widget de esa posición.</summary>
    public event Action<int>? Removed;

    private void Remove()
    {
        var vm = Selected;
        if (!vm.IsExtra || vm.Cfg is not WidgetConfig cfg) return;
        if (Msg.Show(L.F("¿Quitar «{0}»?", vm.Title), "SPECS OPTIMUS", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        vm.IsEnabled = false;
        vm.Detach();
        AppSettings.Current.ExtraWidgets.Remove(cfg);
        AppSettings.Current.Save();
        Selected = Main;
        int index = All.IndexOf(vm);
        All.Remove(vm);
        Removed?.Invoke(index);
    }

    public void SyncAll()
    {
        foreach (var w in All)
            try { w.Sync(); } catch (Exception ex) { Log.Error($"Widget sync ({w.Title})", ex); }
    }

    /// <summary>Muestra u oculta todos los widgets (atajo de teclado).</summary>
    public void ToggleAll()
    {
        bool target = !All.Any(w => w.IsEnabled);
        foreach (var w in All) w.IsEnabled = target;
    }
}
