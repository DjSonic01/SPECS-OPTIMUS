using System.Diagnostics;
using System.IO;
using Microsoft.Win32;
using Specs.Core;

namespace Specs.Services;

/// <summary>Programa que arranca con Windows (clave Run, carpeta Inicio o tarea programada al iniciar sesión).</summary>
public sealed class AutorunEntry : ObservableObject
{
    private bool _enabled;
    public string Name { get; init; } = "";
    public string Command { get; init; } = "";
    public string ExePath { get; init; } = "";
    public string Description { get; init; } = "";     // a quién pertenece el programa (descripción / producto)
    public string Publisher { get; init; } = "";       // quién lo publica (empresa)
    public string Location { get; init; } = "";        // dónde está configurado el arranque
    public string Kind { get; init; } = "";            // Registro · Carpeta Inicio · Tarea programada
    public DateTime? LastRun { get; init; }
    public bool MachineWide { get; init; }
    public bool Missing { get; init; }                 // el ejecutable ya no existe
    internal RegistryHive ApprovedHive { get; init; }
    internal string ApprovedKey { get; init; } = "";
    internal string ApprovedValue { get; init; } = "";
    internal string TaskPath { get; init; } = "";
    internal RegistryView RunView { get; init; } = RegistryView.Registry64;
    internal string SourceFile { get; init; } = "";    // acceso directo o archivo de la carpeta Inicio

    public string InstallFolder => string.IsNullOrEmpty(ExePath) ? "" : Path.GetDirectoryName(ExePath) ?? "";
    public string LastRunText => ExecHistory.Describe(LastRun);
    public bool IsMicrosoft => Publisher.Contains("Microsoft", StringComparison.OrdinalIgnoreCase);
    public bool Enabled { get => _enabled; set { if (Set(ref _enabled, value)) OnPropertyChanged(nameof(State)); } }
    public string State => Enabled ? "Activado" : "Desactivado";
    public void Notify() { OnPropertyChanged(nameof(Enabled)); OnPropertyChanged(nameof(State)); }
}

/// <summary>
/// Gestor de inicio automático. Lee las mismas ubicaciones de inicio de sesión que el Administrador de tareas
/// (claves Run y carpetas Inicio) más las tareas programadas que arrancan al iniciar sesión o con el equipo
/// (ubicaciones tomadas como referencia de Autoruns de Sysinternals). Activa y desactiva sin borrar nada:
/// claves StartupApproved (igual que el Administrador de tareas) y la propiedad «Habilitada» de la tarea.
/// </summary>
public static class AutorunsService
{
    private const string Approved = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\";

    public static List<AutorunEntry> Collect(ExecHistory history)
    {
        var list = new List<AutorunEntry>();
        ReadRun(list, history, RegistryHive.CurrentUser, RegistryView.Registry64, "Registro del usuario (Run)", "Run", false);
        ReadRun(list, history, RegistryHive.LocalMachine, RegistryView.Registry64, "Registro del equipo (Run)", "Run", true);
        ReadRun(list, history, RegistryHive.LocalMachine, RegistryView.Registry32, "Registro del equipo, 32 bits (Run)", "Run32", true);
        ReadFolder(list, history, Environment.GetFolderPath(Environment.SpecialFolder.Startup), RegistryHive.CurrentUser, "Carpeta Inicio del usuario", false);
        ReadFolder(list, history, Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup), RegistryHive.LocalMachine, "Carpeta Inicio de todos los usuarios", true);
        ReadTasks(list, history);
        return list.OrderBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    private static AutorunEntry Make(ExecHistory h, string name, string cmd, string exe, string location, string kind, bool machine,
                                     RegistryHive hive = default, string key = "", string value = "", string task = "", bool enabled = true,
                                     RegistryView view = RegistryView.Registry64, string source = "")
    {
        string desc = "", pub = "";
        bool exists = File.Exists(exe);
        if (exists)
            try
            {
                var vi = FileVersionInfo.GetVersionInfo(exe);
                desc = (vi.FileDescription ?? "").Trim();
                if (desc.Length == 0) desc = (vi.ProductName ?? "").Trim();
                pub = (vi.CompanyName ?? "").Trim();
            }
            catch { /* sin datos de versión: se muestra el nombre del archivo */ }
        return new AutorunEntry
        {
            Name = name, Command = cmd, ExePath = exe, Description = desc, Publisher = pub, Location = location, Kind = kind,
            MachineWide = machine, Missing = exe.Length > 0 && !exists, LastRun = h.LastRun(exe),
            ApprovedHive = hive, ApprovedKey = key, ApprovedValue = value, TaskPath = task, Enabled = enabled,
            RunView = view, SourceFile = source,
        };
    }

