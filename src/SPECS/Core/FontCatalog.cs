using System.Windows.Media;

namespace Specs.Core;

/// <summary>Fuentes disponibles: las incluidas en el programa (Assets/Fonts, licencia OFL) y algunas de Windows.</summary>
public static class FontCatalog
{
    /// <summary>Nombre de familia → factor de tamaño (para que las muy anchas o muy chicas entren igual).</summary>
    private static readonly (string Name, bool Embedded, double Scale)[] All =
    {
        ("Segoe UI", false, 1.0), ("Bahnschrift", false, 1.0), ("Consolas", false, 1.0), ("Cascadia Mono", false, 0.95),
        // incluidas desde la versión 2.1
        ("Orbitron", true, 0.85), ("Audiowide", true, 0.9), ("Press Start 2P", true, 0.68), ("VT323", true, 1.35),
        // 15 nuevas (2.7)
        ("Bebas Neue", true, 1.2), ("Righteous", true, 0.95), ("Russo One", true, 0.9), ("Exo 2", true, 1.0),
        ("Rajdhani", true, 1.08), ("Teko", true, 1.3), ("Oxanium", true, 1.0), ("Share Tech Mono", true, 1.0),
        ("Silkscreen", true, 0.8), ("Pixelify Sans", true, 1.0), ("Monoton", true, 0.8), ("Bungee", true, 0.82),
        ("Michroma", true, 0.78), ("Zen Dots", true, 0.8), ("Chakra Petch", true, 1.0),
        // skins de la 3.3
        ("Jost", true, 1.0), ("Almendra", true, 1.05), ("JetBrains Mono", true, 0.9),
        // títulos de las skins de historieta y de máquinas
        ("Bangers", true, 1.1), ("Rye", true, 0.85),
        ("Jersey 15", true, 1.3), ("IM Fell English SC", true, 1.0),
        // skins de la 3.4
        ("Ranchers", true, 1.1), ("Knewave", true, 0.95), ("Comic Neue", true, 1.0), ("Poppins", true, 0.92), ("Bowlby One", true, 0.78),
    };

    public const string ThemeDefault = "Del tema";

    public static string[] Names { get; } = new[] { ThemeDefault }.Concat(All.Select(a => a.Name)).ToArray();

    private static readonly Uri Base = new("pack://application:,,,/");

    public static FontFamily Get(string name, string fallback = "Segoe UI")
    {
        var e = All.FirstOrDefault(a => a.Name == name);
        if (e.Name is null) return new FontFamily(string.IsNullOrEmpty(name) || name == ThemeDefault ? fallback : name);
        return e.Embedded ? new FontFamily(Base, $"./Assets/Fonts/#{e.Name}") : new FontFamily(e.Name);
    }

    public static bool IsKnown(string name) => name == ThemeDefault || All.Any(a => a.Name == name);

    public static double Scale(string name) => All.FirstOrDefault(a => a.Name == name).Scale is var s && s > 0 ? s : 1.0;
}
