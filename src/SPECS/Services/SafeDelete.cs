using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Specs.Services;

/// <summary>
/// Borrado para la limpieza, que suele correr con permisos de administrador. Otro programa podría cambiar una carpeta
/// por un enlace entre que se arma la lista y se borra; por eso el archivo se abre sin seguir enlaces, se mira dónde
/// está de verdad y se borra ese mismo, no lo que haya después en esa ruta.
/// </summary>
internal static class SafeDelete
{
    /// <summary>Ubicación verdadera de una carpeta, o null si Windows no la informa (algunas unidades virtuales).</summary>
    public static string? Real(string dir)
    {
        if (!OperatingSystem.IsWindows()) return null;
        using var h = CreateFileW(Long(dir), ReadAttributes, ShareAll, IntPtr.Zero, OpenExisting, BackupSemantics, IntPtr.Zero);
        return h.IsInvalid ? null : FinalPath(h);
    }

    /// <summary>Borra un archivo o una carpeta vacía. Falla si no está dentro de <paramref name="realRoot"/>.</summary>
    public static void Delete(string path, string? realRoot, bool directory = false)
    {
        if (realRoot is null)
        {
            if (directory) { Directory.Delete(path); return; }
            var info = new FileInfo(path);
            if (info.IsReadOnly) info.IsReadOnly = false;
            info.Delete();
            return;
        }
        using var h = CreateFileW(Long(path), DeleteAccess | ReadAttributes | WriteAttributes, ShareAll, IntPtr.Zero, OpenExisting, BackupSemantics | OpenReparsePoint, IntPtr.Zero);
        if (h.IsInvalid) throw new Win32Exception();
        if (FinalPath(h) is not { } real || !real.StartsWith(realRoot.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase))
            throw new IOException("La ubicación cambió.");
        uint flags = 0x1 | 0x2 | 0x10;   // borrar, liberar el nombre en el momento, aunque sea de solo lectura
        if (SetFileInformationByHandle(h, 21, ref flags, 4)) return;
        if (Marshal.GetLastWin32Error() is not (1 or 50 or 87)) throw new Win32Exception();
        // sistemas de archivos sin el borrado nuevo (FAT, exFAT)
        if (!directory)
        {
            var normal = new BasicInfo { Attributes = 0x80 };   // las fechas en cero no se cambian
            SetFileInformationByHandle(h, 0, ref normal, (uint)Marshal.SizeOf<BasicInfo>());
        }
        uint yes = 1;
        if (!SetFileInformationByHandle(h, 4, ref yes, 1)) throw new Win32Exception();
    }

    private static string Long(string path) => path.StartsWith(@"\\", StringComparison.Ordinal) ? path : @"\\?\"
        // tal cual: normalizarla le quitaría el punto o el espacio final a un nombre que los tiene, y sería otro archivo
        + (Path.IsPathFullyQualified(path) && !path.Contains('/') ? path : Path.GetFullPath(path));

    private static string? FinalPath(SafeFileHandle h)
    {
        var buffer = new char[1024];
        uint n = GetFinalPathNameByHandleW(h, buffer, (uint)buffer.Length, 0);
        if (n >= buffer.Length)
        {
            buffer = new char[n + 1];
            n = GetFinalPathNameByHandleW(h, buffer, (uint)buffer.Length, 0);
        }
        if (n == 0 || n >= buffer.Length) return null;
        var s = new string(buffer, 0, (int)n);
        return s.StartsWith(@"\\?\UNC\", StringComparison.Ordinal) ? @"\\" + s[8..] : s.StartsWith(@"\\?\", StringComparison.Ordinal) ? s[4..] : s;
    }

    private const uint DeleteAccess = 0x10000, ReadAttributes = 0x80, WriteAttributes = 0x100, ShareAll = 7, OpenExisting = 3, BackupSemantics = 0x02000000, OpenReparsePoint = 0x00200000;

    [StructLayout(LayoutKind.Sequential)]
    private struct BasicInfo { public long Created, Accessed, Written, Changed; public uint Attributes; }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeFileHandle CreateFileW(string name, uint access, uint share, IntPtr security, uint disposition, uint flags, IntPtr template);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern uint GetFinalPathNameByHandleW(SafeFileHandle file, [Out] char[] path, uint size, uint flags);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool SetFileInformationByHandle(SafeFileHandle file, int kind, ref uint info, uint size);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool SetFileInformationByHandle(SafeFileHandle file, int kind, ref BasicInfo info, uint size);
}
