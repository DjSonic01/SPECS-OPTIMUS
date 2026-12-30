using System.IO;

namespace Specs.Core;

/// <summary>Lightweight rolling file logger. Never throws.</summary>
public static class Log
{
    private static readonly object Gate = new();
    private static string? _path;
    private static DateTime _day;

    public static string LogPath
    {
        get
        {
            lock (Gate)
            {
                // un archivo por día (y por tramos de 5 MB); al cambiar se descartan los viejos
                var now = DateTime.Now;
                if (_path is null || _day != now.Date || TooBig(_path))
                {
                    _day = now.Date;
                    try
                    {
                        // NOT AppContext.BaseDirectory: in a single-file build with
                        // IncludeAllContentForSelfExtract that resolves to the throwaway
                        // %TEMP%\.net\ extraction folder, so the log would be unfindable.
                        var exeDir = Path.GetDirectoryName(Environment.ProcessPath);
                        if (string.IsNullOrEmpty(exeDir)) exeDir = AppContext.BaseDirectory;
                        // Versión instalada: Program Files no es escribible, se usa siempre %LOCALAPPDATA%\SPECS\logs.
                        var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SPECS", "logs");
                        // Portable exe may sit in a read-only location; fall back to %LOCALAPPDATA%.
                        try { Directory.CreateDirectory(dir); }
                        catch
                        {
                            dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SPECS", "logs");
                            Directory.CreateDirectory(dir);
                        }
                        _path = Choose(dir, now);
                    }
                    catch { _path = Path.Combine(Path.GetTempPath(), "specs.log"); }
                }
                return _path;
            }
        }
    }

    private static bool TooBig(string path)
    {
        try { var f = new FileInfo(path); return f.Exists && f.Length > LogRules.MaxFile; }
        catch { return false; }
    }

    /// <summary>Elige el archivo de hoy y borra los registros vencidos.</summary>
    private static string Choose(string dir, DateTime now)
    {
        var files = new List<(string name, long length)>();
        try { foreach (var f in new DirectoryInfo(dir).GetFiles("specs-*.log")) files.Add((f.Name, f.Length)); }
        catch { }
        foreach (var name in LogRules.ToDelete(files, now))
            try { File.Delete(Path.Combine(dir, name)); } catch { }
        return Path.Combine(dir, LogRules.FileName(now, LogRules.CurrentPart(files, now)));
    }

    public static void Info(string message) => WriteLine("INFO ", message);
    public static void Warn(string message) => WriteLine("WARN ", message);

    public static void Error(string message, Exception? ex = null)
        => WriteLine("ERROR", ex is null ? message : $"{message}: {ex}");

    private static void WriteLine(string level, string message)
    {
        try
        {
            lock (Gate)
                File.AppendAllText(LogPath, $"{DateTime.Now:HH:mm:ss.fff} [{level}] {message}{Environment.NewLine}");
        }
        catch { /* logging must never crash the app */ }
    }
}
