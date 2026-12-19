using System.IO;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using Microsoft.Win32;
using Specs.Core;

namespace Specs.Services;

/// <summary>
/// «Última vez abierto» de un programa, a partir de los rastros que guarda Windows:
/// 1) BAM (registro del sistema; exacto, necesita administrador), 2) Prefetch (necesita administrador)
/// y 3) UserAssist (programas abiertos desde el Explorador; no necesita permisos).
/// </summary>
public sealed class ExecHistory
{
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern uint QueryDosDevice(string device, StringBuilder target, int max);

    private readonly Dictionary<string, DateTime> _byPath = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, DateTime> _byName = new(StringComparer.OrdinalIgnoreCase);
    public bool HasSystemSources { get; private set; }

    public static ExecHistory Load()
    {
        var h = new ExecHistory();
        try { h.LoadBam(); } catch (Exception ex) { Log.Warn($"BAM: {ex.Message}"); }
        try { h.LoadPrefetch(); } catch (Exception ex) { Log.Warn($"Prefetch: {ex.Message}"); }
        try { h.LoadUserAssist(); } catch (Exception ex) { Log.Warn($"UserAssist: {ex.Message}"); }
        return h;
    }

    private void Add(string path, DateTime? when)
    {
        if (when is not { } d || string.IsNullOrWhiteSpace(path)) return;
        if (!_byPath.TryGetValue(path, out var old) || d > old) _byPath[path] = d;
        var name = Path.GetFileName(path);
        if (name.Length > 0 && (!_byName.TryGetValue(name, out var o2) || d > o2)) _byName[name] = d;
    }

    private void LoadBam()
    {
        var sid = WindowsIdentity.GetCurrent().User?.Value;
        if (sid is null) return;
        var drives = new Dictionary<string, string>();
        foreach (var d in DriveInfo.GetDrives())
        {
            var letter = d.Name.TrimEnd('\\');
            var sb = new StringBuilder(260);
            if (QueryDosDevice(letter, sb, sb.Capacity) > 0) drives[letter] = sb.ToString();
        }
        foreach (var key in new[] { $@"SYSTEM\CurrentControlSet\Services\bam\State\UserSettings\{sid}", $@"SYSTEM\CurrentControlSet\Services\bam\UserSettings\{sid}" })
        {
            using var k = Registry.LocalMachine.OpenSubKey(key);   // sólo administradores pueden leerla
            if (k is null) continue;
            HasSystemSources = true;
            foreach (var name in k.GetValueNames())
                if (k.GetValue(name) is byte[] data)
                    Add(ExecHistoryParser.DevicePathToDos(name, drives), ExecHistoryParser.BamTime(data));
        }
    }

    private void LoadPrefetch()
    {
        var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Prefetch");
        if (!Directory.Exists(dir)) return;
        foreach (var f in Directory.EnumerateFiles(dir, "*.pf"))
        {
            var exe = ExecHistoryParser.PrefetchExe(Path.GetFileName(f));
            if (exe is null) continue;
            HasSystemSources = true;
            var t = File.GetLastWriteTime(f);
            if (!_byName.TryGetValue(exe, out var old) || t > old) _byName[exe] = t;
        }
    }

    private void LoadUserAssist()
    {
        using var ua = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\UserAssist");
        if (ua is null) return;
        foreach (var guid in ua.GetSubKeyNames())
        {
            using var count = ua.OpenSubKey(guid + @"\Count");
            if (count is null) continue;
            foreach (var name in count.GetValueNames())
            {
                var decoded = ExecHistoryParser.Rot13(name);
                if (!decoded.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) continue;
                Add(ExecHistoryParser.ResolveUserAssistPath(decoded), ExecHistoryParser.UserAssistTime(count.GetValue(name) as byte[]));
            }
        }
    }

    /// <summary>Última ejecución conocida del ejecutable (por ruta exacta o, si no, por nombre de archivo).</summary>
    public DateTime? LastRun(string exePath)
    {
        if (string.IsNullOrWhiteSpace(exePath)) return null;
        if (_byPath.TryGetValue(exePath, out var d)) return d;
        return _byName.TryGetValue(Path.GetFileName(exePath), out var n) ? n : null;
    }

    public static string Describe(DateTime? d)
    {
        if (d is not { } t) return "—";
        var span = DateTime.Now - t;
        string ago = span.TotalMinutes < 60 ? "hace instantes" : span.TotalHours < 24 ? L.F("hace {0:0} h", span.TotalHours)
                   : span.TotalDays < 60 ? L.F("hace {0:0} días", span.TotalDays) : span.TotalDays < 730 ? L.F("hace {0:0} meses", span.TotalDays / 30) : L.F("hace {0:0} años", span.TotalDays / 365);
        return $"{t:dd/MM/yyyy HH:mm} ({ago})";
    }
}
