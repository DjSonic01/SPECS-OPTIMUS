using Specs.Models;

namespace Specs.Services;

public static class BoardService
{
    public static InfoGroup Collect()
    {
        var g = new InfoGroup("Placa madre y firmware", "");

        var board = Wmi.First("SELECT * FROM Win32_BaseBoard");
        if (board is not null)
        {
            g.Add("Fabricante", Wmi.Str(board, "Manufacturer"));
            g.Add("Modelo", Wmi.Str(board, "Product"));
            g.Add("Número de serie", Wmi.Str(board, "SerialNumber"));
            g.Add("Versión", Wmi.Str(board, "Version"));
        }

        var bios = Wmi.First("SELECT * FROM Win32_BIOS");
        if (bios is not null)
        {
            g.Add("Fabricante del BIOS", Wmi.Str(bios, "Manufacturer"));
            g.Add("Versión del BIOS", Wmi.Str(bios, "SMBIOSBIOSVersion"));
            var date = Wmi.Date(bios, "ReleaseDate");
            g.Add("Fecha del BIOS", date?.ToString("yyyy-MM-dd"));
        }

        // UEFI vs Legacy: GetFirmwareEnvironmentVariable trick without admin -> check via PEFirmwareType is admin-free through GetFirmwareType
        g.Add("Modo de firmware", GetFirmwareMode());
        g.Add("Secure Boot", GetSecureBoot());
        g.Add("TPM", GetTpm());

        var cs = Wmi.First("SELECT * FROM Win32_ComputerSystem");
        if (cs is not null)
        {
            g.Add("Fabricante del equipo", Wmi.Str(cs, "Manufacturer"));
            g.Add("Modelo del equipo", Wmi.Str(cs, "Model"));
            g.Add("Tipo de sistema", Wmi.Str(cs, "SystemType"));
        }
        return g;
    }

    private static string GetFirmwareMode()
    {
        try
        {
            GetFirmwareType(out var type);
            return type switch { 1 => "BIOS heredado (Legacy)", 2 => "UEFI", _ => "Desconocido" };
        }
        catch (Exception ex) { Log.Once("Firmware mode", ex); return "Desconocido"; }
    }

    [System.Runtime.InteropServices.DllImport("kernel32.dll")]
    private static extern bool GetFirmwareType(out uint firmwareType);

    private static string GetSecureBoot()
    {
        try
        {
            using var key = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(
                @"SYSTEM\CurrentControlSet\Control\SecureBoot\State");
            return key?.GetValue("UEFISecureBootEnabled") switch
            {
                int i when i == 1 => "Activado",
                int => "Desactivado",
                _ => "No compatible / desconocido"
            };
        }
        catch (Exception ex) { Log.Once("Secure Boot", ex); return "Desconocido"; }
    }

    private static string GetTpm()
    {
        var tpm = Wmi.First("SELECT * FROM Win32_Tpm", @"root\cimv2\Security\MicrosoftTpm");
        if (tpm is null) return "No presente / requiere administrador";
        var version = Wmi.Str(tpm, "SpecVersion");
        var enabled = Wmi.Bool(tpm, "IsEnabled_InitialValue");
        return $"v{version.Split(',').FirstOrDefault()} ({L.T(enabled ? "activado" : "desactivado")})";
    }
}
