using System.Diagnostics;
using System.IO;
using Microsoft.Win32;
using Specs.Core;
using Specs.Models;

namespace Specs.Services;

/// <summary>Programa instalado (entrada de «Agregar o quitar programas»).</summary>
public sealed class InstalledProgram
{
    public string Name { get; init; } = "";
    public string Publisher { get; init; } = "";
    public string Version { get; init; } = "";
    public DateTime? InstallDate { get; init; }
    public long SizeBytes { get; init; }
    public string InstallLocation { get; init; } = "";
    public string UninstallString { get; init; } = "";
    public bool IsMsi { get; init; }
    public string KeyName { get; init; } = "";
    internal RegistryHive Hive { get; init; }
    internal RegistryView View { get; init; }
    internal string KeyPath { get; init; } = "";       // ruta dentro de la colmena

    public string SizeText => SizeBytes > 0 ? Format.Bytes((ulong)SizeBytes) : "";
    public string DateText => InstallDate is { } d ? d.ToString("dd/MM/yyyy") : "";
    public string Scope => Hive == RegistryHive.CurrentUser ? "Sólo este usuario" : View == RegistryView.Registry32 ? "Todos los usuarios (32 bits)" : "Todos los usuarios";
    public string RegistryFullPath => (Hive == RegistryHive.CurrentUser ? "HKEY_CURRENT_USER\\" : "HKEY_LOCAL_MACHINE\\") + KeyPath;
    public bool HasUninstaller => UninstallString.Length > 0;
}

/// <summary>Posible resto de un programa desinstalado.</summary>
public sealed class Leftover : ObservableObject
{
    private bool _checked;
    public string Kind { get; init; } = "";           // Carpeta · Acceso directo · Registro · Inicio automático · Tarea programada
    public string Path { get; init; } = "";
    public Confidence Confidence { get; init; }
    public string Reason { get; init; } = "";
    public long SizeBytes { get; init; }
    internal RegistryHive Hive { get; init; }
    internal RegistryView View { get; init; }
    internal string RegKey { get; init; } = "";
    internal string RegValue { get; init; } = "";
    public string SizeText => SizeBytes > 0 ? Format.Bytes((ulong)SizeBytes) : "";
    public string ConfidenceText => Confidence switch { Confidence.Alta => "Alta", Confidence.Media => "Media", _ => "Baja" };
    public string ConfidenceKey => Confidence switch { Confidence.Alta => "SevExcellentBrush", Confidence.Media => "SevWarningBrush", _ => "TextDimBrush" };
    public bool IsChecked { get => _checked; set => Set(ref _checked, value); }
}

/// <summary>
/// Desinstalador con búsqueda de restos. Lista los programas de las mismas claves que usa Windows, ejecuta su
/// desinstalador original y después busca carpetas, accesos directos, claves de registro, entradas de inicio y
/// tareas programadas que quedaron. Inspirado en Bulk Crap Uninstaller (niveles de confianza y respaldo antes de
/// borrar); implementación propia. Nada se borra sin confirmar: los archivos van a la Papelera y el registro se
/// respalda en un archivo .reg.
/// </summary>
public static class UninstallService
{
    private const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall";
    public static readonly string BackupDir = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SPECS", "respaldos");

