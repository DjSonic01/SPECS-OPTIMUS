namespace Specs.Controls;

/// <summary>Clave de decoración del tema (<c>ThemePalette.Decoration</c>) → escena animada.</summary>
internal static class SceneCatalog
{
    internal static readonly Dictionary<string, Func<ISkinScene>> Scenes = new()
    {
        ["buenosaires"] = () => new BuenosAiresScene(),
        ["glaciar"] = () => new GlaciarScene(),
        ["campeones"] = () => new CampeonesScene(),
        ["veloz16"] = () => new Veloz16Scene(),
        ["aventura8"] = () => new Aventura8Scene(),
        ["complejo"] = () => new ComplejoScene(),
        ["laboratorio"] = () => new LaboratorioScene(),
        ["tinta"] = () => new TintaScene(),
        ["libre"] = () => new LibreScene(),
        ["comic"] = () => new ComicScene(),
        ["comicclasico"] = () => new ComicClasicoScene(),
        ["comicmoderno"] = () => new ComicModernoScene(),
        ["biblioteca"] = () => new BibliotecaScene(),
        ["equipoverde"] = () => new EquipoVerdeScene(),
        ["equiporojo"] = () => new EquipoRojoScene(),
        ["steampunk"] = () => new SteampunkScene(),
        ["rpg"] = () => new RpgScene(),
        ["zombis"] = () => new ZombisScene(),
        ["mansion"] = () => new MansionScene(),
    };

    /// <summary>Escena nueva para esa clave, o null si la decoración no es una escena.</summary>
    public static ISkinScene? Create(string key) => Scenes.TryGetValue(key, out var make) ? make() : null;
}
