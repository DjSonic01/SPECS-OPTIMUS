using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using Specs.Core;

namespace Specs.Services;

/// <summary>
/// El instalador, que es administrador, termina una actualización llamando a «--abrir-tras-actualizar código». El programa
/// se vuelve a abrir con los mismos permisos que tenía: elevado solo con «--elevado».
/// </summary>
internal static class UpdateRelaunch
{
    private const string RelaunchArg = "--abrir-tras-actualizar";
    public const string UpdatedArg = "--actualizado";

    public static bool Active { get; private set; }

    /// <summary>El código del instalador que llega con «--actualizado»; 0 si no hay.</summary>
    public static int CodeFrom(string[] args)
    {
        int i = Array.IndexOf(args, UpdatedArg);
        return i >= 0 && i + 1 < args.Length && int.TryParse(args[i + 1], out var code) ? code : 0;
    }

    public static bool TryRun(Application app, string[] args)
    {
        if (args.Length < 2 || args[0] != RelaunchArg) return false;
        Active = true;
        AppSettings.ReadOnly = true;
        app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
        int result = 1;
        try
        {
            if (int.TryParse(args[1], out var code) && code >= 0)
                result = Open(code, args.Contains("--elevado")) ? 0 : 1;
        }
        catch (Exception ex) { Log.Error("Update relaunch", ex); }
        app.Shutdown(result);
        return true;
    }

    private static bool Open(int code, bool elevated)
    {
        var exe = Environment.ProcessPath!;
        // Con «--elevado», o si este proceso no es administrador, no hay permisos que quitar.
        if (elevated || !CleanupService.IsAdmin()) return Direct(exe, code);
        if (OpenAsShellUser(exe, code)) return true;
#if PRUEBAS
        return Direct(exe, code);
#else
        Log.Warn("Update relaunch: no se pudo abrir como el usuario; no se abre nada.");   // nunca elevado lo que no lo estaba
        return false;
#endif
    }

    private static bool Direct(string exe, int code)
    {
        using var p = Process.Start(new ProcessStartInfo(exe, $"{UpdatedArg} {code}") { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(exe)! });
        return p is not null;
    }

    /// <summary>Abre con el token del escritorio (el Explorador): el usuario de la sesión, sin permisos de administrador.</summary>
    private static bool OpenAsShellUser(string exe, int code)
    {
        IntPtr process = IntPtr.Zero, token = IntPtr.Zero, copy = IntPtr.Zero;
        try
        {
            var shell = GetShellWindow();
            if (shell == IntPtr.Zero) return false;
            GetWindowThreadProcessId(shell, out int pid);
            process = OpenProcess(0x1000 /* consulta limitada */, false, pid);
            // TOKEN_DUPLICATE para copiarlo; la copia, lo que pide CreateProcessWithTokenW.
            if (process == IntPtr.Zero || !OpenProcessToken(process, 0x0002, out token)) return false;
            if (!DuplicateTokenEx(token, 0x018B, IntPtr.Zero, 2 /* suplantación */, 1 /* principal */, out copy)) return false;
            var start = new StartupInfo { Size = Marshal.SizeOf<StartupInfo>() };
            var command = new System.Text.StringBuilder($"\"{exe}\" {UpdatedArg} {code}");
            if (!CreateProcessWithTokenW(copy, 0, exe, command, 0, IntPtr.Zero, Path.GetDirectoryName(exe), ref start, out var created))
            {
                Log.Warn($"Update relaunch: CreateProcessWithTokenW {Marshal.GetLastWin32Error()}");
                return false;
            }
            CloseHandle(created.Process);
            CloseHandle(created.Thread);
            return true;
        }
        finally
        {
            foreach (var h in new[] { copy, token, process }) if (h != IntPtr.Zero) CloseHandle(h);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct StartupInfo
    {
        public int Size;
        public IntPtr Reserved, Desktop, Title;
        public int X, Y, XSize, YSize, XChars, YChars, Fill, Flags;
        public short Show, Reserved2Size;
        public IntPtr Reserved2, StdIn, StdOut, StdErr;
    }
    [StructLayout(LayoutKind.Sequential)] private struct ProcessInfo { public IntPtr Process, Thread; public int ProcessId, ThreadId; }

    [DllImport("user32.dll")] private static extern IntPtr GetShellWindow();
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out int pid);
    [DllImport("kernel32.dll")] private static extern IntPtr OpenProcess(int access, bool inherit, int pid);
    [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr handle);
    [DllImport("advapi32.dll")] private static extern bool OpenProcessToken(IntPtr process, int access, out IntPtr token);
    [DllImport("advapi32.dll")] private static extern bool DuplicateTokenEx(IntPtr token, int access, IntPtr attributes, int level, int type, out IntPtr copy);
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool CreateProcessWithTokenW(IntPtr token, int logonFlags, string app, System.Text.StringBuilder command, int flags,
        IntPtr environment, string? directory, ref StartupInfo startup, out ProcessInfo info);
}
