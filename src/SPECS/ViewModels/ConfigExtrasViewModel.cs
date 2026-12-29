using System.Collections.ObjectModel;
using System.Windows;
using Specs.Core;
using Specs.Services;

namespace Specs.ViewModels;

/// <summary>Un atajo de teclado editable en Configuración.</summary>
public sealed class HotkeyItem : ObservableObject
{
    private readonly Action _changed;
    public HotkeyItem(HotkeyAction a, Action changed) { Action = a; _changed = changed; }
    public HotkeyAction Action { get; }
    public string Label => Action.Label;
    public string Combo
    {
        get => HotkeyService.Get(Action.Id);
        set { AppSettings.Current.Hotkeys[Action.Id] = value ?? ""; AppSettings.Current.Save(); OnPropertyChanged(); OnPropertyChanged(nameof(Display)); _changed(); }
    }
    public string Display => string.IsNullOrEmpty(Combo) ? L.T("Sin atajo") : Combo;
    public RelayCommand ClearCommand => new(() => Combo = "");
}

/// <summary>Configuración: alertas, atajos de teclado y actualizaciones.</summary>
public sealed class ConfigExtrasViewModel : ObservableObject
{
    private readonly AlertService _alerts;
    private readonly HotkeyService _hotkeys;
    private string _hotkeyMessage = "";

    public ConfigExtrasViewModel(AlertService alerts, HotkeyService hotkeys)
    {
        _alerts = alerts; _hotkeys = hotkeys;
        foreach (var a in hotkeys.Actions) Hotkeys.Add(new HotkeyItem(a, ApplyHotkeys));
        CheckUpdateCommand = new RelayCommand(async () => await Updates.CheckAsync(manual: true));
        UpdateNowCommand = new RelayCommand(async () => await Updates.UpdateNowAsync());
        ShowUpdateCommand = new RelayCommand(Views.UpdateWindow.Open);
        CancelUpdateCommand = new RelayCommand(() => Updates.Cancel());
        TestAlertCommand = new RelayCommand(() => App.Tray?.Notify("Prueba de alerta", "Así se verán las alertas de SPECS OPTIMUS."));
    }

    private void SaveAlerts() { AppSettings.Current.Save(); _alerts.Sync(); }

    // ---------- alertas ----------
    public bool AlertsEnabled { get => AppSettings.Current.AlertsEnabled; set { AppSettings.Current.AlertsEnabled = value; SaveAlerts(); OnPropertyChanged(); } }
    public bool AlertCpu { get => AppSettings.Current.AlertCpuTemp; set { AppSettings.Current.AlertCpuTemp = value; SaveAlerts(); OnPropertyChanged(); } }
    public double AlertCpuLimit { get => AppSettings.Current.AlertCpuTempLimit; set { AppSettings.Current.AlertCpuTempLimit = Math.Round(Math.Clamp(value, 50, 110)); SaveAlerts(); OnPropertyChanged(); } }
    public bool AlertGpu { get => AppSettings.Current.AlertGpuTemp; set { AppSettings.Current.AlertGpuTemp = value; SaveAlerts(); OnPropertyChanged(); } }
    public double AlertGpuLimit { get => AppSettings.Current.AlertGpuTempLimit; set { AppSettings.Current.AlertGpuTempLimit = Math.Round(Math.Clamp(value, 50, 110)); SaveAlerts(); OnPropertyChanged(); } }
    public bool AlertDisk { get => AppSettings.Current.AlertDiskHealth; set { AppSettings.Current.AlertDiskHealth = value; SaveAlerts(); OnPropertyChanged(); } }
    public bool AlertSpace { get => AppSettings.Current.AlertLowSpace; set { AppSettings.Current.AlertLowSpace = value; SaveAlerts(); OnPropertyChanged(); } }
    public double AlertSpacePercent { get => AppSettings.Current.AlertLowSpacePercent; set { AppSettings.Current.AlertLowSpacePercent = Math.Round(Math.Clamp(value, 2, 30)); SaveAlerts(); OnPropertyChanged(); } }
    public RelayCommand TestAlertCommand { get; }

    // ---------- atajos ----------
    public ObservableCollection<HotkeyItem> Hotkeys { get; } = new();
    public string HotkeyMessage { get => _hotkeyMessage; set => Set(ref _hotkeyMessage, value); }

    public void SuspendHotkeys() => _hotkeys.Suspend();

    public void ApplyHotkeys()
    {
        var failed = _hotkeys.Apply();
        HotkeyMessage = failed.Count == 0 ? "" : L.F("Estas combinaciones ya las usa otro programa: {0}. Elegí otras.", string.Join(", ", failed));
        HotkeysChanged?.Invoke();
    }
    public event Action? HotkeysChanged;

    // ---------- actualizaciones ----------
    public UpdateService Updates => UpdateService.Instance;
    /// <summary>En el orden de <see cref="UpdateMode"/>.</summary>
    public string[] UpdateModes { get; } = { L.T("No buscar"), L.T("Solo avisar"), L.T("Descargar y preguntar"), L.T("Actualizar automáticamente") };
    public int UpdateModeIndex { get => (int)Updates.Mode; set { if (value >= 0) Updates.Mode = (UpdateMode)value; } }
    public RelayCommand CheckUpdateCommand { get; }
    public RelayCommand UpdateNowCommand { get; }
    public RelayCommand ShowUpdateCommand { get; }
    public RelayCommand CancelUpdateCommand { get; }
}
