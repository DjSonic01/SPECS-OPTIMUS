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
    string? FixedAccent = null, string Category = "")
{
    public string Kind => IsSkin ? "SKIN" : "TEMA";
    /// <summary>Lo que lee el lector de pantalla en la lista de Apariencia.</summary>
    public override string ToString() => Core.L.T(Name);
    /// <summary>Color de la etiqueta «SKIN» de la miniatura, que va sobre el acento del skin.</summary>
    public string BadgeText => FixedAccent is { } a ? ThemeService.OnAccent(a) : "#000000";
}

public sealed record AccentOption(string Name, string Main, string DimDark, string DimLight)
{
    public override string ToString() => Core.L.T(Name);
}

public static class ThemeService
{
    public static readonly ThemePalette[] Themes =
    {
        new("Medianoche", "Oscuro azulado, el diseño clásico de SPECS OPTIMUS", false,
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
            "Segoe UI", "Audiowide", "eq", true, "#C04CFF", Category: "DJ"),
        new("DJ Neón Negro", "Negro puro con vúmetro de barras LED animadas en verde, amarillo y rojo", false,
            "#000000", "#EB050505", "#D90B0B0B", "#2A2A2A", "#F2F2F2", "#9A9A9A",
            "#2BFF5A", "#3FC3FF", "#FFE11A", "#FF2B2B", "#3A3A3A", "#050505", 12,
            "Segoe UI", "Audiowide", "eqled", true, "#2BFF5A", Category: "DJ"),
        new("DJ Neón Láser", "Show de láseres verdes, celestes y fucsias que barren la pista al ritmo del bombo, con humo y ecualizador", false,
            "#05010F", "#E0080418", "#C20E0726", "#2F7A55", "#EFFFF6", "#8FB8A4",
            "#39FF8C", "#3CD6FF", "#FFD23C", "#FF3C6E", "#2F7A55", "#14052E", 14,
            "Segoe UI", "Audiowide", "djlaser", true, "#39FF8C", Category: "DJ"),
        new("DJ Neón Vinilo", "Dos bandejas con discos de vinilo que giran, aros de luz que laten y el mezclador con vúmetros", false,
            "#0E0618", "#E0140A22", "#C21C0F30", "#7A4B2A", "#FFF4E6", "#C9A98A",
            "#4CF2C8", "#4FC3FF", "#FFC24C", "#FF5C7A", "#7A4B2A", "#07030D", 16,
            "Segoe UI", "Audiowide", "djvinyl", true, "#FFB547", Category: "DJ"),
        new("DJ Neón Pulso", "Visualizador circular: barras de espectro alrededor de un aro que late, chispas y onda de sonido", false,
            "#06020F", "#E00A0618", "#C2120C26", "#4B2E8C", "#F4F0FF", "#A79BD6",
            "#4CFFB0", "#4CC3FF", "#FFD34C", "#FF4C8A", "#4B2E8C", "#020106", 18,
            "Segoe UI", "Audiowide", "djpulse", true, "#FF4CD2", Category: "DJ"),
        new("Buenos Aires de Noche", "La 9 de Julio mojada, el Obelisco iluminado, marquesinas de Corrientes, taxis, un colectivo fileteado y una pareja de tango", false,
            "#0B0A1E", "#EB120F2A", "#E01A1638", "#4A3F6E", "#FFF4E6", "#BDB3D6",
            "#4CF2A0", "#5AD1FF", "#FFC24C", "#FF6B86", "#4A3F6E", "#1A0F2E", 12,
            "Segoe UI", "Righteous", "buenosaires", true, "#FFC247", Category: "Argentina"),
        new("Glaciar Perito Moreno", "La pared de hielo sobre el lago turquesa, la cordillera, las lengas de otoño y un cóndor; cada tanto se desprende un bloque", true,
            "#DCEFF7", "#EBF0F9FD", "#E3FFFFFF", "#A9CFDF", "#0B2B3C", "#3F5F70",
            "#17754A", "#1168A6", "#8F5600", "#B83A22", "#A9CFDF", "#BFE3F0", 14,
            "Segoe UI", "Exo 2", "glaciar", true, "#1168A6", Category: "Argentina"),
        new("Noche de Campeones", "Un estadio lleno de banderas celestes y blancas: el silencio del penal, la red que se infla, los papelitos y tres estrellas doradas", false,
            "#061226", "#EB08162E", "#E00C203E", "#2F5E8C", "#F4FAFF", "#A9C4DC",
            "#4CE08A", "#74C7F2", "#FFD25A", "#FF7B7B", "#2F5E8C", "#0A2348", 10,
            "Segoe UI", "Bebas Neue", "campeones", true, "#74C7F2", Category: "Argentina"),
        new("Velocidad 16-Bit", "Píxel art de 16 bits: un cañón de cristales y cascadas que corre de costado, del día a la noche con aurora", false,
            "#0A1440", "#E6121E52", "#D9182660", "#3A4C9A", "#EEF6FF", "#A9BCEB",
            "#1FE0A0", "#1FE0C8", "#FFD93B", "#FF8AA3", "#3A4C9A", "#1A1050", 0,
            "Consolas", "Press Start 2P", "veloz16", true, "#FFD93B", Category: "Juegos"),
        new("Aventura 8-Bit", "Píxel art de 8 bits: un valle con molinos, globos aerostáticos, un barco a vapor, ovejas y girasoles", true,
            "#8FD3FF", "#F0EAF6FF", "#EBFFFDF4", "#8292BE", "#1B2340", "#46506E",
            "#1F6B33", "#1F5FA8", "#7A5200", "#B0232F", "#8292BE", null, 0,
            "Consolas", "Press Start 2P", "aventura8", true, "#B8321F", Category: "Juegos"),
        new("Crónicas 16-Bit", "Píxel art de 16 bits: un combate por turnos en la sala de una torre, con los datos de tu PC en la ventana del grupo", false,
            "#10143F", "#F0141B5C", "#DB1C2678", "#8B94D8", "#FFFFFF", "#B9C2F2",
            "#58E08A", "#6FC8FF", "#FF9440", "#FF5A7A", "#8B94D8", null, 6,
            "Segoe UI", "VT323", "rpg", true, "#FFD35C", Category: "Juegos"),
        new("Última Noche", "Píxel art: una avenida en ruinas entre la niebla, con una multitud de zombis que crece cuando tu PC trabaja", false,
            "#0A1418", "#F00A1419", "#E0101E23", "#35575A", "#F2EAD6", "#A9B8AB",
            "#8FD06A", "#62C9C4", "#FFD05A", "#FF5C4D", "#35575A", null, 4,
            "Segoe UI", "Jersey 15", "zombis", true, "#FF9A3C", Category: "Juegos"),
        new("Mansión de Medianoche", "Píxel art: una casa antigua vista en corte, con tormenta, velas y habitantes que no duermen", false,
            "#0D0F1C", "#F00E0F1C", "#E018182A", "#4A4A68", "#F4ECD8", "#B3ADC0",
            "#7FCA8C", "#7FB8E0", "#FF9D4D", "#FF5F5F", "#4A4A68", null, 3,
            "Segoe UI", "IM Fell English SC", "mansion", true, "#F0C060", Category: "Juegos"),
        new("Cómic Pop", "Una historieta de los sesenta: viñetas torcidas, trama de puntos, onomatopeyas y un globo con los datos de tu PC", true,
            "#F6ECD2", "#F5FFD62E", "#F0FFFDF0", "#16110F", "#16110F", "#54483C",
            "#138A5A", "#0B7F9C", "#C26A00", "#D4201B", "#16110F", null, 2,
            "Segoe UI", "Bangers", "comic", true, "#1F4FA3", Category: "Cómic"),
        new("Cómic Clásico", "Una historieta de aventuras de los años 40, en papel de diario amarillento: un tren, un biplano, reflectores y un diario con el titular de tu PC", true,
            "#EAD9B0", "#F5F2E3BD", "#F0FBF3DC", "#1A1410", "#1A1410", "#5A4A38",
            "#4F6B1F", "#1F5F78", "#A65F00", "#B3261A", "#1A1410", null, 1,
            "Segoe UI", "Bowlby One", "comicclasico", true, "#B3261A", Category: "Cómic"),
        new("Cómic Moderno", "Una historieta actual: viñetas en diagonal, lluvia, neones y una heroína cuya energía crece con el uso de la PC", false,
            "#07090F", "#F20A0D16", "#E0121826", "#2C6E86", "#F1FAFF", "#A3BCCB",
            "#7BE08A", "#5CC8FF", "#FF9A3C", "#FF5A6E", "#2C6E86", null, 3,
            "Segoe UI", "Knewave", "comicmoderno", true, "#4FE3FF", Category: "Cómic"),
        new("Sala de Máquinas", "Caños de cobre, engranajes, pistones, vapor y relojes de bronce que marcan los datos de tu PC", false,
            "#1A100A", "#F21E120A", "#E62E1D11", "#8A6430", "#FBEED2", "#CBB48C",
            "#9CCF6A", "#79C8C0", "#FF8B3D", "#FF5468", "#8A6430", null, 6,
            "Segoe UI", "Rye", "steampunk", true, "#E8B84E", Category: "PC y técnica"),
        new("Complejo Subterráneo", "Un centro de investigación en el fondo de un pozo de hormigón, con un anillo de energía que crece con el uso de la PC; si sube la temperatura, las luces pasan a emergencia", false,
            "#131918", "#F0141B1A", "#DE1C2523", "#55665F", "#EEF5EC", "#A9BAB0",
            "#A4D14E", "#6CB4F0", "#F2B134", "#FF6040", "#55665F", null, 4,
            "Segoe UI", "Chakra Petch", "complejo", true, "#96FFD6", Category: "Juegos"),
        new("Laboratorio Imposible", "Salas blancas y figuras que no podrían existir: una esfera que recorre un triángulo imposible y bloques que crecen con el uso de la PC", true,
            "#DFE9EE", "#F0F7FBFC", "#E0FFFFFF", "#B3C6D1", "#1C3342", "#4C6777",
            "#1F8F7D", "#6D3FB5", "#A86A00", "#CF3E2A", "#B3C6D1", null, 10,
            "Segoe UI", "Jost", "laboratorio", true, "#2F62C9", Category: "Juegos"),
        new("Reino de Tinta", "Cavernas dibujadas a pluma, hongos que respiran luz, un caracol farolero y más luciérnagas cuanto más trabaja la PC", false,
            "#101B2A", "#ED0F1927", "#D9162A38", "#3F6F7A", "#F3EFE0", "#A5C3C2",
            "#7EEED6", "#8FB8FF", "#FF9D4A", "#FF5F7A", "#3F6F7A", null, 16,
            "Segoe UI", "Almendra", "tinta", true, "#FFD98A", Category: "Juegos"),
        new("Escritorio Libre", "Ventanas en mosaico y terminales de texto sobre curvas de nivel, con barras que siguen el uso del procesador", false,
            "#1C1B26", "#F514131C", "#EB1C1B28", "#4A4560", "#E6E1F2", "#A39DBA",
            "#A6E36E", "#6FB7FF", "#F7D25C", "#FF5C86", "#4A4560", null, 7,
            "Segoe UI", "JetBrains Mono", "libre", true, "#FF9E64", Category: "PC y técnica"),
        new("Equipo Verde", "El interior de una PC con una placa de video de tres ventiladores que giran según el uso real, memorias que se llenan y luces verdes", false,
            "#0A100D", "#F20C1411", "#E0131D19", "#3C5A4A", "#F0FAF2", "#A4BBAE",
            "#8DFF3A", "#4FC8F0", "#FFC23C", "#FF5F5F", "#3C5A4A", null, 5,
            "Segoe UI", "Oxanium", "equipoverde", true, "#8DFF3A", Category: "PC y técnica"),
        new("Equipo Rojo", "Refrigeración líquida a la vista: un depósito de líquido rojo, caños rígidos y ventiladores con aros de luz que siguen el uso real", false,
            "#140D0F", "#F21A1113", "#E0251A1D", "#6A4247", "#FFF3F1", "#CDB2B0",
            "#5FD08A", "#6FB8FF", "#FFB03C", "#FF6A5C", "#6A4247", null, 12,
            "Segoe UI", "Russo One", "equiporojo", true, "#FF4A3D", Category: "PC y técnica"),
        new("Biblioteca de Juegos", "Una pantalla de sillón con un juego destacado, una fila de portadas que se recorre sola y los datos de tu PC al pie", false,
            "#150E26", "#F21A1230", "#E0261B40", "#5A4A7C", "#F7F1FF", "#B7A9CF",
            "#4FD8A8", "#6FA8FF", "#FFC65C", "#FF6F8A", "#5A4A7C", null, 16,
            "Segoe UI", "Poppins", "biblioteca", true, "#FF7F66", Category: "Juegos"),
        new("Arcade 16 bits", "Consola retro: letras pixeladas, esquinas rectas y cuadrícula", false,
            "#0A0F3C", "#E6111A5C", "#D9182473", "#3F5BFF", "#FFFFFF", "#9FB0FF",
            "#36E05A", "#36C7FF", "#FFD400", "#FF3B3B", "#3F5BFF", "#1B0B4D", 0,
            "Consolas", "Press Start 2P", "pixel", true, "#FFD400", Category: "Juegos"),
        new("Negro 16-BIT", "Homenaje a la consola negra de 16 bits: negro, carbón, rojo y azul, franja «16-BIT» y surcos", false,
            "#000000", "#EB0B0B0B", "#E3141414", "#2E2E2E", "#FFFFFF", "#9E9E9E",
            "#22C55E", "#1F6FE5", "#FF8A00", "#E60012", "#3A3A3A", "#0A0A0A", 0,
            "Consolas", "Press Start 2P", "pixel16", true, "#E60012", Category: "Juegos"),
        new("8-Bit Rojo y Crema", "Inspirado en la consola familiar japonesa de 8 bits: crema, rojo bordó y detalles dorados", true,
            "#F3EAD7", "#F2FFF8EA", "#F7FFFDF6", "#C9B48F", "#3A1410", "#7A5546",
            "#2F8F3A", "#2B5DAE", "#C27A00", "#B3121E", "#C9B48F", "#E9DCC2", 2,
            "Consolas", "Press Start 2P", "fami", true, "#9E1B22", Category: "Juegos"),
        new("8-Bit Gris", "Inspirado en la consola gris de 8 bits de los 80: dos tonos de gris, franjas negras y letras rojas", true,
            "#C9C9C9", "#F0E4E4E4", "#F5F0F0F0", "#8E8E8E", "#141414", "#4F4F4F",
            "#1E8C3A", "#1F5FBF", "#B86E00", "#D3121D", "#8E8E8E", "#BDBDBD", 2,
            "Consolas", "Press Start 2P", "nes", true, "#D3121D", Category: "Juegos"),
        new("32-Bit Gris", "Inspirado en la consola gris de 32 bits de 1994: gris claro, brillo de CD y polígonos 3D", true,
            "#BFC1C4", "#EED8D9DB", "#F3E6E7E9", "#9A9DA2", "#17191C", "#53575E",
            "#1E9E5A", "#2A5DB0", "#D08A00", "#D23C3C", "#9A9DA2", "#AEB1B5", 8,
            "Segoe UI", "Bahnschrift SemiBold, Bahnschrift", "ps1", true, "#2A5DB0", Category: "Juegos"),
        new("City Pop Atardecer", "Pop japonés de los 80: Tokio al atardecer, cielo pastel, el monte Fuji y la torre de Tokio", false,
            "#2A1B4A", "#D92A1B4A", "#C2382460", "#E58BB4", "#FFF4FA", "#E7B8D6",
            "#7CF2C8", "#7FC8FF", "#FFC371", "#FF6B8B", "#7A4B8F", "#FF9E7A", 18,
            "Segoe UI", "Righteous", "citypop", true, "#FF7EB6", Category: "Ciudades y neón"),
        new("Tokio Neón Nocturno", "Tokio de noche: carteles de neón, ventanas iluminadas y estelas de autos", false,
            "#05040F", "#E00A0818", "#C8120E26", "#3C2A7A", "#F2EEFF", "#9C93C9",
            "#3CFFB5", "#3CD6FF", "#FFD23C", "#FF3C8E", "#3C2A7A", "#140C2E", 12,
            "Segoe UI", "Zen Dots", "tokyonight", true, "#FF3CA8", Category: "Ciudades y neón"),
        new("Ciudad Pixel Nocturna", "Calle de ciudad nocturna en pixel art de 16 bits, al estilo de los beat 'em up clásicos", false,
            "#0A0620", "#E8120C2C", "#D9180F38", "#4B2E8C", "#F4F0FF", "#A79BD6",
            "#4CFF7A", "#4CC3FF", "#FFD34C", "#FF4C6A", "#4B2E8C", "#1A0E3A", 0,
            "Consolas", "Silkscreen", "pixelcity", true, "#FF4CA0", Category: "Ciudades y neón"),
        new("Escritorio Clásico 98", "Al estilo de Windows 98: grises con relieve, barra de título azul marino y protector de pantalla animado sobre el escritorio verde azulado", true,
            "#008080", "#C0C0C0", "#C0C0C0", "#808080", "#000000", "#404040",
            "#008000", "#0000A8", "#A06000", "#C00000", "#A0A0A0", null, 0,
            "Microsoft Sans Serif, Tahoma", "Tahoma, Microsoft Sans Serif", "w98", true, "#000080", Category: "Clásicos"),
        new("Escritorio Clásico XP", "Inspirado en Windows XP: barra de título azul, ventanas claras y un escritorio de colinas verdes con nubes que se mueven", true,
            "#5A8FD8", "#D6DFF7", "#F2ECE9D8", "#7F9DB9", "#000000", "#4D4D4D",
            "#2E8B24", "#1F5FBF", "#C07A00", "#C42B1C", "#B4C8F0", null, 6,
            "Tahoma", "Trebuchet MS", "xp", true, "#316AC5", Category: "Clásicos"),
        new("Frutiger Aero Acuático", "Estilo Frutiger Aero: vidrio brillante, agua, rayos de sol y burbujas que suben", true,
            "#7FD3F2", "#9EFFFFFF", "#B8FFFFFF", "#664FA8D8", "#0B2E4F", "#3D6584",
            "#16A34A", "#0284C7", "#D97706", "#DC2626", "#7FBFE3", null, 16,
            "Segoe UI", "Segoe UI", "aerowater", true, "#0A9BD8", Category: "Clásicos"),
        new("Frutiger Aero Naturaleza", "Estilo Frutiger Aero: colinas verdes brillantes, sol con rayos que giran y luces que flotan", true,
            "#9FE07A", "#A6FFFFFF", "#BFFFFFFF", "#6684C26A", "#123B1A", "#3F6B47",
            "#15803D", "#0EA5E9", "#CA8A04", "#DC2626", "#8CCB78", null, 16,
            "Segoe UI", "Segoe UI", "aeronature", true, "#22A845", Category: "Clásicos"),
        new("Frutiger Aero Aurora", "Estilo Frutiger Aero nocturno: aurora que ondula, estrellas que titilan y burbujas de vidrio", false,
            "#04203A", "#B3082440", "#99103456", "#554FD1FF", "#EAFBFF", "#9CC8DA",
            "#4ADE80", "#38BDF8", "#FACC15", "#F87171", "#3B82A6", "#0A4A5E", 16,
            "Segoe UI", "Segoe UI", "aeroaurora", true, "#3EE6C1", Category: "Clásicos"),
        new("Ciudad Abisal", "Ciudad submarina con cúpulas de vidrio y túneles, rayos de luz, un submarino de exploración, cardúmenes y burbujas", false,
            "#03141E", "#D9051C29", "#C20A2636", "#1F5A6E", "#E6FAFF", "#86B6C6",
            "#3CF0C0", "#3CC8FF", "#FFC857", "#FF6B6B", "#1F5A6E", "#010B12", 12,
            "Segoe UI", "Exo 2", "abyss", true, "#3CD8FF", Category: "Mar"),
        new("Fosa Bioluminiscente", "Lo más profundo del mar: medusas que brillan y laten, plancton que titila, algas y una manta raya", false,
            "#01060C", "#E0030A14", "#C2071220", "#2A3F7A", "#EAF6FF", "#8FA8C8",
            "#5CFFC8", "#5CC8FF", "#FFD86B", "#FF6B9A", "#2A3F7A", "#000306", 16,
            "Segoe UI", "Oxanium", "biolum", true, "#4CE8FF", Category: "Mar"),
        new("Terminal hacker", "Negro y verde fósforo con efecto de monitor CRT", false,
            "#000000", "#F0000000", "#E6020D04", "#0F5F25", "#33FF66", "#1FA845",
            "#33FF66", "#7CFFB0", "#E8FF33", "#FF4D4D", "#0F7F30", null, 2,
            "Cascadia Mono, Consolas", "VT323", "scan", true, "#33FF66", Category: "PC y técnica"),
        new("Gamer RGB", "Bordes arcoíris animados y estética de PC gamer", false,
            "#07070B", "#F00C0C14", "#E6121220", "#FF00FF", "#F2F2F7", "#9A9AB0",
            "#00FF95", "#00D0FF", "#FFE000", "#FF2E4D", "#2A2A40", null, 12,
            "Segoe UI", "Orbitron", "rgb", true, "#00D0FF", Category: "PC y técnica"),
        new("Atardecer Miami", "Sol poniente, palmeras y neón turquesa sobre rosa y naranja", false,
            "#1A0B2E", "#E61E0D33", "#CC2A1040", "#FF5FA2", "#FFF1F7", "#F0A6C8",
            "#2EF2D0", "#36D6FF", "#FFB347", "#FF4F6D", "#8A2D6B", "#3D0F3F", 14,
            "Bahnschrift, Segoe UI", "Bahnschrift SemiBold Condensed, Bahnschrift", "sunset", true, "#2EF2D0", Category: "Ciudades y neón"),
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

    // ---------- Tema personalizado (editor de apariencia) ----------
    public const string CustomName = "Personalizado";
    public static ThemePalette CustomPalette { get; private set; } = BuildCustom();

    public static void RebuildCustom() => CustomPalette = BuildCustom();

    private static ThemePalette BuildCustom()
    {
        var s = Core.AppSettings.Current;
        string Hex(string v, string fb) { try { ColorConverter.ConvertFromString(v); return v; } catch { return fb; } }
        string bg = Hex(s.CustomBg, "#101418");
        var c = C(bg);
        bool light = 0.299 * c.R + 0.587 * c.G + 0.114 * c.B > 150;
        bool img = !string.IsNullOrWhiteSpace(s.CustomImage) && System.IO.File.Exists(s.CustomImage);
        return new ThemePalette(CustomName, "Tus propios colores, esquinas e imagen de fondo", light,
            bg, Hex(s.CustomPanel, "#161B22"), Hex(s.CustomCard, "#1C232D"), Hex(s.CustomLine, "#2A3442"), Hex(s.CustomText, "#E8EDF3"), Hex(s.CustomTextDim, "#8D97A5"),
            light ? "#059669" : "#34D399", light ? "#2563EB" : "#60A5FA", light ? "#B45309" : "#FBBF24", light ? "#DC2626" : "#F87171",
            Hex(s.CustomLine, "#2A3442"), null, Math.Clamp(s.CustomCorner, 0, 24), "Segoe UI", "Segoe UI", img ? "image" : "", false, Hex(s.CustomAccent, "#22C3E6"));
    }
    public static AccentOption CurrentAccent { get; private set; } = Accents[0];

    public static event Action? ThemeChanged;

    // La validación de preferencias (en Core, sin WPF) pregunta acá qué temas existen.
    static ThemeService() => Core.SkinRules.ThemeExists = n => n == CustomName || Themes.Any(t => t.Name == n);

    private static Color C(string hex) => (Color)ColorConverter.ConvertFromString(hex);

    private static SolidColorBrush B(string hex)
    {
        var b = new SolidColorBrush(C(hex));
        b.Freeze();
        return b;
    }

    public static void Apply(string themeName, string accentName)
    {
        var t = themeName == CustomName ? CustomPalette : Themes.FirstOrDefault(x => x.Name == themeName) ?? Themes[0];
        var a = Accents.FirstOrDefault(x => x.Name == accentName) ?? Accents[0];
        // Los skins traen su propio color de acento (salvo que el usuario elija otro distinto del predeterminado);
        // el tema personalizado usa siempre el acento elegido en el editor.
        if (t.FixedAccent is { } fa && (accentName == Accents[0].Name || t.Name == CustomName)) a = new AccentOption(t.Name, fa, Darken(fa), Lighten(fa));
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
        // Botón de una llave apagada: donde la línea es tinta, como en los cómics, el texto no se distingue
        res["SwitchKnobBrush"] = B(Close(t.Line, t.Text) ? t.Bg : t.Text);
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
            "Zen Dots" or "Righteous" or "Rye" or "Bowlby One" => (22, 19, 13, 10),
            "VT323" => (36, 30, 20, 15),
            "Jersey 15" => (34, 28, 18, 14),
            "Orbitron" or "Audiowide" or "JetBrains Mono" => (24, 20, 13.5, 10),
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
        res["OnAccentBrush"] = B(OnAccent(a.Main));

        // Placa detrás de los textos sueltos, solo si el fondo es un dibujo o una imagen.
        bool art = Controls.SceneCatalog.Scenes.ContainsKey(t.Decoration) || t.Decoration is "image" or "citypop" or "tokyonight" or "pixelcity";
        res["PlateBrush"] = art ? res["CardBrush"] : null;
        // con fuentes de ancho fijo el menú lateral va un punto más chico para que los nombres entren
        string bodyName = customBody ? body : t.BodyFont;
        res["NavFontSize"] = bodyName.Contains("Consolas") || bodyName.Contains("Mono") ? 12.0 : 13.0;

        // Relieve clásico (tarjetas y botones), esquinas y barra de título
        bool w98 = t.Decoration == "w98", xp = t.Decoration == "xp", aero = t.Decoration?.StartsWith("aero") == true;
        res["CardBorderBrush"] = w98 ? Bevel() : xp ? B("#7F9DB9") : aero ? B(t.IsLight ? "#CCFFFFFF" : "#664FD1FF") : (Brush)res["LineBrush"];
        res["CardBorderThickness"] = new Thickness(w98 ? 2 : 1);
        res["ButtonCorner"] = new CornerRadius(w98 ? 0 : xp ? 3 : aero ? 12 : 8);
        res["TitleBarBrush"] = w98 ? Frozen(new LinearGradientBrush(C("#000080"), C("#1084D0"), 0))
                             : xp ? LunaTitle()
                             : aero ? Frozen(new LinearGradientBrush(C(t.IsLight ? "#F2FFFFFF" : "#CC0E3A5C"), C(t.IsLight ? "#80D8F3FF" : "#990A2338"), 90))
                             : (Brush)res["PanelBrush"];
        res["TitleTextBrush"] = w98 || xp ? B("#FFFFFF") : B(t.Text);
        res["TitleAccentBrush"] = w98 || xp ? B("#FFFFFF") : B(a.Main);

        // Paleta de series para gráficos: acento + colores complementarios del tema.
        res["Chart1Brush"] = B(a.Main);
        res["Chart2Brush"] = B(t.Excellent);
        res["Chart3Brush"] = B(t.Warning);
        res["Chart4Brush"] = B(t.Critical);
        res["Chart5Brush"] = B(t.Good);

        ThemeChanged?.Invoke();
    }

    /// <summary>
    /// Borde en relieve de una sola pieza: con el degradado en diagonal cortado al 50 %, los lados de arriba y la
    /// izquierda quedan claros y los de abajo y la derecha oscuros (como los botones y ventanas de 1998).
    /// </summary>
    /// <summary>Barra de título azul con brillo arriba, al estilo «Luna» de Windows XP.</summary>
    private static Brush LunaTitle()
    {
        var g = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
        g.GradientStops.Add(new GradientStop(C("#3D95FF"), 0));
        g.GradientStops.Add(new GradientStop(C("#0A5FE0"), 0.12));
        g.GradientStops.Add(new GradientStop(C("#0054E3"), 0.5));
        g.GradientStops.Add(new GradientStop(C("#0046C8"), 0.9));
        g.GradientStops.Add(new GradientStop(C("#003EB5"), 1));
        g.Freeze();
        return g;
    }

    private static Brush Bevel()
    {
        var g = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 1) };
        g.GradientStops.Add(new GradientStop(C("#FFFFFF"), 0));
        g.GradientStops.Add(new GradientStop(C("#FFFFFF"), 0.5));
        g.GradientStops.Add(new GradientStop(C("#404040"), 0.5));
        g.GradientStops.Add(new GradientStop(C("#404040"), 1));
        g.Freeze();
        return g;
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
        if (Controls.SkinBackdrop.CanAnimate)
        {
            _rgbClock = anim.CreateClock();
            _rgbRotate.ApplyAnimationClock(RotateTransform.AngleProperty, _rgbClock);
        }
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

    /// <summary>
    /// Texto sobre el acento. Blanco, como siempre, mientras se lea bien (3,5:1, letra seminegrita); sobre acentos claros
    /// (ámbar, amarillo, celeste, verde neón) pasa a negro.
    /// </summary>
    public static string OnAccent(string hex)
    {
        return 1.05 / (Luminance(hex) + 0.05) >= 3.5 ? "#FFFFFF" : "#000000";
    }

    /// <summary>Dos colores que casi no se distinguen (contraste menor a 2:1).</summary>
    private static bool Close(string a, string b)
    {
        double x = Luminance(a), y = Luminance(b);
        return (Math.Max(x, y) + 0.05) / (Math.Min(x, y) + 0.05) < 2;
    }

    private static double Luminance(string hex)
    {
        var c = C(hex);
        static double Lin(byte v) => v <= 10 ? v / 255.0 / 12.92 : Math.Pow((v / 255.0 + 0.055) / 1.055, 2.4);
        return 0.2126 * Lin(c.R) + 0.7152 * Lin(c.G) + 0.0722 * Lin(c.B);
    }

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
