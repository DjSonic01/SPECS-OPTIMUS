using System.IO;
using System.Text.Json;
using Specs.Core;

namespace Specs.Services;

/// <summary>Una partida registrada por el contador de FPS.</summary>
public sealed class FpsSession
{
    public string Game { get; set; } = "";
    public string Api { get; set; } = "";
    public DateTime Start { get; set; }
    public double DurationSec { get; set; }
    public double AvgFps { get; set; }
    public double Low1 { get; set; }
    public double MinFps { get; set; }
    public double MaxFps { get; set; }
    public List<float> Samples { get; set; } = new();   // FPS por segundo (reducido a 600 puntos como máximo)

    public string DateText => Start.ToString("dd/MM/yyyy HH:mm");
    public string DurationText => DurationSec >= 3600 ? $"{DurationSec / 3600:0} h {DurationSec % 3600 / 60:00} min" : $"{DurationSec / 60:0} min";
    public string Summary => L.F("Promedio {0:0} FPS · 1 % bajo {1:0} · mín. {2:0} · máx. {3:0}", AvgFps, Low1, MinFps, MaxFps);
}

/// <summary>Historial de partidas (%APPDATA%\SPECS\fps-sessions.json, últimas 100).</summary>
public static class FpsSessionStore
{
    private static readonly string FilePath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SPECS", "fps-sessions.json");
    private static List<FpsSession>? _items;
    private static readonly object Gate = new();
    public static event Action? Changed;

    public static List<FpsSession> Items
    {
        get
        {
            lock (Gate)
            {
                if (_items is not null) return _items;
                try { _items = File.Exists(FilePath) ? JsonSerializer.Deserialize<List<FpsSession>>(File.ReadAllText(FilePath)) ?? new() : new(); }
                catch (Exception ex) { Log.Warn($"FPS sessions load: {ex.Message}"); _items = new(); }
                return _items;
            }
        }
    }

    public static void Add(FpsSession s)
    {
        lock (Gate)
        {
            Items.Add(s);
            if (Items.Count > 100) Items.RemoveRange(0, Items.Count - 100);
            Save();
        }
        Changed?.Invoke();
    }

    public static void Clear() { lock (Gate) { Items.Clear(); Save(); } Changed?.Invoke(); }

    public static FpsSession? PreviousOf(FpsSession s) =>
        Items.Where(x => x != s && x.Game.Equals(s.Game, StringComparison.OrdinalIgnoreCase) && x.Start < s.Start).OrderByDescending(x => x.Start).FirstOrDefault();

    private static void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(Items));
        }
        catch (Exception ex) { Log.Warn($"FPS sessions save: {ex.Message}"); }
    }
}
