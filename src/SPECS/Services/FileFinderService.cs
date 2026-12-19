using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using Specs.Core;
using Specs.Models;

namespace Specs.Services;

/// <summary>Archivo encontrado por el buscador de archivos grandes o duplicados.</summary>
public sealed class FoundFile : ObservableObject
{
    private bool _checked;
    public string Path { get; init; } = "";
    public long Size { get; init; }
    public int Group { get; init; }              // duplicados: número de grupo (0 = sin grupo)
    public bool IsFirstOfGroup { get; init; }
    public DateTime Modified { get; init; }
    public string Name => System.IO.Path.GetFileName(Path);
    public string Folder => System.IO.Path.GetDirectoryName(Path) ?? "";
    public string SizeText => Format.Bytes((ulong)Size);
    public string ModifiedText => Modified.ToString("dd/MM/yyyy");
    public string GroupText => Group > 0 ? L.F("Grupo {0}", Group) : "";
    public bool IsChecked { get => _checked; set => Set(ref _checked, value); }
}

/// <summary>
/// Busca archivos grandes y archivos duplicados (mismo tamaño y mismo contenido, comparado con SHA-256).
/// Nunca borra nada por su cuenta: lo elegido por el usuario va a la Papelera de reciclaje.
/// </summary>
public static class FileFinderService
{
    private static readonly EnumerationOptions Enum = new()
    {
        RecurseSubdirectories = true, IgnoreInaccessible = true, ReturnSpecialDirectories = false,
        AttributesToSkip = FileAttributes.System | FileAttributes.ReparsePoint | FileAttributes.Offline,
    };

    public static List<FoundFile> Largest(string root, long minBytes, int max, IProgress<string>? progress, CancellationToken ct)
    {
        var top = new PriorityQueue<FileInfo, long>();
        long seen = 0;
        foreach (var f in new DirectoryInfo(root).EnumerateFiles("*", Enum))
        {
            ct.ThrowIfCancellationRequested();
            if (++seen % 2000 == 0) progress?.Report(L.F("Revisados {0:N0} archivos…", seen));
            long len;
            try { len = f.Length; } catch { continue; }
            if (len < minBytes) continue;
            top.Enqueue(f, len);
            if (top.Count > max) top.Dequeue();
        }
        progress?.Report(L.F("Revisados {0:N0} archivos.", seen));
        var list = new List<FoundFile>();
        while (top.TryDequeue(out var f, out var len))
            list.Add(new FoundFile { Path = f.FullName, Size = len, Modified = SafeTime(f) });
        list.Reverse();
        return list;
    }

    public static List<FoundFile> Duplicates(string root, long minBytes, IProgress<string>? progress, CancellationToken ct)
    {
        var bySize = new Dictionary<long, List<FileInfo>>();
        long seen = 0;
        foreach (var f in new DirectoryInfo(root).EnumerateFiles("*", Enum))
        {
            ct.ThrowIfCancellationRequested();
            if (++seen % 2000 == 0) progress?.Report(L.F("Revisados {0:N0} archivos…", seen));
            long len;
            try { len = f.Length; } catch { continue; }
            if (len < minBytes) continue;
            if (!bySize.TryGetValue(len, out var l)) bySize[len] = l = new List<FileInfo>();
            l.Add(f);
        }
        var candidates = bySize.Where(kv => kv.Value.Count > 1).ToList();
        var result = new List<FoundFile>();
        int group = 0, done = 0;
        foreach (var (size, files) in candidates.OrderByDescending(kv => kv.Key))
        {
            ct.ThrowIfCancellationRequested();
            progress?.Report(L.F("Comparando contenido… {0:N0} de {1:N0} grupos", ++done, candidates.Count));
            // 1) huella rápida (principio y final) 2) SHA-256 completo sólo si coincide
            foreach (var quick in files.GroupBy(f => QuickHash(f.FullName, size)).Where(g => g.Key is not null && g.Count() > 1))
                foreach (var full in quick.GroupBy(f => FullHash(f.FullName, ct)).Where(g => g.Key is not null && g.Count() > 1))
                {
                    group++;
                    bool first = true;
                    foreach (var f in full.OrderBy(f => f.FullName.Length))
                    {
                        result.Add(new FoundFile { Path = f.FullName, Size = size, Group = group, IsFirstOfGroup = first, Modified = SafeTime(f), IsChecked = !first });
                        first = false;
                    }
                }
        }
        progress?.Report(L.F("Revisados {0:N0} archivos: {1:N0} grupos de duplicados.", seen, group));
        return result;
    }

    private static DateTime SafeTime(FileInfo f) { try { return f.LastWriteTime; } catch { return default; } }

    private static string? QuickHash(string path, long size)
    {
        try
        {
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            var buf = new byte[Math.Min(65536, size) * (size > 131072 ? 2 : 1)];
            int n = fs.Read(buf, 0, (int)Math.Min(65536, size));
            if (size > 131072) { fs.Seek(-65536, SeekOrigin.End); n += fs.Read(buf, n, 65536); }
            return Convert.ToHexString(SHA256.HashData(buf.AsSpan(0, n)));
        }
        catch { return null; }
    }

    private static string? FullHash(string path, CancellationToken ct)
    {
        try
        {
            ct.ThrowIfCancellationRequested();
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1 << 20);
            return Convert.ToHexString(SHA256.HashData(fs));
        }
        catch (OperationCanceledException) { throw; }
        catch { return null; }
    }

    // ---------- Papelera de reciclaje ----------
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct SHFILEOPSTRUCT
    {
        public IntPtr hwnd; public uint wFunc;
        [MarshalAs(UnmanagedType.LPWStr)] public string pFrom;
        [MarshalAs(UnmanagedType.LPWStr)] public string? pTo;
        public ushort fFlags; public int fAnyOperationsAborted; public IntPtr hNameMappings;
        [MarshalAs(UnmanagedType.LPWStr)] public string? lpszProgressTitle;
    }
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] private static extern int SHFileOperation(ref SHFILEOPSTRUCT op);
    private const uint FO_DELETE = 3;
    private const ushort FOF_SILENT = 0x4, FOF_NOCONFIRMATION = 0x10, FOF_ALLOWUNDO = 0x40, FOF_NOERRORUI = 0x400;

    /// <summary>Envía los archivos a la Papelera (se pueden recuperar). Devuelve cuántos se movieron.</summary>
    public static int Recycle(IEnumerable<string> paths)
    {
        int ok = 0;
        foreach (var p in paths)
        {
            var op = new SHFILEOPSTRUCT { wFunc = FO_DELETE, pFrom = p + "\0\0", fFlags = FOF_ALLOWUNDO | FOF_NOCONFIRMATION | FOF_SILENT | FOF_NOERRORUI };
            if (SHFileOperation(ref op) == 0 && op.fAnyOperationsAborted == 0 && !File.Exists(p) && !Directory.Exists(p)) ok++;
            else Log.Warn($"Recycle failed: {p}");
        }
        return ok;
    }
}
