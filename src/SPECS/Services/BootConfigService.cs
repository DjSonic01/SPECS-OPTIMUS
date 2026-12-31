using System.Diagnostics;
using System.IO;
using Microsoft.Win32;
using Specs.Core;

namespace Specs.Services;

/// <summary>Arranque en modo seguro: bcdedit, marca en HKLM, tarea de limpieza y RunOnce. Requiere administrador.</summary>
public static class BootConfigService
{
    private const string Key = @"SOFTWARE\SPECS OPTIMUS";
    private const string ValueName = "SafeBootEntry";
    private const string RunOnceKey = @"Software\Microsoft\Windows\CurrentVersion\RunOnce";
    private const string RunOnceValue = "*SPECSOPTIMUS"; // el * hace que también corra en modo seguro

    // En la carpeta de instalación, que ya está protegida.
    private static string BackupPath => Path.Combine(AppContext.BaseDirectory, "arranque-respaldo.bcd");

    /// <summary>Entrada temporal pendiente de borrar, si la hay.</summary>
    public static string? PendingEntry
    {
        get
        {
            try { using var k = Registry.LocalMachine.OpenSubKey(Key); return k?.GetValue(ValueName) as string; }
            catch (Exception ex) { Log.Once("Modo seguro: entrada pendiente", ex); return null; }
        }
    }

    public static (bool Ok, string Error) Arm(bool network, bool openSpecs)
    {
        if (PowerActionService.TestMode)
        {
            Log.Info($"PRUEBA: armar modo seguro (red: {network}, abrir SPECS: {openSpecs})");
            return (true, "");
        }
        if (!CleanupService.IsAdmin()) return (false, "Para el modo seguro hace falta permiso de administrador.");
        try
        {
            if (PendingEntry is not null && !Disarm()) return (false, "Quedó una entrada anterior de modo seguro sin borrar.");
            File.Delete(BackupPath);
            var (ok, guid, error) = new SafeBoot(new Bcd(), BackupPath).Arm(network, id => TaskSchedulerHelper.CreateFromXml(
                TaskSchedulerHelper.CleanupTask, BootTasks.CleanupXml(id, Environment.SystemDirectory, TaskSchedulerHelper.CleanupTask)));
            if (!ok)
            {
                if (guid == "") // si no está vacío, se reintenta en el próximo inicio
                {
                    DeleteMark();
                    TaskSchedulerHelper.Delete(TaskSchedulerHelper.CleanupTask);
                }
                return (false, error);
            }
            if (openSpecs)
                using (var k = Registry.CurrentUser.CreateSubKey(RunOnceKey))
                    k.SetValue(RunOnceValue, $"\"{Environment.ProcessPath}\"");
            return (true, "");
        }
        catch (Exception ex)
        {
            Log.Error("Modo seguro", ex);
            Disarm();
            return (false, "No se pudo preparar el modo seguro.");
        }
    }

    /// <summary>Borra la entrada temporal, la secuencia, la tarea de limpieza y el RunOnce. True si no quedó nada.</summary>
    public static bool Disarm()
    {
        if (PowerActionService.TestMode) { Log.Info("PRUEBA: deshacer modo seguro"); return true; }
        try
        {
            using (var run = Registry.CurrentUser.OpenSubKey(RunOnceKey, writable: true)) run?.DeleteValue(RunOnceValue, false);
            var boot = new SafeBoot(new Bcd(), BackupPath);
            if (CleanupService.IsAdmin()) boot.RemoveOrphans();
            if (PendingEntry is not { } guid) return true;
            if (!boot.Disarm(guid)) return false;
            DeleteMark();
            TaskSchedulerHelper.Delete(TaskSchedulerHelper.CleanupTask);
            return true;
        }
        catch (Exception ex) { Log.Warn($"Modo seguro, deshacer: {ex.Message}"); return false; }
    }

    /// <summary>Limpieza en un arranque normal. Dentro del modo seguro nunca se borra la entrada en uso.</summary>
    public static bool Cleanup() => !SafeMode.Active && Disarm();

    public static bool IsPermanent() => !PowerActionService.TestMode && new SafeBoot(new Bcd(), BackupPath).IsPermanent();

    public static bool ClearPermanent()
    {
        if (PowerActionService.TestMode) { Log.Info("PRUEBA: quitar modo seguro permanente"); return true; }
        return new SafeBoot(new Bcd(), BackupPath).ClearPermanent();
    }

    private static void DeleteMark()
    {
        using var k = Registry.LocalMachine.OpenSubKey(Key, writable: true);
        k?.DeleteValue(ValueName, false);
    }

    private sealed class Bcd : IBcd
    {
        public (int Code, string Output) Run(string args)
        {
            var psi = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "bcdedit.exe"), args)
            {
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true,
            };
            using var p = Process.Start(psi) ?? throw new InvalidOperationException("bcdedit no arrancó.");
            var so = p.StandardOutput.ReadToEndAsync();
            var se = p.StandardError.ReadToEndAsync();
            if (!p.WaitForExit(20000)) { p.Kill(); throw new TimeoutException("bcdedit no respondió."); }
            string output = so.Result + se.Result;
            Log.Info($"bcdedit {args} → {p.ExitCode}");
            // La marca se escribe apenas se conoce el identificador, por si algo se corta después.
            if (p.ExitCode == 0 && args.StartsWith("/copy") && SafeBoot.ParseGuid(output) is { } guid)
                using (var k = Registry.LocalMachine.CreateSubKey(Key))
                    k.SetValue(ValueName, guid);
            return (p.ExitCode, output);
        }
    }
}
