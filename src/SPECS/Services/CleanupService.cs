using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using Specs.Core;
using Specs.Models;

namespace Specs.Services;

/// <summary>
/// Un elemento a limpiar (al estilo de los "cleaners" de BleachBit): un conjunto de carpetas/archivos
/// con su descripción, si necesita administrador y si conviene que venga tildado.
/// </summary>
public sealed class CleanTarget : ObservableObject
{
    private bool _isChecked;
    private long _bytes = -1;
    private int _files;
    private string _status = "";

    public string Category { get; init; } = "";
    public string Name { get; init; } = "";
    public string Description { get; init; } = "";
    public string Glyph { get; init; } = "";
    public bool RequiresAdmin { get; init; }
    public string? Warning { get; init; }
    /// <summary>Procesos que deben estar cerrados (navegadores).</summary>
    public string[] BlockingProcesses { get; init; } = Array.Empty<string>();
    /// <summary>Devuelve (carpeta, patrón, recursivo). Para archivos sueltos: (carpeta, "nombre", false).</summary>
    public Func<IEnumerable<(string Dir, string Pattern, bool Recursive)>> Locations { get; init; } = () => Array.Empty<(string, string, bool)>();
    /// <summary>Acción especial en lugar de borrar archivos (p. ej. vaciar la papelera).</summary>
    public Func<long>? MeasureSpecial { get; init; }
    public Func<(long freed, string msg)>? CleanSpecial { get; init; }

    /// <summary>No entra en la limpieza programada si el usuario no lo eligió.</summary>
    public bool OptIn { get; init; }
    /// <summary>Motivo para no tocar este elemento; si está, no se marca, no se mide ni se limpia.</summary>
    public string? Blocked { get; init; }
    public bool IsBlocked => Blocked is not null;
    public bool IsAllowed => Blocked is null;

    public bool IsChecked { get => _isChecked && !IsBlocked; set => Set(ref _isChecked, value && !IsBlocked); }
    public long Bytes { get => _bytes; set { Set(ref _bytes, value); OnPropertyChanged(nameof(SizeText)); } }
    public int Files { get => _files; set { Set(ref _files, value); OnPropertyChanged(nameof(SizeText)); } }
    public string Status { get => _status; set => Set(ref _status, value); }
    public string SizeText => Bytes < 0 ? "—" : Bytes == 0 ? "Vacío" : L.F("{0} · {1:N0} archivos", Format.Bytes((ulong)Bytes), Files);
    public bool HasWarning => !string.IsNullOrEmpty(Warning);
}

/// <summary>Análisis y limpieza de archivos basura, cachés de navegadores, cookies y papelera.</summary>
public static class CleanupService
{
    private static string Env(Environment.SpecialFolder f) => Environment.GetFolderPath(f);
    private static readonly string Local = Env(Environment.SpecialFolder.LocalApplicationData);
    private static readonly string Roaming = Env(Environment.SpecialFolder.ApplicationData);
    private static readonly string WinDir = Env(Environment.SpecialFolder.Windows);
    private static readonly string ProgData = Env(Environment.SpecialFolder.CommonApplicationData);

    /// <summary>Los archivos modificados en la última hora no se tocan (pueden estar en uso).</summary>
    private static readonly TimeSpan SafetyAge = TimeSpan.FromHours(1);

    // ---------------- catálogo ----------------

