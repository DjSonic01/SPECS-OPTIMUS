using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using Specs.Core;

namespace Specs.Services;

/// <summary>Única forma de abrir páginas, carpetas y archivos del usuario en otro programa.</summary>
public static class Links
{
    [DllImport("user32.dll")] private static extern IntPtr GetShellWindow();

    /// <summary>Con permisos de administrador, por el Explorador: así el navegador (o el programa que lo abra) no los hereda.</summary>
    public static void Open(string target)
    {
        try
        {
            if (CleanupService.IsAdmin() && GetShellWindow() != IntPtr.Zero && !target.Contains('"'))
                Process.Start(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"), $"\"{target}\"").Dispose();
            else Process.Start(new ProcessStartInfo(target) { UseShellExecute = true })?.Dispose();
        }
        catch (Exception ex) { Log.Warn($"Open {(target.StartsWith("https://", StringComparison.Ordinal) ? new Uri(target).Host : "local")}: {ex.Message}"); }
    }
}
