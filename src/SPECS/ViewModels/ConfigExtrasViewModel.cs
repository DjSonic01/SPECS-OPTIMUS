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
    public string Display => string.IsNullOrEmpty(Combo) ? "Sin atajo" : Combo;
    public RelayCommand ClearCommand => new(() => Combo = "");
}

/// <summary>Configuración: alertas, atajos de teclado y actualizaciones.</summary>
public sealed class ConfigExtrasViewModel : ObservableObject
{
    private readonly AlertService _alerts;
    private readonly HotkeyService _hotkeys;
    private string _hotkeyMessage = "", _updateMessage = "", _updateUrl = "";

    public ConfigExtrasViewModel(AlertService alerts, HotkeyService hotkeys)
    {
        _alerts = alerts; _hotkeys = hotkeys;
        foreach (var a in hotkeys.Actions) Hotkeys.Add(new HotkeyItem(a, ApplyHotkeys));
        CheckUpdateCommand = new RelayCommand(async () => await CheckUpdateAsync());
        OpenUpdateCommand = new RelayCommand(() => DriverService.Open(_updateUrl));
        TestAlertCommand = new RelayCommand(() => App.Tray?.Notify("Prueba de alerta", "Así se verán las alertas de SPECS OPTIMUS."));
        if (AppSettings.Current.UpdateLastCheck != default) _updateMessage = L.F("Última comprobación: {0:dd/MM/yyyy HH:mm}.", AppSettings.Current.UpdateLastCheck);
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
    public string UpdateRepo { get => AppSettings.Current.UpdateRepo; set { AppSettings.Current.UpdateRepo = (value ?? "").Trim(); AppSettings.Current.Save(); OnPropertyChanged(); } }
    public bool UpdateAuto { get => AppSettings.Current.UpdateAuto; set { AppSettings.Current.UpdateAuto = value; AppSettings.Current.Save(); OnPropertyChanged(); } }
    public string CurrentVersion => L.F("Versión instalada: {0}.{1}.{2}", UpdateService.Current.Major, UpdateService.Current.Minor, Math.Max(0, UpdateService.Current.Build));
    public string UpdateMessage { get => _updateMessage; set => Set(ref _updateMessage, value); }
    public bool HasUpdate => _updateUrl.Length > 0;
    public RelayCommand CheckUpdateCommand { get; }
    public RelayCommand OpenUpdateCommand { get; }

    private async Task CheckUpdateAsync()
    {
        UpdateMessage = "Buscando…";
        try
        {
            var r = await UpdateService.CheckAsync();
            _updateUrl = r?.Url ?? "";
            UpdateMessage = r is null ? L.F("Tenés la última versión. Comprobado el {0:dd/MM/yyyy HH:mm}.", DateTime.Now) : L.F("Hay una versión nueva: {0} ({1}).", r.Name, r.Tag);
        }
        catch (Exception ex) { _updateUrl = ""; UpdateMessage = L.F("No se pudo comprobar: {0}", ex.Message); }
        OnPropertyChanged(nameof(HasUpdate));
    }
}
