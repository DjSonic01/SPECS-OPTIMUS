using System.Windows;
using System.Windows.Media;

namespace Specs.Services;

/// <summary>Paleta completa de un tema (fondos, tarjetas, texto, estados y gráficos).</summary>
public sealed record ThemePalette(
    string Name, string Description, bool IsLight,
    string Bg, string Panel, string Card, string Line, string Text, string TextDim,
    string Excellent, string Good, string Warning, string Critical,
    string Thumb, string? BgGradientTo = null, double CornerRadius = 10,
    string BodyFont = "Segoe UI", string HeadFont = "Segoe UI", string Decoration = "", bool IsSkin = false,
    string? FixedAccent = null)
{
    public string Kind => IsSkin ? "SKIN" : "TEMA";
}

public sealed record AccentOption(string Name, string Main, string DimDark, string DimLight);

public static class ThemeService
{
    public static readonly ThemePalette[] Themes =
    {
        new("Medianoche", "Oscuro azulado, el diseño clásico de SPECS", false,
            "#0F1115", "#141821", "#1A1F2A", "#242C3B", "#E6EAF0", "#8A93A0",
            "#34D399", "#60A5FA", "#FBBF24", "#F87171", "#3A4356"),
        new("Grafito", "Gris neutro, sobrio y sin tintes", false,
            "#121212", "#181818", "#1F1F1F", "#2C2C2C", "#EDEDED", "#9A9A9A",
            "#4ADE80", "#7DD3FC", "#FACC15", "#FB7185", "#444444"),
        new("Claro", "Fondo blanco, ideal para ambientes con mucha luz", true,
            "#F3F5F9", "#FFFFFF", "#FFFFFF", "#DDE3EC", "#1B2230", "#5D6878",
            "#059669", "#2563EB", "#B45309", "#DC2626", "#C3CBD8"),
        new("Océano", "Azules profundos con contraste suave", false,
            "#07141F", "#0B1D2C", "#0F2638", "#1A3850", "#E0F2FE", "#7FA6C2",
            "#2DD4BF", "#38BDF8", "#FCD34D", "#FB7185", "#24506F", "#0B2236"),
        new("Retro Neón", "Estilo synthwave de los 80: violetas y neón", false,
            "#140A26", "#1B0F33", "#24133F", "#3B1F63", "#F5E9FF", "#A98BC9",
            "#5EF2C1", "#5CC8FF", "#FFD166", "#FF5C8A", "#55307F", "#2A0E3F", 14),
        new("Bosque", "Verdes oscuros y tonos tierra", false,
            "#0D1410", "#121C16", "#17241C", "#24382B", "#E7F2EA", "#8CA394",
            "#4ADE80", "#7DD3FC", "#FBBF24", "#F87171", "#335241"),
        new("Alto contraste", "Máxima legibilidad: negro puro y bordes marcados", false,
            "#000000", "#000000", "#0A0A0A", "#FFFFFF", "#FFFFFF", "#D0D0D0",
            "#00FF7F", "#00BFFF", "#FFD700", "#FF4040", "#FFFFFF", null, 4),

        // ---------- Skins (fondo decorado, tipografía propia y transparencias) ----------
        new("DJ Neón", "Ecualizador animado, ondas de sonido y brillo neón violeta/celeste", false,
            "#0B0620", "#E0120A2E", "#C21A0F3D", "#6A3FD0", "#F3EAFF", "#B49CE0",
            "#4CF2C8", "#4FC3FF", "#FFD166", "#FF4FA3", "#6A3FD0", "#1A0B3A", 16,
            "Segoe UI", "Audiowide", "eq", true, "#C04CFF"),
        new("Arcade 16 bits", "Consola retro: letras pixeladas, esquinas rectas y cuadrícula", false,
            "#0A0F3C", "#E6111A5C", "#D9182473", "#3F5BFF", "#FFFFFF", "#9FB0FF",
            "#36E05A", "#36C7FF", "#FFD400", "#FF3B3B", "#3F5BFF", "#1B0B4D", 0,
            "Consolas", "Press Start 2P", "pixel", true, "#FFD400"),
        new("Negro 16-BIT", "Homenaje a la consola negra de 16 bits: negro, carbón, rojo y azul, franja «16-BIT» y surcos", false,
            "#000000", "#EB0B0B0B", "#E3141414", "#2E2E2E", "#FFFFFF", "#9E9E9E",
            "#22C55E", "#1F6FE5", "#FF8A00", "#E60012", "#3A3A3A", "#0A0A0A", 0,
            "Consolas", "Press Start 2P", "pixel16", true, "#E60012"),
        new("8-Bit Rojo y Crema", "Inspirado en la consola familiar japonesa de 8 bits: crema, rojo bordó y detalles dorados", true,
            "#F3EAD7", "#F2FFF8EA", "#F7FFFDF6", "#C9B48F", "#3A1410", "#7A5546",
            "#2F8F3A", "#2B5DAE", "#C27A00", "#B3121E", "#C9B48F", "#E9DCC2", 2,
            "Consolas", "Press Start 2P", "fami", true, "#9E1B22"),
        new("8-Bit Gris", "Inspirado en la consola gris de 8 bits de los 80: dos tonos de gris, franjas negras y letras rojas", true,
            "#C9C9C9", "#F0E4E4E4", "#F5F0F0F0", "#8E8E8E", "#141414", "#4F4F4F",
            "#1E8C3A", "#1F5FBF", "#B86E00", "#D3121D", "#8E8E8E", "#BDBDBD", 2,
            "Consolas", "Press Start 2P", "nes", true, "#D3121D"),
        new("32-Bit Gris", "Inspirado en la consola gris de 32 bits de 1994: gris claro, brillo de CD y polígonos 3D", true,
            "#BFC1C4", "#EED8D9DB", "#F3E6E7E9", "#9A9DA2", "#17191C", "#53575E",
            "#1E9E5A", "#2A5DB0", "#D08A00", "#D23C3C", "#9A9DA2", "#AEB1B5", 8,
            "Segoe UI", "Bahnschrift SemiBold, Bahnschrift", "ps1", true, "#2A5DB0"),
        new("City Pop Atardecer", "Pop japonés de los 80: Tokio al atardecer, cielo pastel, el monte Fuji y la torre de Tokio", false,
            "#2A1B4A", "#D92A1B4A", "#C2382460", "#E58BB4", "#FFF4FA", "#E7B8D6",
            "#7CF2C8", "#7FC8FF", "#FFC371", "#FF6B8B", "#7A4B8F", "#FF9E7A", 18,
            "Segoe UI", "Righteous", "citypop", true, "#FF7EB6"),
        new("Tokio Neón Nocturno", "Tokio de noche: carteles de neón, ventanas iluminadas y estelas de autos", false,
            "#05040F", "#E00A0818", "#C8120E26", "#3C2A7A", "#F2EEFF", "#9C93C9",
            "#3CFFB5", "#3CD6FF", "#FFD23C", "#FF3C8E", "#3C2A7A", "#140C2E", 12,
            "Segoe UI", "Zen Dots", "tokyonight", true, "#FF3CA8"),
        new("Ciudad Pixel Nocturna", "Calle de ciudad nocturna en pixel art de 16 bits, al estilo de los beat 'em up clásicos", false,
            "#0A0620", "#E8120C2C", "#D9180F38", "#4B2E8C", "#F4F0FF", "#A79BD6",
            "#4CFF7A", "#4CC3FF", "#FFD34C", "#FF4C6A", "#4B2E8C", "#1A0E3A", 0,
            "Consolas", "Silkscreen", "pixelcity", true, "#FF4CA0"),
        new("Terminal hacker", "Negro y verde fósforo con efecto de monitor CRT", false,
            "#000000", "#F0000000", "#E6020D04", "#0F5F25", "#33FF66", "#1FA845",
            "#33FF66", "#7CFFB0", "#E8FF33", "#FF4D4D", "#0F7F30", null, 2,
            "Cascadia Mono, Consolas", "VT323", "scan", true, "#33FF66"),
        new("Gamer RGB", "Bordes arcoíris animados y estética de PC gamer", false,
            "#07070B", "#F00C0C14", "#E6121220", "#FF00FF", "#F2F2F7", "#9A9AB0",
            "#00FF95", "#00D0FF", "#FFE000", "#FF2E4D", "#2A2A40", null, 12,
            "Segoe UI", "Orbitron", "rgb", true, "#00D0FF"),
        new("Atardecer Miami", "Sol poniente, palmeras y neón turquesa sobre rosa y naranja", false,
            "#1A0B2E", "#E61E0D33", "#CC2A1040", "#FF5FA2", "#FFF1F7", "#F0A6C8",
            "#2EF2D0", "#36D6FF", "#FFB347", "#FF4F6D", "#8A2D6B", "#3D0F3F", 14,
            "Bahnschrift, Segoe UI", "Bahnschrift SemiBold Condensed, Bahnschrift", "sunset", true, "#2EF2D0"),
    };