    public static List<CleanTarget> BuildTargets()
    {
        var (temp, tempProblem) = UserTemp();
        var list = new List<CleanTarget>
        {
            new() { Category = "Sistema", Name = "Archivos temporales del usuario", Glyph = "", IsChecked = true,
                    Blocked = tempProblem is null ? null : L.F("La carpeta temporal apunta a {0}. No se limpia por seguridad.", temp),
                    Description = "Carpeta %TEMP%: restos que dejan instaladores y programas.",
                    Locations = () => tempProblem is null ? new[] { (temp, "*", true) } : Array.Empty<(string, string, bool)>() },
            new() { Category = "Sistema", Name = "Archivos temporales de Windows", Glyph = "", IsChecked = true, RequiresAdmin = true,
                    Description = "Carpeta Windows\\Temp.",
                    Locations = () => new[] { (Path.Combine(WinDir, "Temp"), "*", true) } },
            new() { Category = "Sistema", Name = "Papelera de reciclaje", Glyph = "", IsChecked = true,
                    Description = "Vacía la papelera de todas las unidades.",
                    MeasureSpecial = RecycleBinSize, CleanSpecial = EmptyRecycleBin },
            new() { Category = "Sistema", Name = "Caché de miniaturas", Glyph = "", IsChecked = true,
                    Description = "Miniaturas de imágenes y videos del Explorador (se regeneran solas).",
                    Locations = () => new[] { (Path.Combine(Local, @"Microsoft\Windows\Explorer"), "thumbcache_*.db", false) } },
            new() { Category = "Sistema", Name = "Informes de errores de Windows", Glyph = "", IsChecked = true,
                    Description = "Reportes de fallas ya enviados o en cola.",
                    Locations = () => new[]
                    {
                        (Path.Combine(Local, @"Microsoft\Windows\WER"), "*", true),
                        (Path.Combine(ProgData, @"Microsoft\Windows\WER\ReportArchive"), "*", true),
                        (Path.Combine(ProgData, @"Microsoft\Windows\WER\ReportQueue"), "*", true),
                    } },
            new() { Category = "Sistema", Name = "Volcados de memoria por fallas", Glyph = "", IsChecked = false, OptIn = true,
                    Description = "Archivos .dmp que crean los programas y Windows al colgarse. Sirven para saber por qué se colgó.",
                    Locations = () => new[]
                    {
                        (Path.Combine(Local, "CrashDumps"), "*.dmp", false),
                        (Path.Combine(WinDir, "Minidump"), "*.dmp", false),
                        (WinDir, "MEMORY.DMP", false),
                    } },
            new() { Category = "Sistema", Name = "Caché de sombreadores (DirectX, NVIDIA, AMD)", Glyph = "", IsChecked = false,
                    Description = "Se regenera al abrir juegos; el primer arranque puede tardar un poco más.",
                    Locations = () => new[]
                    {
                        (Path.Combine(Local, "D3DSCache"), "*", true),
                        (Path.Combine(Local, @"NVIDIA\DXCache"), "*", true),
                        (Path.Combine(Local, @"NVIDIA\GLCache"), "*", true),
                        (Path.Combine(Local, @"AMD\DxCache"), "*", true),
                        (Path.Combine(Local, @"AMD\DxcCache"), "*", true),
                        (Path.Combine(Local, @"AMD\VkCache"), "*", true),
                    } },
            new() { Category = "Sistema", Name = "Descargas de Windows Update", Glyph = "", IsChecked = false, RequiresAdmin = true,
                    Description = "Instaladores de actualizaciones ya aplicadas (SoftwareDistribution\\Download).",
                    Locations = () => new[] { (Path.Combine(WinDir, @"SoftwareDistribution\Download"), "*", true) } },
            new() { Category = "Sistema", Name = "Caché de Optimización de distribución", Glyph = "", IsChecked = false, RequiresAdmin = true,
                    Description = "Partes de actualizaciones compartidas con otras PC.",
                    Locations = () => new[] { (Path.Combine(WinDir, @"ServiceProfiles\NetworkService\AppData\Local\Microsoft\Windows\DeliveryOptimization\Cache"), "*", true) } },
            new() { Category = "Sistema", Name = "Registros (logs) de Windows", Glyph = "", IsChecked = false, RequiresAdmin = true,
                    Description = "Archivos .log de Windows\\Logs (CBS, DISM, etc.).",
                    Locations = () => new[] { (Path.Combine(WinDir, "Logs"), "*.log", true) } },
            new() { Category = "Privacidad", Name = "Documentos recientes", Glyph = "", IsChecked = false,
                    Description = "Lista de archivos abiertos recientemente (sólo los accesos directos, no los archivos).",
                    Locations = () => new[] { (Path.Combine(Roaming, @"Microsoft\Windows\Recent"), "*.lnk", false) } },
        };

        list.AddRange(BrowserTargets());
        return list;
    }