    // ------------------------------------------------------------ lista
    public static List<InstalledProgram> Collect()
    {
        var list = new List<InstalledProgram>();
        Read(list, RegistryHive.LocalMachine, RegistryView.Registry64);
        Read(list, RegistryHive.LocalMachine, RegistryView.Registry32);
        Read(list, RegistryHive.CurrentUser, RegistryView.Registry64);
        return list.GroupBy(p => (p.Name.ToLowerInvariant(), p.Version)).Select(g => g.First())
                   .OrderBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    private static void Read(List<InstalledProgram> list, RegistryHive hive, RegistryView view)
    {
        try
        {
            using var root = RegistryKey.OpenBaseKey(hive, view);
            using var k = root.OpenSubKey(UninstallKey);
            if (k is null) return;
            foreach (var sub in k.GetSubKeyNames())
            {
                try
                {
                    using var e = k.OpenSubKey(sub);
                    if (e is null) continue;
                    var name = (e.GetValue("DisplayName") as string ?? "").Trim();
                    if (name.Length == 0) continue;
                    if (e.GetValue("SystemComponent") is int sc && sc == 1) continue;           // componentes internos
                    if (e.GetValue("ParentKeyName") is string { Length: > 0 }) continue;        // actualizaciones de otro programa
                    var rel = e.GetValue("ReleaseType") as string ?? "";
                    if (rel.Contains("Update", StringComparison.OrdinalIgnoreCase) || rel.Contains("Hotfix", StringComparison.OrdinalIgnoreCase)) continue;
                    var uninst = (e.GetValue("UninstallString") as string ?? "").Trim();
                    bool msi = e.GetValue("WindowsInstaller") is int wi && wi == 1;
                    if (uninst.Length == 0 && !msi) continue;
                    DateTime? date = null;
                    if (e.GetValue("InstallDate") is string ds && DateTime.TryParseExact(ds, "yyyyMMdd", null, System.Globalization.DateTimeStyles.None, out var dt)) date = dt;
                    long size = e.GetValue("EstimatedSize") is int kb ? kb * 1024L : 0;
                    var loc = Environment.ExpandEnvironmentVariables((e.GetValue("InstallLocation") as string ?? "").Trim().Trim('"'));
                    if (loc.Length == 0 && e.GetValue("DisplayIcon") is string icon)
                    {
                        var ip = AutorunsService.ExePath(icon.Split(',')[0]);
                        if (File.Exists(ip)) loc = System.IO.Path.GetDirectoryName(ip) ?? "";
                    }
                    list.Add(new InstalledProgram
                    {
                        Name = name, Publisher = (e.GetValue("Publisher") as string ?? "").Trim(), Version = (e.GetValue("DisplayVersion") as string ?? "").Trim(),
                        InstallDate = date, SizeBytes = size, InstallLocation = loc.TrimEnd('\\'), UninstallString = uninst, IsMsi = msi,
                        KeyName = sub, Hive = hive, View = view, KeyPath = UninstallKey + "\\" + sub,
                    });
                }
                catch (Exception ex) { Log.Once("Installed program entry", ex); }
            }
        }
        catch (Exception ex) { Log.Warn($"Uninstall list {hive}/{view}: {ex.Message}"); }
    }

    public static bool StillInstalled(InstalledProgram p)
    {
        try { using var root = RegistryKey.OpenBaseKey(p.Hive, p.View); using var k = root.OpenSubKey(p.KeyPath); return k is not null; }
        catch { return true; }
    }

    // ------------------------------------------------------------ desinstalar
    private static readonly string[] TailNames = { "unins", "uninst", "au_", "un_a", "un_b", "_iu14d2n", "remove", "setup", "update" };

    /// <summary>
    /// Ejecuta el desinstalador del programa y espera a que termine. Muchos desinstaladores se copian a la carpeta
    /// temporal y siguen en otro proceso: se espera también a esos (hasta 30 minutos) o a que desaparezca la entrada.
    /// </summary>
    public static async Task<string> RunUninstallerAsync(InstalledProgram p, IProgress<string> progress, CancellationToken ct)
    {
        var psi = BuildStartInfo(p) ?? throw new InvalidOperationException("Este programa no tiene un desinstalador registrado.");
        progress.Report("Abriendo el desinstalador del programa…");
        var started = DateTime.Now;
        Process? proc;
        try { proc = Process.Start(psi); }
        catch (System.ComponentModel.Win32Exception ex) when (ex.NativeErrorCode == 1223) { return "Cancelaste el permiso de Windows: no se desinstaló nada."; }
        if (proc is not null)
        {
            progress.Report("Esperando a que termine el desinstalador (seguí sus pasos en su ventana)…");
            await proc.WaitForExitAsync(ct);
        }
        var limit = DateTime.Now.AddMinutes(30);
        while (DateTime.Now < limit)
        {
            ct.ThrowIfCancellationRequested();
            if (!StillInstalled(p)) return "El programa se desinstaló.";
            if (!TailRunning(started)) break;
            progress.Report("El desinstalador sigue trabajando…");
            await Task.Delay(1000, ct);
        }
        return StillInstalled(p)
            ? "El desinstalador terminó pero el programa sigue figurando como instalado (quizás cancelaste o pide reiniciar)."
            : "El programa se desinstaló.";
    }

    private static bool TailRunning(DateTime since)
    {
        foreach (var pr in Process.GetProcesses())
        {
            try
            {
                var n = pr.ProcessName.ToLowerInvariant();
                if (!TailNames.Any(n.Contains)) continue;
                if (pr.StartTime >= since.AddSeconds(-2)) return true;
            }
            catch { /* proceso del sistema o que ya terminó: no es el desinstalador */ }
            finally { pr.Dispose(); }
        }
        return false;
    }

    public static ProcessStartInfo? BuildStartInfo(InstalledProgram p)
    {
        if (p.IsMsi && Guid.TryParse(p.KeyName, out _))
            return new ProcessStartInfo(System.IO.Path.Combine(Environment.SystemDirectory, "msiexec.exe"), $"/x {p.KeyName}") { UseShellExecute = true };
        var cmd = Environment.ExpandEnvironmentVariables(p.UninstallString);
        if (cmd.Length == 0) return null;
        // «MsiExec.exe /I{GUID}» abre la reparación: se cambia por /X (desinstalar)
        if (cmd.Contains("msiexec", StringComparison.OrdinalIgnoreCase))
        {
            var m = System.Text.RegularExpressions.Regex.Match(cmd, @"\{[0-9A-Fa-f\-]{36}\}");
            if (m.Success) return new ProcessStartInfo(System.IO.Path.Combine(Environment.SystemDirectory, "msiexec.exe"), $"/x {m.Value}") { UseShellExecute = true };
        }
        string exe, args;
        if (cmd.StartsWith('"')) { int e = cmd.IndexOf('"', 1); exe = e > 0 ? cmd[1..e] : cmd.Trim('"'); args = e > 0 ? cmd[(e + 1)..].Trim() : ""; }
        else
        {
            int i = cmd.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
            if (i > 0) { exe = cmd[..(i + 4)]; args = cmd[(i + 4)..].Trim(); }
            else { var parts = cmd.Split(' ', 2); exe = parts[0]; args = parts.Length > 1 ? parts[1] : ""; }
        }
        return new ProcessStartInfo(exe, args) { UseShellExecute = true, WorkingDirectory = System.IO.Path.GetDirectoryName(exe) ?? "" };
    }

    // ------------------------------------------------------------ restos
    private static IEnumerable<string> ProtectedRoots()
    {
        foreach (Environment.SpecialFolder f in Enum.GetValues<Environment.SpecialFolder>())
        {
            string p;
            try { p = Environment.GetFolderPath(f); } catch { continue; }
            if (!string.IsNullOrEmpty(p)) yield return p;
        }
        yield return System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs");
        yield return System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "AppData");
        yield return System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "AppData", "LocalLow");
        yield return System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
        yield return System.IO.Path.GetDirectoryName(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)) ?? @"C:\Users";
        yield return AppContext.BaseDirectory.TrimEnd('\\');          // SPECS OPTIMUS mismo
        yield return BackupDir;
    }

    /// <summary>Busca restos del programa. <paramref name="stillInstalled"/> cambia el aviso pero no la búsqueda.</summary>
    public static List<Leftover> FindLeftovers(InstalledProgram p, CancellationToken ct)
    {
        var roots = ProtectedRoots().ToList();
        var found = new List<Leftover>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        bool Safe(string path) => !LeftoverRules.IsProtected(path, roots);

        void AddPath(string kind, string path, Confidence c, string reason)
        {
            if (!seen.Add(path) || !Safe(path)) return;
            long size = 0;
            if (kind == "Carpeta") size = FolderSize(path, ct);
            else try { size = new FileInfo(path).Length; } catch { /* el resto se lista igual, sin tamaño */ }
            found.Add(new Leftover { Kind = kind, Path = path, Confidence = c, Reason = reason, SizeBytes = size, IsChecked = c >= Confidence.Media });
        }

        // 1) carpeta de instalación
        if (p.InstallLocation.Length > 0 && Directory.Exists(p.InstallLocation))
            AddPath("Carpeta", p.InstallLocation, Confidence.Alta, "Carpeta de instalación registrada");

        // 2) carpetas con el nombre del programa (directas o dentro de la carpeta del fabricante)
        var bases = new[]
        {
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs"),
            System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "AppData", "LocalLow"),
        }.Where(Directory.Exists).Distinct(StringComparer.OrdinalIgnoreCase);
        foreach (var b in bases)
        {
            ct.ThrowIfCancellationRequested();
            foreach (var dir in SafeDirs(b))
            {
                var name = System.IO.Path.GetFileName(dir);
                if (LeftoverRules.Match(name, p.Name, p.Publisher) is { } c) AddPath("Carpeta", dir, c, L.F("Carpeta con el nombre del programa en {0}", Shorten(b)));
                else if (p.Publisher.Length > 0 && LeftoverRules.Key(name) == LeftoverRules.Key(p.Publisher))
                    foreach (var sub in SafeDirs(dir))
                        if (LeftoverRules.Match(System.IO.Path.GetFileName(sub), p.Name, p.Publisher) is { } c2)
                            AddPath("Carpeta", sub, c2, L.F("Carpeta del programa dentro de la del fabricante ({0})", name));
            }
        }

        // 3) accesos directos del menú Inicio y del escritorio
        foreach (var sm in new[] { Environment.GetFolderPath(Environment.SpecialFolder.Programs), Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms),
                                   Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory) })
        {
            if (!Directory.Exists(sm)) continue;
            foreach (var dir in SafeDirs(sm))
                if (LeftoverRules.Match(System.IO.Path.GetFileName(dir), p.Name, p.Publisher) == Confidence.Alta)
                    AddPath("Carpeta", dir, Confidence.Alta, "Carpeta del menú Inicio");
            IEnumerable<string> links;
            try { links = Directory.EnumerateFiles(sm, "*.lnk", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, MaxRecursionDepth = 2 }).ToList(); }
            catch { continue; }
            foreach (var lnk in links)
            {
                var target = AutorunsService.ShortcutTarget(lnk) ?? "";
                bool inside = p.InstallLocation.Length > 3 && target.StartsWith(p.InstallLocation + "\\", StringComparison.OrdinalIgnoreCase);
                bool named = LeftoverRules.Match(System.IO.Path.GetFileNameWithoutExtension(lnk), p.Name, p.Publisher) == Confidence.Alta && (target.Length == 0 || !File.Exists(target));
                if (inside || named) AddPath("Acceso directo", lnk, Confidence.Alta, inside ? "Apunta a la carpeta del programa" : "Acceso directo roto con el nombre del programa");
            }
        }

        // 4) registro: Software\Programa y Software\Fabricante\Programa
        foreach (var (hive, view) in new[] { (RegistryHive.CurrentUser, RegistryView.Registry64), (RegistryHive.LocalMachine, RegistryView.Registry64), (RegistryHive.LocalMachine, RegistryView.Registry32) })
        {
            try
            {
                using var root = RegistryKey.OpenBaseKey(hive, view);
                using var sw = root.OpenSubKey("Software");
                if (sw is null) continue;
                foreach (var name in sw.GetSubKeyNames())
                {
                    if (LeftoverRules.Match(name, p.Name, p.Publisher) is { } c)
                        AddReg(found, seen, hive, view, $@"Software\{name}", "", c, "Clave de registro con el nombre del programa");
                    else if (p.Publisher.Length > 0 && LeftoverRules.Key(name) == LeftoverRules.Key(p.Publisher) && !LeftoverRules.IsShared(name))
                    {
                        using var pub = sw.OpenSubKey(name);
                        if (pub is null) continue;
                        foreach (var sub in pub.GetSubKeyNames())
                            if (LeftoverRules.Match(sub, p.Name, p.Publisher) is { } c2)
                                AddReg(found, seen, hive, view, $@"Software\{name}\{sub}", "", c2, L.F("Clave del programa dentro de la del fabricante ({0})", name));
                    }
                }
            }
            catch (Exception ex) { Log.Once("Leftovers: registry", ex); }
        }

        // 5) la propia entrada de «Agregar o quitar programas», si quedó y la carpeta ya no existe
        if (StillInstalled(p) && (p.InstallLocation.Length == 0 || !Directory.Exists(p.InstallLocation)))
            AddReg(found, seen, p.Hive, p.View, p.KeyPath, "", Confidence.Media, "Entrada de «Programas instalados» que quedó huérfana");

        // 6) inicio automático y tareas que apuntan a la carpeta del programa
        if (p.InstallLocation.Length > 3)
        {
            foreach (var e in AutorunsService.Collect(new ExecHistory()))
                if (e.ExePath.StartsWith(p.InstallLocation + "\\", StringComparison.OrdinalIgnoreCase))
                {
                    if (e.Kind == "Registro")
                        AddReg(found, seen, e.MachineWide ? RegistryHive.LocalMachine : RegistryHive.CurrentUser,
                               e.Location.Contains("32 bits") ? RegistryView.Registry32 : RegistryView.Registry64,
                               @"Software\Microsoft\Windows\CurrentVersion\Run", e.Name, Confidence.Alta, "Arranque automático del programa", "Inicio automático");
                    else if (e.Kind == "Tarea programada")
                        found.Add(new Leftover { Kind = "Tarea programada", Path = e.TaskPath, Confidence = Confidence.Alta, Reason = "Tarea programada del programa", IsChecked = true });
                }
        }
        return found.OrderByDescending(f => f.Confidence).ThenBy(f => f.Kind).ThenBy(f => f.Path).ToList();
    }

    private static void AddReg(List<Leftover> found, HashSet<string> seen, RegistryHive hive, RegistryView view, string key, string value, Confidence c, string reason, string kind = "Registro")
    {
        string full = (hive == RegistryHive.CurrentUser ? "HKEY_CURRENT_USER\\" : "HKEY_LOCAL_MACHINE\\") + (view == RegistryView.Registry32 && hive == RegistryHive.LocalMachine ? key.Replace(@"Software\", @"Software\WOW6432Node\") : key)
                      + (value.Length > 0 ? $" → {value}" : "");
        if (!seen.Add(full)) return;
        // claves que nunca se tocan aunque coincidan
        var last = key.Split('\\')[^1];
        if (value.Length == 0 && (LeftoverRules.IsShared(last) || key.Count(ch => ch == '\\') < 1)) return;
        found.Add(new Leftover { Kind = kind, Path = full, Confidence = c, Reason = reason, Hive = hive, View = view, RegKey = key, RegValue = value, IsChecked = c >= Confidence.Media });
    }

    private static IEnumerable<string> SafeDirs(string dir)
    {
        try { return Directory.EnumerateDirectories(dir).ToList(); } catch { return Array.Empty<string>(); }
    }

    private static string Shorten(string path) => System.IO.Path.GetFileName(path.TrimEnd('\\')) is { Length: > 0 } n ? n : path;

    private static long FolderSize(string dir, CancellationToken ct)
    {
        long total = 0; int n = 0;
        try
        {
            foreach (var f in new DirectoryInfo(dir).EnumerateFiles("*", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint }))
            {
                if (++n > 200_000) break;
                if ((n & 1023) == 0) ct.ThrowIfCancellationRequested();
                try { total += f.Length; } catch { /* desapareció mientras se sumaba */ }
            }
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { Log.Once("Folder size", ex); }
        return total;
    }

    // ------------------------------------------------------------ borrar
    /// <summary>Borra lo marcado: archivos y carpetas a la Papelera; registro y tareas con respaldo previo.</summary>
    public static (List<Leftover> removed, int failed, string backup, List<Leftover> noFit) Remove(InstalledProgram p, IEnumerable<Leftover> items)
    {
        Directory.CreateDirectory(BackupDir);
        string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
        string safeName = string.Concat(p.Name.Where(ch => char.IsLetterOrDigit(ch) || ch == ' ')).Trim();
        if (safeName.Length > 40) safeName = safeName[..40];
        string backup = System.IO.Path.Combine(BackupDir, $"{stamp} {safeName}");
        int ok = 0, failed = 0, regN = 0;
        var removed = new List<Leftover>();
        var noFit = new List<Leftover>();   // la pantalla pregunta aparte por estos
        var roots = ProtectedRoots().ToList();
        foreach (var it in items)
        {
            int before = ok;
            try
            {
                switch (it.Kind)
                {
                    case "Carpeta" or "Acceso directo":
                        if (LeftoverRules.IsProtected(it.Path, roots)) { failed++; break; }   // segunda verificación antes de borrar
                        if (!File.Exists(it.Path) && !Directory.Exists(it.Path)) { ok++; break; }   // ya no está
                        var r = RecycleService.Recycle(new[] { it.Path });
                        if (r.Moved.Count == 1) ok++; else if (r.NoFit.Count == 1) noFit.Add(it); else failed++;
                        break;
                    case "Registro" or "Inicio automático":
                        // segunda verificación: nunca borrar claves raíz ni carpetas compartidas como «Software\Microsoft»
                        var segs = it.RegKey.Split('\\', StringSplitOptions.RemoveEmptyEntries);
                        if (it.RegValue.Length == 0 && (segs.Length < 2 || LeftoverRules.IsShared(segs[^1]))) { failed++; break; }
                        Directory.CreateDirectory(backup);
                        var exportKey = it.Path.Split(" → ")[0];
                        string regFile = System.IO.Path.Combine(backup, $"registro-{++regN}.reg");
                        RunReg($"export \"{exportKey}\" \"{regFile}\" /y");
                        if (!File.Exists(regFile)) { failed++; Log.Warn($"Sin respaldo de {exportKey}: no se borra"); break; }   // sin respaldo no se borra
                        using (var root = RegistryKey.OpenBaseKey(it.Hive, it.View))
                        {
                            if (it.RegValue.Length > 0) { using var k = root.OpenSubKey(it.RegKey, writable: true); k?.DeleteValue(it.RegValue, false); }
                            else root.DeleteSubKeyTree(it.RegKey, false);
                        }
                        ok++;
                        break;
                    case "Tarea programada":
                        var t = Type.GetTypeFromProgID("Schedule.Service");
                        if (t is null) { failed++; break; }
                        dynamic svc = Activator.CreateInstance(t)!;
                        svc.Connect();
                        int cut = it.Path.LastIndexOf('\\');
                        dynamic folder = svc.GetFolder(cut <= 0 ? "\\" : it.Path[..cut]);
                        dynamic task = folder.GetTask(it.Path[(cut + 1)..]);
                        Directory.CreateDirectory(backup);
                        File.WriteAllText(System.IO.Path.Combine(backup, $"tarea-{System.IO.Path.GetFileName(it.Path)}.xml"), (string)task.Xml);
                        folder.DeleteTask(it.Path[(cut + 1)..], 0);
                        ok++;
                        break;
                }
            }
            catch (Exception ex) { failed++; Log.Warn($"Leftover remove {it.Path}: {ex.Message}"); }
            if (ok > before) removed.Add(it);
        }
        Log.Info($"Leftovers of '{p.Name}': {ok} removed, {failed} failed");
        return (removed, failed, Directory.Exists(backup) ? backup : "", noFit);
    }

    internal static void RunReg(string args)
    {
        var psi = new ProcessStartInfo(System.IO.Path.Combine(Environment.SystemDirectory, "reg.exe"), args) { UseShellExecute = false, CreateNoWindow = true };
        using var pr = Process.Start(psi);
        pr?.WaitForExit(15000);
    }
}
