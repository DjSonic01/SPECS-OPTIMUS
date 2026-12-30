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
    /// <summary>Está en Windows, en una carpeta de programas o de sus datos: no viene marcado.</summary>
    public bool Protected { get; init; }
    public string NoteText => Protected ? L.T("Carpeta de programas") : "";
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

    /// <summary>Qué archivo físico hay detrás de una ruta (volumen e índice). Se reemplaza en las pruebas.</summary>
    public static Func<string, (ulong volume, ulong index)?> Identity = WindowsIdentity;

    private static IReadOnlyList<string> ProtectedRoots() => new[]
    {
        Environment.GetFolderPath(Environment.SpecialFolder.Windows), Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
        Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        AppContext.BaseDirectory.TrimEnd('\\'),
    };

    /// <summary>¿Está en una carpeta de programas o del sistema? Se reemplaza en las pruebas.</summary>
    public static Func<string, bool> IsProtectedPath = path => CleanRules.IsSensitive(path, ProtectedRoots());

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
            list.Add(new FoundFile { Path = f.FullName, Size = len, Modified = SafeTime(f), Protected = IsProtectedPath(f.FullName) });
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
            // dos enlaces duros son el mismo archivo: se lista una sola ruta (si alguna es de programas, esa)
            var physical = new Dictionary<(ulong, ulong), FileInfo>();
            var unique = new List<FileInfo>();
            foreach (var f in files.OrderByDescending(f => IsProtectedPath(f.FullName)).ThenBy(f => f.FullName.Length))
                if (Identity(f.FullName) is not { } id || physical.TryAdd(id, f)) unique.Add(f);
            if (unique.Count < 2) continue;
            // 1) huella rápida (principio y final) 2) SHA-256 completo sólo si coincide
            foreach (var quick in unique.GroupBy(f => QuickHash(f.FullName, size)).Where(g => g.Key is not null && g.Count() > 1))
                foreach (var full in quick.GroupBy(f => FullHash(f.FullName, ct)).Where(g => g.Key is not null && g.Count() > 1))
                {
                    group++;
                    bool first = true;
                    foreach (var f in full.OrderBy(f => f.FullName.Length))
                    {
                        bool keep = IsProtectedPath(f.FullName);
                        result.Add(new FoundFile { Path = f.FullName, Size = size, Group = group, IsFirstOfGroup = first, Modified = SafeTime(f), Protected = keep, IsChecked = !first && !keep });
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

    // ---------- enlaces duros ----------
    [StructLayout(LayoutKind.Sequential)]
    private struct BY_HANDLE_FILE_INFORMATION
    {
        public uint Attributes;
        public uint CreationLow, CreationHigh, AccessLow, AccessHigh, WriteLow, WriteHigh;
        public uint VolumeSerialNumber, SizeHigh, SizeLow, NumberOfLinks, IndexHigh, IndexLow;
    }
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetFileInformationByHandle(Microsoft.Win32.SafeHandles.SafeFileHandle file, out BY_HANDLE_FILE_INFORMATION info);

    private static (ulong, ulong)? WindowsIdentity(string path)
    {
        try
        {
            using var h = File.OpenHandle(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            if (!GetFileInformationByHandle(h, out var i)) return null;
            ulong index = ((ulong)i.IndexHigh << 32) | i.IndexLow;
            return index == 0 ? null : (i.VolumeSerialNumber, index);
        }
        catch { return null; }
    }
}