    // ---------------- carpeta temporal ----------------

    /// <summary>La carpeta %TEMP% y, si no es seguro limpiarla, el motivo. Se revisa también a dónde apunta de verdad.</summary>
    private static (string dir, string? problem) UserTemp()
    {
        string temp = "";
        try
        {
            temp = Path.GetTempPath();
            var known = KnownFolders();
            string shown = temp.Length > 3 ? temp.TrimEnd('\\') : temp;
            string? problem = CleanRules.TempProblem(temp, known);
            // una unión o enlace puede llevar la carpeta «temp» a cualquier otro lado
            if (problem is null && RealPath(temp) is var real && !real.Equals(shown, StringComparison.OrdinalIgnoreCase))
            {
                problem = CleanRules.TempProblem(real, known);
                if (problem is not null) shown = real;
            }
            if (problem is not null) Log.Warn($"Carpeta temporal «{temp}» sin limpiar: {problem}");
            return (problem is null ? temp : shown, problem);
        }
        catch (Exception ex) { Log.Warn($"Temp folder: {ex.Message}"); return (temp, ex.Message); }
    }

    private static TempKnown KnownFolders()
    {
        string profile = Env(Environment.SpecialFolder.UserProfile);
        string downloads = Path.Combine(profile, "Downloads");
        if (OperatingSystem.IsWindows())
            try
            {
                using var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\User Shell Folders");
                if (k?.GetValue("{374DE290-123F-4565-9164-39C4925E467B}") is string d && d.Length > 0) downloads = Environment.ExpandEnvironmentVariables(d);
            }
            catch (Exception ex) { Log.Once("Cleanup: downloads folder", ex); }
        return new TempKnown(WinDir, profile, Env(Environment.SpecialFolder.DesktopDirectory), Env(Environment.SpecialFolder.MyDocuments), downloads,
            Env(Environment.SpecialFolder.ProgramFiles), Env(Environment.SpecialFolder.ProgramFilesX86), ProgData, Local);
    }

