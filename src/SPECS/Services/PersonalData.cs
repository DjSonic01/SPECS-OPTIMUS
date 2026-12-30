using System.IO;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;
using Specs.Core;

namespace Specs.Services;

/// <summary>Junta los datos personales de este equipo, para ocultarlos de lo que se comparte. Se llama en segundo plano.</summary>
public static class PersonalData
{
    public static List<SensitiveValue> Collect()
    {
        var list = new List<SensitiveValue>();
        void Add(string? value, string kind, bool word = false)
        {
            if (!string.IsNullOrWhiteSpace(value)) list.Add(new SensitiveValue(value.Trim(), kind, word));
        }
        /* nombre completo, y cada parte como palabra suelta */
        void Person(string? name)
        {
            Add(name, "nombre de usuario");
            foreach (var part in (name ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries)) Add(part, "nombre de usuario", word: true);
        }
        static void Try(string what, Action step)
        {
            try { step(); } catch (Exception ex) { Log.Warn($"Personal data ({what}): {ex.Message}"); }
        }

        Try("names", () =>
        {
            Add(Environment.MachineName, "nombre del equipo");
            Person(Environment.UserName);
            Add(Environment.UserDomainName, "dominio");
            Add(Path.GetFileName(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)), "carpeta de usuario");
            var ip = IPGlobalProperties.GetIPGlobalProperties();
            Add(ip.HostName, "nombre del equipo");
            Add(ip.DomainName, "dominio");
        });
        Try("display name", () =>
        {
            var name = new StringBuilder(256);
            int size = name.Capacity;
            if (GetUserNameEx(3 /* NameDisplay */, name, ref size)) Person(name.ToString());
        });
        Try("registry", () =>
        {
            using var v = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion");
            Person(v?.GetValue("RegisteredOwner") as string);
            Add(v?.GetValue("RegisteredOrganization") as string, "organización");
            using var c = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Cryptography");
            Add(c?.GetValue("MachineGuid") as string, "identificador del equipo");
        });
        Try("sid", () =>
        {
            using var id = System.Security.Principal.WindowsIdentity.GetCurrent();
            Add(id.User?.Value, "identificador de usuario");
        });
        Try("network", () =>
        {
            foreach (var g in NetworkService.Collect())
                foreach (var i in g.Items)
                    if (PrivacyRules.Fields.TryGetValue(i.Name, out var f) && f.Harvest)
                        foreach (var v in i.Value.Split(',')) Add(v, f.Kind);
            foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
            {
                var mac = nic.GetPhysicalAddress().ToString();
                if (mac.Length == 12) Add(mac, "dirección MAC");
                foreach (var a in nic.GetIPProperties().UnicastAddresses) Add(a.Address.ToString().Split('%')[0], "dirección IP");
            }
        });

        foreach (var (query, field, kind) in new[]
        {
            ("SELECT UUID FROM Win32_ComputerSystemProduct", "UUID", "identificador del equipo"),
            ("SELECT IdentifyingNumber FROM Win32_ComputerSystemProduct", "IdentifyingNumber", "número de serie"),
            ("SELECT SerialNumber FROM Win32_BaseBoard", "SerialNumber", "número de serie"),
            ("SELECT SerialNumber FROM Win32_BIOS", "SerialNumber", "número de serie"),
            ("SELECT SerialNumber FROM Win32_SystemEnclosure", "SerialNumber", "número de serie"),
            ("SELECT SerialNumber FROM Win32_PhysicalMemory", "SerialNumber", "número de serie"),
            ("SELECT SerialNumber FROM Win32_DiskDrive", "SerialNumber", "número de serie"),
            ("SELECT PartialProductKey FROM SoftwareLicensingProduct WHERE PartialProductKey IS NOT NULL", "PartialProductKey", "clave de producto"),
        })
            Try(field, () => { foreach (var o in Wmi.Query(query)) Add(Wmi.Str(o, field), kind, word: field == "PartialProductKey"); });
        return list;
    }

    [DllImport("secur32.dll", EntryPoint = "GetUserNameExW", CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.U1)]
    private static extern bool GetUserNameEx(int format, StringBuilder name, ref int size);
}