    private static void ReadRun(List<AutorunEntry> list, ExecHistory h, RegistryHive hive, RegistryView view, string label, string approvedSub, bool machine)
    {
        try
        {
            using var root = RegistryKey.OpenBaseKey(hive, view);
            using var k = root.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run");
            if (k is null) return;
            foreach (var name in k.GetValueNames())
            {
                if (k.GetValue(name) is not string cmd || string.IsNullOrWhiteSpace(cmd)) continue;
                list.Add(Make(h, name, cmd, ExePath(cmd), label, "Registro", machine, hive, Approved + approvedSub, name,
                              enabled: IsApproved(hive, Approved + approvedSub, name), view: view));
            }
        }
        catch (Exception ex) { Log.Warn($"Autoruns {label}: {ex.Message}"); }
    }

    private static void ReadFolder(List<AutorunEntry> list, ExecHistory h, string dir, RegistryHive hive, string label, bool machine)
    {
        try
        {
            if (!Directory.Exists(dir)) return;
            foreach (var f in Directory.EnumerateFiles(dir))
            {
                var file = Path.GetFileName(f);
                if (file.Equals("desktop.ini", StringComparison.OrdinalIgnoreCase)) continue;
                string target = f.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) ? ShortcutTarget(f) ?? f : f;
                list.Add(Make(h, Path.GetFileNameWithoutExtension(f), target, target, label, "Carpeta Inicio", machine, hive,
                              Approved + "StartupFolder", file, enabled: IsApproved(hive, Approved + "StartupFolder", file), source: f));
            }
        }
        catch (Exception ex) { Log.Warn($"Autoruns {label}: {ex.Message}"); }
    }

    /// <summary>Tareas programadas con disparador «al iniciar sesión» (9) o «al iniciar el sistema» (8), sin las de Windows.</summary>
    private static void ReadTasks(List<AutorunEntry> list, ExecHistory h)
    {
        try
        {
            var t = Type.GetTypeFromProgID("Schedule.Service");
            if (t is null) return;
            dynamic svc = Activator.CreateInstance(t)!;
            svc.Connect();
            WalkTasks(svc.GetFolder("\\"), list, h, 0);
        }
        catch (Exception ex) { Log.Warn($"Autoruns tasks: {ex.Message}"); }
    }

    private static void WalkTasks(dynamic folder, List<AutorunEntry> list, ExecHistory h, int depth)
    {
        if (depth > 6) return;
        try
        {
            foreach (dynamic task in folder.GetTasks(1))   // 1 = incluir ocultas
            {
                try
                {
                    dynamic def = task.Definition;
                    bool atStart = false;
                    foreach (dynamic trig in def.Triggers) { int type = trig.Type; if (type is 8 or 9) atStart = true; }
                    if (!atStart) continue;
                    string exe = "", args = "";
                    foreach (dynamic a in def.Actions) { if ((int)a.Type == 0) { exe = Environment.ExpandEnvironmentVariables(((string)a.Path ?? "").Trim('"')); args = a.Arguments ?? ""; break; } }
                    if (exe.Length == 0) continue;
                    string path = task.Path;
                    list.Add(Make(h, (string)task.Name, (exe + " " + args).Trim(), exe, L.T("Tarea programada") + " " + path, "Tarea programada",
                                  machine: true, task: path, enabled: (bool)task.Enabled));
                }
                catch (Exception ex) { Log.Once("Autoruns: scheduled task", ex); }
            }
            foreach (dynamic sub in folder.GetFolders(0))
            {
                string p = sub.Path;
                if (p.Equals("\\Microsoft", StringComparison.OrdinalIgnoreCase)) continue;   // tareas de Windows
                WalkTasks(sub, list, h, depth + 1);
            }
        }
        catch (Exception ex) { Log.Once("Autoruns: task folder", ex); }
    }

    /// <summary>Sin valor o con el primer byte par = activado (02/06); impar (03/07) = desactivado.</summary>
    private static bool IsApproved(RegistryHive hive, string key, string value)
    {
        try
        {
            using var root = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64);
            using var k = root.OpenSubKey(key);
            return k?.GetValue(value) is not byte[] b || b.Length == 0 || (b[0] & 1) == 0;
        }
        catch (Exception ex) { Log.Once("Autoruns: approved state", ex); return true; }
    }

    /// <summary>Activa o desactiva. Devuelve null si salió bien o el motivo del error.</summary>
    public static string? SetEnabled(AutorunEntry e, bool enabled)
    {
        try
        {
            if (e.Kind == "Tarea programada")
            {
                var t = Type.GetTypeFromProgID("Schedule.Service");
                if (t is null) return "El Programador de tareas no está disponible.";
                dynamic svc = Activator.CreateInstance(t)!;
                svc.Connect();
                int cut = e.TaskPath.LastIndexOf('\\');
                dynamic folder = svc.GetFolder(cut <= 0 ? "\\" : e.TaskPath[..cut]);
                dynamic task = folder.GetTask(e.TaskPath[(cut + 1)..]);
                task.Enabled = enabled;
            }
            else
            {
                if (e.MachineWide && !CleanupService.IsAdmin())
                    return "Arranca para todos los usuarios: para cambiarlo, abrí SPECS OPTIMUS como administrador.";
                using var root = RegistryKey.OpenBaseKey(e.ApprovedHive, RegistryView.Registry64);
                using var k = root.CreateSubKey(e.ApprovedKey, writable: true);
                var data = new byte[12];
                data[0] = (byte)(enabled ? 2 : 3);
                if (!enabled) BitConverter.GetBytes(DateTime.UtcNow.ToFileTimeUtc()).CopyTo(data, 4);
                k.SetValue(e.ApprovedValue, data, RegistryValueKind.Binary);
            }
            e.Enabled = enabled;
            Log.Info($"Autorun '{e.Name}' {(enabled ? "enabled" : "disabled")}");
            return null;
        }
        catch (UnauthorizedAccessException) { return "Windows no dejó cambiarlo: abrí SPECS OPTIMUS como administrador."; }
        catch (Exception ex) when (ex.HResult == unchecked((int)0x80070005)) { return "Windows no dejó cambiarlo: abrí SPECS OPTIMUS como administrador."; }
        catch (Exception ex) { return ex.Message; }
    }

    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

    /// <summary>
    /// Borra una entrada de inicio automático (pensado para las que apuntan a un archivo que ya no existe).
    /// Antes guarda un respaldo en %APPDATA%\SPECS\respaldos: la clave Run exportada (.reg), el XML de la tarea
    /// o el acceso directo, que además va a la Papelera. Devuelve null si salió bien o el motivo del error.
    /// </summary>
    public static string? Delete(AutorunEntry e)
    {
        bool admin = CleanupService.IsAdmin();
        if (e.MachineWide && !admin)
            return e.Kind == "Tarea programada" ? "Windows no dejó cambiarlo: abrí SPECS OPTIMUS como administrador."
                                                : "Arranca para todos los usuarios: para cambiarlo, abrí SPECS OPTIMUS como administrador.";
        try
        {
            string dir = UninstallService.BackupDir;
            Directory.CreateDirectory(dir);
            string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
            string safe = string.Concat(e.Name.Where(ch => char.IsLetterOrDigit(ch) || ch is ' ' or '-' or '_')).Trim();
            if (safe.Length > 40) safe = safe[..40];
            if (safe.Length == 0) safe = "entrada";
            switch (e.Kind)
            {
                case "Registro":
                {
                    string hive = e.ApprovedHive == RegistryHive.LocalMachine ? "HKLM" : "HKCU";
                    string file = Path.Combine(dir, $"{stamp} inicio {safe}.reg");
                    UninstallService.RunReg($"export \"{hive}\\{RunKey}\" \"{file}\" /y /reg:{(e.RunView == RegistryView.Registry32 ? 32 : 64)}");
                    if (!File.Exists(file)) return "No se pudo guardar el respaldo: no se borró nada.";
                    using var root = RegistryKey.OpenBaseKey(e.ApprovedHive, e.RunView);
                    using var k = root.OpenSubKey(RunKey, writable: true);
                    k?.DeleteValue(e.ApprovedValue, false);
                    break;
                }
                case "Carpeta Inicio":
                {
                    if (e.SourceFile.Length == 0 || !File.Exists(e.SourceFile)) break;
                    try { File.Copy(e.SourceFile, Path.Combine(dir, $"{stamp} inicio {Path.GetFileName(e.SourceFile)}"), true); } catch (Exception ex) { Log.Warn($"Autorun delete: no se pudo copiar el respaldo: {Log.Cause(ex)}"); }
                    var r = RecycleService.Recycle(new[] { e.SourceFile });
                    if (r.NoFit.Count > 0) return "No entra en la Papelera: no se borró nada.";
                    if (r.Moved.Count != 1 && File.Exists(e.SourceFile))
                        return "Windows no dejó cambiarlo: abrí SPECS OPTIMUS como administrador.";
                    break;
                }
                case "Tarea programada":
                {
                    var t = Type.GetTypeFromProgID("Schedule.Service");
                    if (t is null) return "El Programador de tareas no está disponible.";
                    dynamic svc = Activator.CreateInstance(t)!;
                    svc.Connect();
                    int cut = e.TaskPath.LastIndexOf('\\');
                    dynamic folder = svc.GetFolder(cut <= 0 ? "\\" : e.TaskPath[..cut]);
                    string name = e.TaskPath[(cut + 1)..];
                    dynamic task = folder.GetTask(name);
                    File.WriteAllText(Path.Combine(dir, $"{stamp} inicio tarea {safe}.xml"), (string)task.Xml);
                    folder.DeleteTask(name, 0);
                    break;
                }
                default: return "No se pudo eliminar.";
            }
            // el estado «activado/desactivado» que guarda Windows para esa entrada ya no sirve
            if (e.Kind != "Tarea programada" && e.ApprovedKey.Length > 0)
                try
                {
                    using var root = RegistryKey.OpenBaseKey(e.ApprovedHive, RegistryView.Registry64);
                    using var k = root.OpenSubKey(e.ApprovedKey, writable: true);
                    k?.DeleteValue(e.ApprovedValue, false);
                }
                catch (Exception ex) { Log.Warn($"Autorun delete: quedó el estado en StartupApproved: {Log.Cause(ex)}"); }
            Log.Info($"Autorun '{e.Name}' deleted ({e.Kind})");
            return null;
        }
        catch (UnauthorizedAccessException) { return "Windows no dejó cambiarlo: abrí SPECS OPTIMUS como administrador."; }
        catch (Exception ex) when (ex.HResult == unchecked((int)0x80070005)) { return "Windows no dejó cambiarlo: abrí SPECS OPTIMUS como administrador."; }
        catch (Exception ex) { return ex.Message; }
    }

    public static string ExePath(string cmd)
    {
        cmd = Environment.ExpandEnvironmentVariables(cmd.Trim());
        if (cmd.StartsWith('"')) { int e = cmd.IndexOf('"', 1); return e > 0 ? cmd[1..e] : cmd.Trim('"'); }
        int i = cmd.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
        return i > 0 ? cmd[..(i + 4)] : cmd.Split(' ')[0];
    }

    public static string? ShortcutTarget(string lnk)
    {
        try
        {
            var t = Type.GetTypeFromProgID("WScript.Shell");
            if (t is null) return null;
            dynamic shell = Activator.CreateInstance(t)!;
            dynamic sc = shell.CreateShortcut(lnk);
            string target = sc.TargetPath;
            return string.IsNullOrEmpty(target) ? null : target;
        }
        catch { return null; }
    }

    public static void OpenFolder(string path)
    {
        try
        {
            var explorer = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
            if (File.Exists(path)) Process.Start(explorer, $"/select,\"{path}\"");
            else if (Directory.Exists(path)) Process.Start(explorer, $"\"{path}\"");
        }
        catch (Exception ex) { Log.Warn($"Open folder: {Log.Cause(ex)}"); }
    }
}
