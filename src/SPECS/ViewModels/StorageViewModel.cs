using System.Collections.ObjectModel;
using Specs.Core;
using Specs.Models;
using Specs.Services;

namespace Specs.ViewModels;

public sealed class StorageDeviceViewModel : ObservableObject
{
    public StorageDeviceViewModel(StorageDevice device)
    {
        Device = device;
        Details = BuildDetails(device);
    }

    public StorageDevice Device { get; }
    public InfoGroup Details { get; }

    public string Header => $"{Device.Model}  ·  {Device.SizeDisplay}  ·  {Device.TypeDisplay}";
    public string HealthDisplay => Device.HealthPercent >= 0 ? $"{Device.HealthPercent:0}%" : "n/d";
    public string HealthLabel => Device.HealthLabel;
    public Severity HealthSeverity => Device.HealthSeverity;
    public double HealthValue => Math.Max(0, Device.HealthPercent);
    public bool HasSmart => Device.SmartAttributes.Count > 0;
    public string Notes => string.Join("  •  ", Device.HealthNotes);
    public ObservableCollection<SmartAttribute> SmartAttributes => Device.SmartAttributes;
    public List<VolumeInfo> Volumes => Device.Volumes;
    public string FirstLetter => Device.Volumes.Select(v => v.DriveLetter).Where(l => !string.IsNullOrEmpty(l)).OrderBy(l => l).FirstOrDefault() ?? "~";

    private static InfoGroup BuildDetails(StorageDevice d)
    {
        var g = new InfoGroup("Detalles");
        g.Add("Fabricante", d.Manufacturer);
        g.Add("Modelo", d.Model);
        g.Add("Firmware", d.Firmware);
        g.Add("Número de serie", d.Serial);
        g.Add("Interfaz", d.Interface);
        g.Add("Letras de unidad", d.DriveLetters);
        g.Add("Capacidad", d.SizeDisplay);
        g.Add("Estilo de partición", d.PartitionStyle);
        g.Add("Tamaño de sector", d.SectorSize > 0 ? $"{d.SectorSize} B" : "—");
        g.Add("Estado SMART", d.SmartStatus,
            d.SmartStatus == "OK" ? Severity.Good :
            (d.SmartStatus.Contains("FAIL", StringComparison.OrdinalIgnoreCase) || d.SmartStatus.Contains("FALLA", StringComparison.OrdinalIgnoreCase)) ? Severity.Critical : Severity.None);
        g.AddIf(d.TemperatureC is not null, "Temperatura", $"{d.TemperatureC:0} °C",
            d.TemperatureC > 60 ? Severity.Warning : Severity.Good);
        g.AddIf(d.PowerOnHours is not null, "Horas de encendido", d.PowerOnHours?.ToString("N0"));
        g.AddIf(d.PowerCycles is not null, "Ciclos de encendido", d.PowerCycles?.ToString("N0"));
        g.AddIf(d.HostReadsTb is not null, "Lecturas totales del host", $"{d.HostReadsTb:0.##} TB");
        g.AddIf(d.HostWrittenTb is not null, "Escrituras totales del host (TBW consumidos)", $"{d.HostWrittenTb:0.##} TB");
        g.AddIf(d.TrimEnabled is not null, "TRIM", d.TrimEnabled == true ? "Activado" : "Desactivado",
            d.TrimEnabled == true ? Severity.Good : Severity.Warning);
        g.AddIf(d.ReallocatedSectors is not null, "Sectores reasignados", d.ReallocatedSectors?.ToString("N0"),
            d.ReallocatedSectors > 0 ? Severity.Warning : Severity.Excellent);
        g.AddIf(d.PendingSectors is not null, "Sectores pendientes", d.PendingSectors?.ToString("N0"),
            d.PendingSectors > 0 ? Severity.Warning : Severity.Excellent);
        g.AddIf(d.UncorrectableErrors is not null, "No corregibles / bloques defectuosos", d.UncorrectableErrors?.ToString("N0"),
            d.UncorrectableErrors > 0 ? Severity.Critical : Severity.Excellent);
        g.AddIf(d.UnsafeShutdowns is not null, "Apagados inseguros", d.UnsafeShutdowns?.ToString("N0"));
        g.AddIf(d.MediaErrors is not null, "Errores de medio", d.MediaErrors?.ToString("N0"),
            d.MediaErrors > 0 ? Severity.Warning : Severity.Excellent);
        g.AddIf(d.AvailableSparePercent is not null, "Reserva disponible", $"{d.AvailableSparePercent:0}%",
            d.AvailableSparePercent < 50 ? Severity.Critical : Severity.Good);
        g.AddIf(d.PercentageUsed is not null, "Desgaste / porcentaje usado", $"{d.PercentageUsed:0}%",
            d.PercentageUsed > 80 ? Severity.Critical : d.PercentageUsed > 50 ? Severity.Warning : Severity.Good);
        g.AddIf(d.WearLevelCount is not null, "Conteo de nivelación de desgaste", d.WearLevelCount?.ToString("N0"));
        g.AddIf(d.RemainingLifePercent >= 0, "Vida restante", $"{d.RemainingLifePercent:0}%");
        g.AddIf(d.IsSsd, "Vida útil estimada", HealthAnalyzer.EstimateLifespan(d));
        g.AddIf(d.PerformancePercent >= 0, "Rendimiento estimado", $"{d.PerformancePercent:0}%");
        foreach (var v in d.Volumes)
            g.Add(L.F("Volumen {0} ({1})", v.DriveLetter, v.FileSystem),
                L.F("{0} usados de {1} ({2:0}%) — {3} libres", Format.Bytes(v.UsedBytes), Format.Bytes(v.TotalBytes), v.UsedPercent, Format.Bytes(v.FreeBytes)),
                v.UsedPercent > 90 ? Severity.Warning : Severity.None);
        return g;
    }
}