    public static readonly AccentOption[] Accents =
    {
        new("Azul",    "#3B82F6", "#122A4E", "#DBEAFE"),
        new("Verde",   "#22C55E", "#0E3A22", "#DCFCE7"),
        new("Violeta", "#A855F7", "#321A4A", "#F3E8FF"),
        new("Naranja", "#F97316", "#43230C", "#FFEDD5"),
        new("Rosa",    "#EC4899", "#45142D", "#FCE7F3"),
        new("Cian",    "#06B6D4", "#0B3640", "#CFFAFE"),
        new("Rojo",    "#EF4444", "#461616", "#FEE2E2"),
        new("Dorado",  "#EAB308", "#40330A", "#FEF9C3"),
    };

    public static ThemePalette CurrentTheme { get; private set; } = Themes[0];
    public static AccentOption CurrentAccent { get; private set; } = Accents[0];

    public static event Action? ThemeChanged;

    private static Color C(string hex) => (Color)ColorConverter.ConvertFromString(hex);

    private static SolidColorBrush B(string hex)
    {
        var b = new SolidColorBrush(C(hex));
        b.Freeze();
        return b;
    }

    public static void Apply(string themeName, string accentName)
    {
        var t = Themes.FirstOrDefault(x => x.Name == themeName) ?? Themes[0];
        var a = Accents.FirstOrDefault(x => x.Name == accentName) ?? Accents[0];
        // Los skins traen su propio color de acento (salvo que el usuario elija otro distinto del predeterminado).
        if (t.FixedAccent is { } fa && accentName == Accents[0].Name) a = new AccentOption(t.Name, fa, Darken(fa), Lighten(fa));
        CurrentTheme = t;
        CurrentAccent = a;

        var res = Application.Current.Resources;
        res["BgBrush"] = t.BgGradientTo is null
            ? B(t.Bg)
            : Frozen(new LinearGradientBrush(C(t.Bg), C(t.BgGradientTo), 90));
        res["PanelBrush"] = B(t.Panel);
        res["CardBrush"] = B(t.Card);

        // Transparencia de toda la interfaz: sólo los fondos, el texto queda nítido.
        double f = Math.Clamp(Core.AppSettings.Current.InterfaceOpacity, 0.3, 1);
        if (f < 0.999)
        {
            foreach (var key in new[] { "BgBrush", "PanelBrush", "CardBrush" })
            {
                var b = ((Brush)res[key]).CloneCurrentValue();
                b.Opacity = key == "BgBrush" ? f : Math.Min(1, f + 0.12);
                b.Freeze();
                res[key] = b;
            }
        }
        StopRgb();
        res["LineBrush"] = t.Decoration == "rgb" ? StartRgb() : B(t.Line);
        string body = Core.AppSettings.Current.UiFontOverride, head = Core.AppSettings.Current.HeadFontOverride;
        bool customBody = body != Core.FontCatalog.ThemeDefault && Core.FontCatalog.IsKnown(body);
        bool customHead = head != Core.FontCatalog.ThemeDefault && Core.FontCatalog.IsKnown(head);
        res["UiFont"] = customBody ? Core.FontCatalog.Get(body) : Font(t.BodyFont);
        res["HeadFont"] = customHead ? Core.FontCatalog.Get(head) : Font(t.HeadFont);
        res["IsSkin"] = t.IsSkin;
        string headName = customHead ? head : t.HeadFont;
        double hs = Core.FontCatalog.Scale(headName.Split(',')[0].Trim());
        (double title, double h1, double h2, double label) sizes = customHead ? (26 * hs, 22 * hs, 14 * hs, 10.5 * hs) : t.HeadFont switch
        {
            "Press Start 2P" => (17, 14, 10, 8),
            "Silkscreen" => (21, 17, 12, 9),
            "Zen Dots" or "Righteous" => (22, 19, 13, 10),
            "VT323" => (36, 30, 20, 15),
            "Orbitron" or "Audiowide" => (24, 20, 13.5, 10),
            _ => (26, 22, 14, 10.5),
        };
        res["TitleSize"] = sizes.title;
        res["H1Size"] = sizes.h1;
        res["H2Size"] = sizes.h2;
        res["LabelSize"] = sizes.label;
        res["TextBrush"] = B(t.Text);
        res["TextDimBrush"] = B(t.TextDim);
        res["SevExcellentBrush"] = B(t.Excellent);
        res["SevGoodBrush"] = B(t.Good);
        res["SevWarningBrush"] = B(t.Warning);
        res["SevCriticalBrush"] = B(t.Critical);
        res["ThumbBrush"] = B(t.Thumb);
        res["CardCorner"] = new CornerRadius(t.CornerRadius);
        res["GridLineBrush"] = Frozen(new SolidColorBrush(t.IsLight ? Color.FromArgb(34, 0, 0, 0) : Color.FromArgb(26, 255, 255, 255)));

        res["AccentColor"] = C(a.Main);
        res["AccentBrush"] = B(a.Main);
        res["AccentDimBrush"] = B(t.IsLight ? a.DimLight : a.DimDark);
        res["OnAccentBrush"] = B("#FFFFFF");

        // Paleta de series para gráficos: acento + colores complementarios del tema.
        res["Chart1Brush"] = B(a.Main);
        res["Chart2Brush"] = B(t.Excellent);
        res["Chart3Brush"] = B(t.Warning);
        res["Chart4Brush"] = B(t.Critical);
        res["Chart5Brush"] = B(t.Good);

        ThemeChanged?.Invoke();
    }

