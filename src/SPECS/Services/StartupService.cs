using System.Diagnostics;
using System.IO;
using System.Security;
using Microsoft.Win32;
using Specs.Core;

namespace Specs.Services;

/// <summary>
/// Inicio automático con Windows.
/// Método principal: una tarea del Programador de tareas que se ejecuta al iniciar sesión (como hacen HWiNFO o
/// Mem Reduct). Si SPECS se está ejecutando como administrador, la tarea se crea «con los privilegios más altos»:
/// así arranca con permisos de administrador y sin la ventana de confirmación (UAC), que es justamente lo que
/// impide que un programa elevado arranque desde la clave Run del registro.
/// Respaldo: la clave Run del usuario.
/// </summary>
public static class StartupService
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ApprovedKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
    private const string ValueName = "SPECS-DjSonic";
    private const string TaskName = "SPECS - Edicion Dj Sonic";
    public const string StartupArg = "--inicio-windows";

    private static string? Exe => Environment.ProcessPath;

    public static bool TaskExists => RunSchtasks($"/Query /TN \"{TaskName}\"", out _) == 0;

    public static bool RunValueExists
    {
        get
        {
            try { using var k = Registry.CurrentUser.OpenSubKey(RunKey); return k?.GetValue(ValueName) is string; }
            catch { return false; }
        }
    }

    public static bool IsEnabled => TaskExists || RunValueExists;

    /// <summary>Descripción del método configurado (para mostrar en Configuración).</summary>
    public static string Describe()
    {
        if (TaskExists)
        {
            RunSchtasks($"/Query /TN \"{TaskName}\" /XML", out var xml);
            bool high = xml.Contains("HighestAvailable", StringComparison.OrdinalIgnoreCase);
            return high ? "Activo · Programador de tareas, con permisos de administrador (sin confirmación UAC)"
                        : "Activo · Programador de tareas (usuario estándar). Para arrancar con permisos de administrador, activalo con SPECS abierto como administrador.";
        }
        if (RunValueExists) return "Activo · clave Run del registro" + (IsApprovedDisabled() ? " — ¡Windows lo tiene deshabilitado en Aplicaciones de arranque!" : "");
        return "Desactivado";
    }

    /// <summary>Activa o desactiva el inicio automático. Devuelve un mensaje para el usuario.</summary>
    public static string Set(bool enabled)
    {
        var exe = Exe;
        if (string.IsNullOrEmpty(exe)) return "No se pudo determinar la ubicación de SPECS.";

        if (!enabled)
        {
            string msg = "Inicio automático desactivado.";
            if (TaskExists && RunSchtasks($"/Delete /TN \"{TaskName}\" /F", out var err) != 0)
            {
                Log.Warn($"Startup task delete: {err}");
                msg = "No se pudo quitar la tarea de inicio (fue creada como administrador). Abrí SPECS como administrador y volvé a desactivarlo.";
            }
            DeleteRunValue();
            return msg;
        }

        bool admin = CleanupService.IsAdmin();
        string user = System.Security.Principal.WindowsIdentity.GetCurrent().Name;
        if (CreateTask(exe, user, admin))
        {
            DeleteRunValue();   // evita doble arranque
            Log.Info($"Startup task created (highest: {admin}).");
            return admin ? "Listo: SPECS arrancará con Windows con permisos de administrador."
                         : "Listo: SPECS arrancará con Windows.";
        }

        // Respaldo: clave Run
        try
        {
            using var k = Registry.CurrentUser.OpenSubKey(RunKey, writable: true) ?? Registry.CurrentUser.CreateSubKey(RunKey);
            k.SetValue(ValueName, $"\"{exe}\" {StartupArg}");
            EnableApproved();
            Log.Info("Startup Run value created.");
            return "Listo: SPECS arrancará con Windows (clave Run del registro).";
        }
        catch (Exception ex)
        {
            Log.Warn($"Startup Run value: {ex.Message}");
            return $"No se pudo activar el inicio automático: {ex.Message}";
        }
    }

    /// <summary>Si el inicio está activo pero apunta a otra ubicación (p. ej. tras reinstalar), lo actualiza.</summary>
    public static void RepairIfNeeded()
    {
        try
        {
            var exe = Exe;
            if (string.IsNullOrEmpty(exe)) return;
            if (TaskExists)
            {
                RunSchtasks($"/Query /TN \"{TaskName}\" /XML", out var xml);
                if (!xml.Contains(SecurityElement.Escape(exe), StringComparison.OrdinalIgnoreCase))
                    Set(true);
            }
            else if (RunValueExists && CleanupService.IsAdmin())
            {
                // Se activó desde el instalador (clave Run): con permisos de administrador pasamos a la tarea programada,
                // que arranca SPECS con los mismos permisos (necesarios para el contador de FPS y los sensores).
                Set(true);
            }
            else if (RunValueExists)
            {
                using var k = Registry.CurrentUser.OpenSubKey(RunKey, writable: true);
                if (k?.GetValue(ValueName) is string v && !v.Contains(exe, StringComparison.OrdinalIgnoreCase))
                    k.SetValue(ValueName, $"\"{exe}\" {StartupArg}");
            }
        }
        catch (Exception ex) { Log.Warn($"Startup repair: {ex.Message}"); }
    }

    // ---------------- Programador de tareas ----------------

    private static bool CreateTask(string exe, string user, bool highest)
    {
        string xml = $@"<?xml version=""1.0"" encoding=""UTF-16""?>
<Task version=""1.2"" xmlns=""http://schemas.microsoft.com/windows/2004/02/mit/task"">
  <RegistrationInfo>
    <Author>SPECS - Edición Dj Sonic</Author>
    <Description>Inicia SPECS (diagnóstico del sistema) al iniciar sesión en Windows.</Description>
  </RegistrationInfo>
  <Triggers>
    <LogonTrigger>
      <Enabled>true</Enabled>
      <UserId>{SecurityElement.Escape(user)}</UserId>
      <Delay>PT8S</Delay>
    </LogonTrigger>
  </Triggers>
  <Principals>
    <Principal id=""Author"">
      <UserId>{SecurityElement.Escape(user)}</UserId>
      <LogonType>InteractiveToken</LogonType>
      <RunLevel>{(highest ? "HighestAvailable" : "LeastPrivilege")}</RunLevel>
    </Principal>
  </Principals>
  <Settings>
    <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
    <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
    <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
    <AllowHardTerminate>true</AllowHardTerminate>
    <StartWhenAvailable>true</StartWhenAvailable>
    <RunOnlyIfNetworkAvailable>false</RunOnlyIfNetworkAvailable>
    <IdleSettings><StopOnIdleEnd>false</StopOnIdleEnd><RestartOnIdle>false</RestartOnIdle></IdleSettings>
    <AllowStartOnDemand>true</AllowStartOnDemand>
    <Enabled>true</Enabled>
    <Hidden>false</Hidden>
    <RunOnlyIfIdle>false</RunOnlyIfIdle>
    <WakeToRun>false</WakeToRun>
    <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>
    <Priority>7</Priority>
  </Settings>
  <Actions Context=""Author"">
    <Exec>
      <Command>{SecurityElement.Escape(exe)}</Command>
      <Arguments>{StartupArg}</Arguments>
      <WorkingDirectory>{SecurityElement.Escape(Path.GetDirectoryName(exe) ?? "")}</WorkingDirectory>
    </Exec>
  </Actions>
</Task>";
        string tmp = Path.Combine(Path.GetTempPath(), $"specs-startup-{Guid.NewGuid():N}.xml");
        try
        {
            File.WriteAllText(tmp, xml, System.Text.Encoding.Unicode);
            int code = RunSchtasks($"/Create /TN \"{TaskName}\" /XML \"{tmp}\" /F", out var output);
            if (code != 0) Log.Warn($"Startup task create failed ({code}): {output}");
            return code == 0;
        }
        catch (Exception ex) { Log.Warn($"Startup task: {ex.Message}"); return false; }
        finally { try { File.Delete(tmp); } catch { } }
    }

    private static int RunSchtasks(string args, out string output)
    {
        output = "";
        try
        {
            var psi = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "schtasks.exe"), args)
            {
                UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardOutput = true, RedirectStandardError = true,
            };
            using var p = Process.Start(psi);
            if (p is null) return -1;
            var so = p.StandardOutput.ReadToEndAsync();
            var se = p.StandardError.ReadToEndAsync();
            if (!p.WaitForExit(15000)) { try { p.Kill(); } catch { } return -1; }
            output = so.Result + se.Result;
            return p.ExitCode;
        }
        catch (Exception ex) { output = ex.Message; return -1; }
    }

    // ---------------- clave Run ----------------

    private static void DeleteRunValue()
    {
        try
        {
            using var k = Registry.CurrentUser.OpenSubKey(RunKey, writable: true);
            k?.DeleteValue(ValueName, throwOnMissingValue: false);
        }
        catch { }
    }

    /// <summary>Windows guarda en StartupApproved si el usuario deshabilitó una app de inicio (primer byte 3).</summary>
    private static bool IsApprovedDisabled()
    {
        try
        {
            using var k = Registry.CurrentUser.OpenSubKey(ApprovedKey);
            return k?.GetValue(ValueName) is byte[] b && b.Length > 0 && (b[0] & 1) == 1;
        }
        catch { return false; }
    }

    private static void EnableApproved()
    {
        try
        {
            using var k = Registry.CurrentUser.CreateSubKey(ApprovedKey);
            k.SetValue(ValueName, new byte[] { 2, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }, RegistryValueKind.Binary);
        }
        catch { }
    }
}
