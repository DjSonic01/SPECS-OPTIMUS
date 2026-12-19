namespace Specs.Core;

/// <summary>
/// Decodificación (sin acceso al sistema, para poder probarla) de los rastros de ejecución que guarda Windows:
/// BAM (Background Activity Moderator, Windows 10 1709+) y UserAssist (programas abiertos desde el Explorador).
/// </summary>
public static class ExecHistoryParser
{
    /// <summary>FILETIME (UTC) de 8 bytes desde un desplazamiento; null si no es una fecha razonable.</summary>
    public static DateTime? FileTime(byte[]? data, int offset)
    {
        if (data is null || data.Length < offset + 8) return null;
        long ft = BitConverter.ToInt64(data, offset);
        if (ft <= 0) return null;
        try
        {
            var d = DateTime.FromFileTimeUtc(ft);
            return d.Year is >= 2000 and <= 2100 ? d.ToLocalTime() : null;
        }
        catch { return null; }
    }

    /// <summary>BAM: los primeros 8 bytes del valor son la última ejecución.</summary>
    public static DateTime? BamTime(byte[]? data) => FileTime(data, 0);

    /// <summary>UserAssist (Windows 7 en adelante, 72 bytes): última ejecución en el desplazamiento 60.</summary>
    public static DateTime? UserAssistTime(byte[]? data) => data is { Length: >= 68 } ? FileTime(data, 60) : null;

    /// <summary>Los nombres de UserAssist están cifrados con ROT13.</summary>
    public static string Rot13(string s)
    {
        var c = s.ToCharArray();
        for (int i = 0; i < c.Length; i++)
        {
            char x = c[i];
            if (x is >= 'a' and <= 'z') c[i] = (char)('a' + (x - 'a' + 13) % 26);
            else if (x is >= 'A' and <= 'Z') c[i] = (char)('A' + (x - 'A' + 13) % 26);
        }
        return new string(c);
    }

    /// <summary>Carpetas conocidas que UserAssist usa como prefijo ({GUID}\ruta).</summary>
    private static readonly Dictionary<string, Environment.SpecialFolder> KnownFolders = new(StringComparer.OrdinalIgnoreCase)
    {
        ["{6D809377-6AF0-444B-8957-A3773F02200E}"] = Environment.SpecialFolder.ProgramFiles,
        ["{7C5A40EF-A0FB-4BFC-874A-C0F2E0B9FA8E}"] = Environment.SpecialFolder.ProgramFilesX86,
        ["{1AC14E77-02E7-4E5D-B744-2EB1AE5198B7}"] = Environment.SpecialFolder.System,
        ["{D65231B0-B2F1-4857-A4CE-A8E7C6EA7D27}"] = Environment.SpecialFolder.SystemX86,
        ["{F38BF404-1D43-42F2-9305-67DE0B28FC23}"] = Environment.SpecialFolder.Windows,
    };

    /// <summary>Convierte un nombre de UserAssist ya decodificado en una ruta normal, si se puede.</summary>
    public static string ResolveUserAssistPath(string decoded, Func<Environment.SpecialFolder, string>? folder = null)
    {
        folder ??= Environment.GetFolderPath;
        if (decoded.Length > 38 && decoded[0] == '{' && decoded[37] == '}' && KnownFolders.TryGetValue(decoded[..38], out var f))
        {
            var root = folder(f);
            if (!string.IsNullOrEmpty(root)) return root.TrimEnd('\\') + decoded[38..];
        }
        return decoded;
    }

    /// <summary>
    /// BAM guarda rutas de dispositivo («\Device\HarddiskVolume3\Program Files\…»). Se traducen a letras de unidad
    /// con el mapa unidad → dispositivo (de QueryDosDevice).
    /// </summary>
    public static string DevicePathToDos(string path, IReadOnlyDictionary<string, string> driveToDevice)
    {
        foreach (var (drive, device) in driveToDevice)
            if (device.Length > 0 && path.StartsWith(device + "\\", StringComparison.OrdinalIgnoreCase))
                return drive + path[device.Length..];
        return path;
    }

    /// <summary>Nombre de ejecutable de un archivo de Prefetch («CHROME.EXE-1A2B3C4D.pf» → «CHROME.EXE»).</summary>
    public static string? PrefetchExe(string fileName)
    {
        if (!fileName.EndsWith(".pf", StringComparison.OrdinalIgnoreCase)) return null;
        int dash = fileName.LastIndexOf('-');
        return dash > 0 ? fileName[..dash].ToUpperInvariant() : null;
    }
}
