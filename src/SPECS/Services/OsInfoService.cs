using Microsoft.Win32;
using Specs.Models;

namespace Specs.Services;

public static class OsInfoService
{
    public static InfoGroup Collect()
    {
        var g = new InfoGroup("Sistema operativo", "");
        var os = Wmi.First("SELECT * FROM Win32_OperatingSystem");
        if (os is not null)
        {
            g.Add("Edición", Wmi.Str(os, "Caption"));
            g.Add("Versión", Wmi.Str(os, "Version"));
            g.Add("Compilación", GetDisplayBuild());
            g.Add("Arquitectura", Wmi.Str(os, "OSArchitecture"));
            g.Add("Fecha de instalación", Wmi.Date(os, "InstallDate")?.ToString("yyyy-MM-dd"));
            var boot = Wmi.Date(os, "LastBootUpTime");
            if (boot is not null)
            {
                var up = DateTime.Now - boot.Value;
                g.Add("Tiempo encendido", $"{(int)up.TotalDays}d {up.Hours}h {up.Minutes}m");
            }
            g.Add("Nombre del equipo", Wmi.Str(os, "CSName"));
            g.Add("Usuario registrado", Wmi.Str(os, "RegisteredUser"));
        }

        g.Add("Activación", GetActivationStatus());
        g.Add("Plan de energía", GetActivePowerPlan());
        g.Add("BitLocker (C:)", GetBitLocker());
        g.Add("Inicio rápido", GetFastStartup());
        g.Add("Hyper-V presente", Wmi.First("SELECT * FROM Win32_ComputerSystem")
            is { } cs && Wmi.Str(cs, "HypervisorPresent").Equals("True", StringComparison.OrdinalIgnoreCase)
                ? "Sí (hipervisor en ejecución)" : "No / no informado");
        return g;
    }

    private static string GetDisplayBuild()
    {
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion");
            var build = key?.GetValue("CurrentBuildNumber")?.ToString() ?? "";
            var ubr = key?.GetValue("UBR")?.ToString() ?? "";
            var display = key?.GetValue("DisplayVersion")?.ToString() ?? "";
            return $"{build}.{ubr} ({display})";
        }
        catch (Exception ex) { Log.Once("Windows build", ex); return "Desconocido"; }
    }

    private static string GetActivationStatus()
    {
        // LicenseStatus 1 = licensed
        var lic = Wmi.First("SELECT LicenseStatus FROM SoftwareLicensingProduct WHERE PartialProductKey IS NOT NULL AND ApplicationID='55c92734-d682-4d71-983e-d6ec3f16059f'");
        if (lic is null) return "Desconocido";
        return Wmi.I32(lic, "LicenseStatus") switch
        {
            1 => "Activado",
            0 => "Sin licencia",
            2 => "Período de gracia (OOB)",
            3 => "Período de gracia (OOT)",
            5 => "Notificación (no activado)",
            _ => "Desconocido"
        };
    }

    private static string GetActivePowerPlan()
    {
        var plan = Wmi.First("SELECT ElementName FROM Win32_PowerPlan WHERE IsActive = TRUE", @"root\cimv2\power");
        return plan is null ? "Desconocido" : Wmi.Str(plan, "ElementName");
    }

    private static string GetBitLocker()
    {
        // Needs elevation on most systems; degrade gracefully.
        var vol = Wmi.First("SELECT ProtectionStatus FROM Win32_EncryptableVolume WHERE DriveLetter='C:'",
            @"root\cimv2\Security\MicrosoftVolumeEncryption");
        if (vol is null) return "Desconocido (requiere administrador)";
        return Wmi.I32(vol, "ProtectionStatus") switch
        {
            1 => "Activado (protegido)",
            0 => "Desactivado",
            2 => "Estado desconocido",
            _ => "Desconocido"
        };
    }

    private static string GetFastStartup()
    {
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Session Manager\Power");
            return key?.GetValue("HiberbootEnabled") switch
            {
                int i when i == 1 => "Activado",
                int => "Desactivado",
                _ => "Desconocido"
            };
        }
        catch (Exception ex) { Log.Once("Fast startup", ex); return "Desconocido"; }
    }
}
