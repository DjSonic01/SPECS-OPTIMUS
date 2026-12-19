using System.IO;
using System.Text.Json;
using Specs.Core;

namespace Specs.Services;

/// <summary>Resultado guardado de una prueba de rendimiento.</summary>
public sealed class BenchRecord
{
    public DateTime Date { get; set; }
    public string Kind { get; set; } = "";          // CPU, RAM, Disco
    public string Target { get; set; } = "";        // unidad (disco)
    public string Summary { get; set; } = "";
    public double Main { get; set; }                // valor principal para comparar (más alto = mejor)
    public string MainLabel { get; set; } = "";
}

/// <summary>Historial de pruebas de rendimiento (%APPDATA%\SPECS\benchmarks.json, últimas 200).</summary>
public static class BenchmarkHistory
{
    private static readonly string FilePath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SPECS", "benchmarks.json");
    private static List<BenchRecord>? _items;

    public static List<BenchRecord> Items
    {
        get
        {
            if (_items is not null) return _items;
            try { _items = File.Exists(FilePath) ? JsonSerializer.Deserialize<List<BenchRecord>>(File.ReadAllText(FilePath)) ?? new() : new(); }
            catch (Exception ex) { Log.Warn($"Bench history load: {ex.Message}"); _items = new(); }
            return _items;
        }
    }

    public static void Add(BenchRecord r)
    {
        Items.Add(r);
        if (Items.Count > 200) Items.RemoveRange(0, Items.Count - 200);
        Save();
    }

    public static void Clear() { Items.Clear(); Save(); }

    private static void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(Items, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception ex) { Log.Warn($"Bench history save: {ex.Message}"); }
    }

    /// <summary>Resultado anterior del mismo tipo (y misma unidad) para comparar.</summary>
    public static BenchRecord? Previous(BenchRecord r) =>
        Items.Where(x => x != r && x.Kind == r.Kind && x.Target == r.Target && x.Date < r.Date).OrderByDescending(x => x.Date).FirstOrDefault();

    public static BenchRecord? First(BenchRecord r) =>
        Items.Where(x => x.Kind == r.Kind && x.Target == r.Target).OrderBy(x => x.Date).FirstOrDefault();
}
