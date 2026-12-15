using System.IO;

namespace Specs.Core;

/// <summary>Lightweight rolling file logger. Never throws.</summary>
public static class Log
{
    private static readonly object Gate = new();
    private static string? _path;

    public static string LogPath
    {
        get
        {
            if (_path is null)
            {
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
                    _path = Path.Combine(dir, $"specs-{DateTime.Now:yyyyMMdd}.log");
                }
                catch { _path = Path.Combine(Path.GetTempPath(), "specs.log"); }
            }
            return _path;
        }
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
