namespace Specs.Controls;

/// <summary>Escena animada de un skin.</summary>
internal interface ISkinScene
{
    /// <summary>Calcula posiciones para ese tamaño (el «init» del .js). Se llama antes de cada <see cref="Still"/>.</summary>
    void Resize(double w, double h);

    /// <summary>Capa fija: se dibuja una vez por tamaño y queda en un mapa de bits.</summary>
    void Still(Lienzo c, double w, double h);

    /// <summary>Capa móvil, 20 veces por segundo. Depende solo de <paramref name="t"/> (segundos).</summary>
    void Draw(Lienzo c, double w, double h, double t);
}