public sealed class StorageViewModel : ObservableObject
{
    private bool _isLoading = true;
    private string _accessNote = "";
    private List<StorageDevice> _devices = new();

    public StorageViewModel(LiveMonitorViewModel live) => Live = live;

    /// <summary>Monitor en vivo (para la actividad por unidad).</summary>
    public LiveMonitorViewModel Live { get; }

    public ObservableCollection<StorageDeviceViewModel> Devices { get; } = new();

    public bool IsLoading { get => _isLoading; set => Set(ref _isLoading, value); }
    public string AccessNote { get => _accessNote; set { Set(ref _accessNote, value); OnPropertyChanged(nameof(HasAccessNote)); } }
    public bool HasAccessNote => !string.IsNullOrEmpty(AccessNote);

    public string[] SortOptions => DriveSort.Options;

    public string SortMode
    {
        get => DriveSort.Options.Contains(AppSettings.Current.StorageSort) ? AppSettings.Current.StorageSort : DriveSort.Options[0];
        set
        {
            if (!DriveSort.Options.Contains(value)) return;
            AppSettings.Current.StorageSort = value;
            AppSettings.Current.Save();
            OnPropertyChanged();
            Resort();
        }
    }

    public void SetDevices(List<StorageDevice> devices)
    {
        _devices = devices;
        // Datos de cada letra (tamaño del volumen y salud del disco) para ordenar en todas las vistas.
        Live.DriveInfo.Clear();
        foreach (var d in devices)
            foreach (var v in d.Volumes.Where(v => !string.IsNullOrEmpty(v.DriveLetter)))
                Live.DriveInfo[v.DriveLetter.ToUpperInvariant()] = (v.TotalBytes, d.HealthPercent, v.Label);
        Resort();
        if (devices.All(d => d.SmartAttributes.Count == 0 && d.TemperatureC is null))
            AccessNote = "No se pudieron leer los atributos SMART detallados con los permisos actuales. " +
                         "Ejecutá SPECS OPTIMUS como administrador para ver SMART completo, temperatura y desgaste.";
        IsLoading = false;
    }

    private void Resort()
    {
        Devices.Clear();
        foreach (var d in DriveSort.Apply(_devices.Select(x => new StorageDeviceViewModel(x)), SortMode,
                     x => x.FirstLetter, x => x.Device.SizeBytes, x => x.Device.HealthPercent))
            Devices.Add(d);
        Live.SortDrives(SortMode);
    }
}