    private static System.Windows.Media.Animation.AnimationClock? _rgbClock;
    private static RotateTransform? _rgbRotate;

    /// <summary>Pincel arcoíris cuya rotación se anima (bordes RGB).</summary>
    private static Brush StartRgb()
    {
        var g = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 1) };
        string[] cols = { "#FF0055", "#FF9900", "#FFEE00", "#00FF88", "#00CCFF", "#7A5CFF", "#FF00CC", "#FF0055" };
        for (int i = 0; i < cols.Length; i++) g.GradientStops.Add(new GradientStop(C(cols[i]), i / (double)(cols.Length - 1)));
        _rgbRotate = new RotateTransform(0, 0.5, 0.5);
        g.RelativeTransform = _rgbRotate;
        var anim = new System.Windows.Media.Animation.DoubleAnimation(0, 360, TimeSpan.FromSeconds(6))
        { RepeatBehavior = System.Windows.Media.Animation.RepeatBehavior.Forever };
        _rgbClock = anim.CreateClock();
        _rgbRotate.ApplyAnimationClock(RotateTransform.AngleProperty, _rgbClock);
        return g;
    }

    private static void StopRgb()
    {
        _rgbClock?.Controller?.Stop();
        _rgbClock = null;
        _rgbRotate = null;
    }

    private static readonly Uri FontBase = new("pack://application:,,,/");

    /// <summary>Fuentes incluidas en el programa (Assets/Fonts) o instaladas en Windows.</summary>
    private static FontFamily Font(string name) => Core.FontCatalog.IsKnown(name) ? Core.FontCatalog.Get(name) : new FontFamily(name);

    private static string Lighten(string hex)
    {
        var c = C(hex);
        byte L(byte v) => (byte)(v + (255 - v) * 0.8);
        return $"#{L(c.R):X2}{L(c.G):X2}{L(c.B):X2}";
    }

    private static string Darken(string hex)
    {
        var c = C(hex);
        return $"#{(byte)(c.R * 0.25):X2}{(byte)(c.G * 0.25):X2}{(byte)(c.B * 0.25):X2}";
    }

    private static T Frozen<T>(T f) where T : Freezable { f.Freeze(); return f; }
}