    /// <summary>La ruta siguiendo las uniones y enlaces de cada tramo.</summary>
    private static string RealPath(string path)
    {
        var full = Path.GetFullPath(path);
        string current = Path.GetPathRoot(full) ?? "";
        foreach (var part in full[current.Length..].Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries))
        {
            current = Path.Combine(current, part);
            var dir = new DirectoryInfo(current);
            if (dir.Exists && dir.LinkTarget is not null) current = dir.ResolveLinkTarget(true)?.FullName ?? current;
        }
        return current.Length > 3 ? current.TrimEnd('\\') : current;
    }

    // ---------------- navegadores ----------------

    private sealed record Browser(string Name, string UserData, string? CacheRoot, string[] Processes, bool Firefox = false);

    private static IEnumerable<Browser> KnownBrowsers() => new[]
    {
        new Browser("Google Chrome", Path.Combine(Local, @"Google\Chrome\User Data"), null, new[] { "chrome" }),
        new Browser("Microsoft Edge", Path.Combine(Local, @"Microsoft\Edge\User Data"), null, new[] { "msedge" }),
        new Browser("Brave", Path.Combine(Local, @"BraveSoftware\Brave-Browser\User Data"), null, new[] { "brave" }),
        new Browser("Vivaldi", Path.Combine(Local, @"Vivaldi\User Data"), null, new[] { "vivaldi" }),
        new Browser("Chromium", Path.Combine(Local, @"Chromium\User Data"), null, new[] { "chrome", "chromium" }),
        new Browser("Opera", Path.Combine(Roaming, @"Opera Software\Opera Stable"), Path.Combine(Local, @"Opera Software\Opera Stable"), new[] { "opera" }),
        new Browser("Opera GX", Path.Combine(Roaming, @"Opera Software\Opera GX Stable"), Path.Combine(Local, @"Opera Software\Opera GX Stable"), new[] { "opera" }),
        new Browser("Mozilla Firefox", Path.Combine(Roaming, @"Mozilla\Firefox\Profiles"), Path.Combine(Local, @"Mozilla\Firefox\Profiles"), new[] { "firefox" }, Firefox: true),
    };

    /// <summary>Carpetas de perfil de un navegador Chromium (Default, Profile 1, …). Opera usa la raíz como perfil.</summary>
    private static IEnumerable<string> ChromiumProfiles(Browser b)
    {
        if (!Directory.Exists(b.UserData)) yield break;
        if (b.CacheRoot is not null) { yield return b.UserData; yield break; }   // Opera
        foreach (var d in SafeDirs(b.UserData))
        {
            var n = Path.GetFileName(d);
            if (n == "Default" || n.StartsWith("Profile ") || n == "Guest Profile") yield return d;
        }
    }

    private static IEnumerable<CleanTarget> BrowserTargets()
    {
        foreach (var b in KnownBrowsers())
        {
            if (!Directory.Exists(b.UserData)) continue;
            string cat = $"Navegador · {b.Name}";

            if (b.Firefox)
            {
                yield return new CleanTarget
                {
                    Category = cat, Name = $"Caché de {b.Name}", Glyph = "", IsChecked = true, BlockingProcesses = b.Processes,
                    Description = "Páginas e imágenes guardadas para cargar más rápido (se vuelven a descargar).",
                    Locations = () => SafeDirs(b.CacheRoot!).SelectMany(p => new[]
                    {
                        (Path.Combine(p, "cache2"), "*", true), (Path.Combine(p, "startupCache"), "*", true), (Path.Combine(p, "thumbnails"), "*", true),
                    }),
                };
                yield return new CleanTarget
                {
                    Category = cat, Name = $"Cookies de {b.Name}", Glyph = "", IsChecked = false, BlockingProcesses = b.Processes,
                    Description = "Datos que guardan los sitios (sesiones, preferencias).",
                    Warning = "Vas a tener que volver a iniciar sesión en los sitios web.",
                    Locations = () => SafeDirs(b.UserData).SelectMany(p => new[] { (p, "cookies.sqlite", false), (p, "cookies.sqlite-wal", false), (p, "cookies.sqlite-shm", false) }),
                };
                continue;
            }

            yield return new CleanTarget
            {
                Category = cat, Name = $"Caché de {b.Name}", Glyph = "", IsChecked = true, BlockingProcesses = b.Processes,
                Description = "Páginas, imágenes, código y sombreadores guardados (se vuelven a descargar).",
                Locations = () =>
                {
                    var locs = new List<(string, string, bool)>();
                    foreach (var p in ChromiumProfiles(b))
                    {
                        string baseDir = b.CacheRoot ?? p;   // Opera guarda la caché en AppData\Local
                        foreach (var sub in new[] { "Cache", "Code Cache", "GPUCache", @"Service Worker\CacheStorage", @"Service Worker\ScriptCache", "DawnCache", "DawnGraphiteCache", "DawnWebGPUCache" })
                            locs.Add((Path.Combine(baseDir, sub), "*", true));
                    }
                    foreach (var sub in new[] { "ShaderCache", "GrShaderCache", "GraphiteDawnCache" })
                        locs.Add((Path.Combine(b.UserData, sub), "*", true));
                    return locs;
                },
            };
            yield return new CleanTarget
            {
                Category = cat, Name = $"Cookies de {b.Name}", Glyph = "", IsChecked = false, BlockingProcesses = b.Processes,
                Description = "Datos que guardan los sitios (sesiones, preferencias).",
                Warning = "Vas a tener que volver a iniciar sesión en los sitios web.",
                Locations = () => ChromiumProfiles(b).SelectMany(p => new[]
                {
                    (Path.Combine(p, "Network"), "Cookies", false), (Path.Combine(p, "Network"), "Cookies-journal", false),
                    (p, "Cookies", false), (p, "Cookies-journal", false),
                }),
            };
        }
    }

    // ---------------- análisis y limpieza ----------------

    public static bool IsAdmin()
    {
        try
        {
            using var id = System.Security.Principal.WindowsIdentity.GetCurrent();
            return new System.Security.Principal.WindowsPrincipal(id).IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);
        }
        catch (Exception ex) { Log.Once("Cleanup: admin check", ex); return false; }
    }

    public static string? RunningBlocker(CleanTarget t)
    {
        foreach (var p in t.BlockingProcesses)
            try { if (Process.GetProcessesByName(p).Length > 0) return p; } catch (Exception ex) { Log.Once("Cleanup: running programs", ex); }
        return null;
    }

    public static void Measure(CleanTarget t)
    {
        if (t.IsBlocked) { t.Bytes = -1; t.Files = 0; return; }
        if (t.MeasureSpecial is not null) { t.Bytes = t.MeasureSpecial(); t.Files = 0; return; }
        long bytes = 0; int files = 0;
        foreach (var f in EnumerateFiles(t))
        {
            try { bytes += new FileInfo(f).Length; files++; } catch { /* desapareció entre que se listó y se midió */ }
        }
        t.Bytes = bytes;
        t.Files = files;
    }

    /// <summary>Borra los archivos del elemento. Devuelve bytes liberados y un mensaje.</summary>
    public static (long freed, int deleted, int skipped) Clean(CleanTarget t)
    {
        if (t.IsBlocked) return (0, 0, 0);
        if (t.CleanSpecial is not null)
        {
            var (fr, msg) = t.CleanSpecial();
            t.Status = msg;
            return (fr, 0, 0);
        }
        long freed = 0; int deleted = 0, skipped = 0;
        bool elsewhere = false;
        var now = DateTime.Now;
        // Las carpetas viejas se anotan antes de borrar: borrar archivos cambia su fecha de modificación.
        var oldDirs = new List<(string Path, string? Root)>();
        var files = new List<(string Path, string? Root)>();
        foreach (var place in t.Locations())
        {
            if (string.IsNullOrEmpty(place.Dir) || !Directory.Exists(place.Dir)) continue;
            var root = SafeDelete.Real(place.Dir);
            if (root is not null && CleanRules.LeadsElsewhere(place.Dir, root, KnownFolders()))
            {
                Log.Warn($"Limpieza «{t.Name}»: la carpeta es un enlace a otro lado; no se toca.");
                elsewhere = true;
                continue;
            }
            files.AddRange(Files(place).Select(f => (f, root)));
            if (!place.Recursive) continue;
            foreach (var d in SafeAllDirs(place.Dir))
                try { if (now - Directory.GetLastWriteTime(d) > SafetyAge) oldDirs.Add((d, root)); } catch { /* sin fecha no se la considera vieja: no se borra */ }
        }
        foreach (var (f, root) in files)
        {
            try
            {
                var fi = new FileInfo(f);
                if (now - fi.LastWriteTime < SafetyAge && !t.Name.StartsWith("Cookies")) { skipped++; continue; }
                long len = fi.Length;
                SafeDelete.Delete(f, root);
                freed += len; deleted++;
            }
            catch { skipped++; }   // en uso o sin permiso: se saltea, como hacen los limpiadores conocidos
        }
        // carpetas que quedaron vacías (las nuevas se dejan: puede que un programa las acabe de crear)
        foreach (var (d, root) in oldDirs.OrderByDescending(x => x.Path.Length))
            try { if (!Directory.EnumerateFileSystemEntries(d).Any()) SafeDelete.Delete(d, root, directory: true); } catch { /* en uso o sin permiso: la carpeta vacía queda */ }
        t.Status = elsewhere && files.Count == 0 ? L.T("La carpeta es un enlace a otro lado: no se toca.")
            : skipped > 0 ? L.F("Liberado {0} · {1:N0} en uso o protegidos", Format.Bytes((ulong)freed), skipped) : L.F("Liberado {0}", Format.Bytes((ulong)freed));
        return (freed, deleted, skipped);
    }

    private static IEnumerable<string> EnumerateFiles(CleanTarget t) => t.Locations().SelectMany(Files);

    private static IEnumerable<string> Files((string Dir, string Pattern, bool Recursive) place)
    {
        if (string.IsNullOrEmpty(place.Dir) || !Directory.Exists(place.Dir)) return Array.Empty<string>();
        try
        {
            return Directory.EnumerateFiles(place.Dir, place.Pattern, new EnumerationOptions
            {
                RecurseSubdirectories = place.Recursive, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint,
            });
        }
        catch (Exception ex) { Log.Once("Cleanup: list files", ex); return Array.Empty<string>(); }
    }

    private static IEnumerable<string> SafeDirs(string dir)
    {
        try { return Directory.Exists(dir) ? Directory.GetDirectories(dir) : Array.Empty<string>(); }
        catch (Exception ex) { Log.Once("Cleanup: list folders", ex); return Array.Empty<string>(); }
    }

    private static IEnumerable<string> SafeAllDirs(string dir)
    {
        try
        {
            return Directory.EnumerateDirectories(dir, "*", new EnumerationOptions
            { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint });
        }
        catch (Exception ex) { Log.Once("Cleanup: list all folders", ex); return Array.Empty<string>(); }
    }

    // ---------------- papelera ----------------

    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    private struct SHQUERYRBINFO { public int cbSize; public long i64Size; public long i64NumItems; }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] private static extern int SHQueryRecycleBin(string? root, ref SHQUERYRBINFO info);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] private static extern int SHEmptyRecycleBin(IntPtr hwnd, string? root, uint flags);

    private static long RecycleBinSize()
    {
        var info = new SHQUERYRBINFO { cbSize = Marshal.SizeOf<SHQUERYRBINFO>() };
        return SHQueryRecycleBin(null, ref info) == 0 ? info.i64Size : 0;
    }

    private static (long, string) EmptyRecycleBin()
    {
        long before = RecycleBinSize();
        const uint SHERB_NOCONFIRMATION = 1, SHERB_NOPROGRESSUI = 2, SHERB_NOSOUND = 4;
        int hr = SHEmptyRecycleBin(IntPtr.Zero, null, SHERB_NOCONFIRMATION | SHERB_NOPROGRESSUI | SHERB_NOSOUND);
        return hr == 0 || before == 0 ? (before, L.F("Liberado {0}", Format.Bytes((ulong)before))) : (0, "No se pudo vaciar la papelera");
    }

    // ---------------- herramientas de Windows ----------------

    public static void OpenDiskCleanup() => Start(System.IO.Path.Combine(Environment.SystemDirectory, "cleanmgr.exe"));
    public static void OpenStorageSense() => Start("ms-settings:storagesense");
    public static void OpenAppsSettings() => Start("ms-settings:appsfeatures");

    /// <summary>Limpieza de componentes de Windows (WinSxS) con DISM. Requiere administrador y puede tardar varios minutos.</summary>
    public static Task<int> RunComponentCleanupAsync() => Task.Run(() =>
    {
        var psi = new ProcessStartInfo(System.IO.Path.Combine(Environment.SystemDirectory, "dism.exe"), "/Online /Cleanup-Image /StartComponentCleanup")
        { UseShellExecute = false, CreateNoWindow = true };
        using var p = Process.Start(psi);
        p?.WaitForExit();
        return p?.ExitCode ?? -1;
    });

    private static void Start(string target)
    {
        if (target.StartsWith("ms-settings:", StringComparison.Ordinal)) { Links.Open(target); return; }
        try { Process.Start(new ProcessStartInfo(target) { UseShellExecute = true }); }
        catch (Exception ex) { Log.Warn($"Start {target}: {ex.Message}"); }
    }
}
