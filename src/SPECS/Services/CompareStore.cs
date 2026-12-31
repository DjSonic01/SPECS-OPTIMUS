using System.IO;
using Specs.Core;

namespace Specs.Services;

/// <summary>Las comparaciones de «Antes y después», en %LOCALAPPDATA%\SPECS\comparaciones.json.</summary>
public static class CompareStore
{
    private static string FilePath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SPECS", "comparaciones.json");

    public static List<Comparison> Load()
    {
        try
        {
            var f = new FileInfo(FilePath);
            if (f.Exists && f.Length < 1_000_000)
            {
                var json = File.ReadAllText(f.FullName);
                var list = CompareRules.Read(json);
                if (list.Count == 0 && json.Trim() is not ("" or "[]")) Log.Warn("Comparaciones: archivo dañado, se empieza de cero");
                return list;
            }
        }
        catch (Exception ex) { Log.Warn($"Comparaciones, lectura: {ex.Message}"); }
        return new();
    }

    public static bool Save(IEnumerable<Comparison> list)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath + ".tmp", CompareRules.Write(list));
            File.Move(FilePath + ".tmp", FilePath, overwrite: true);
            return true;
        }
        catch (Exception ex) { Log.Warn($"Comparaciones, guardado: {ex.Message}"); return false; }
    }
}
