namespace Specs.Controls;

/// <summary>
/// Uso de la PC que reciben las escenas. <paramref name="Cpu"/> y <paramref name="Temp"/> van de 0 a 1 y siempre tienen
/// valor (sin sensor de temperatura, Temp repite el uso). Ram, Gpu y Disk van de 0 a 1; CpuTempC y GpuTempC son grados.
/// Son null cuando el programa no tiene el dato.
/// </summary>
internal readonly record struct SceneLoad(double Cpu, double Temp, double? Ram, double? Gpu, double? Disk, double? CpuTempC, double? GpuTempC)
{
    /// <summary>Todavía sin lecturas: no se inventa ningún dato.</summary>
    public static readonly SceneLoad Empty = new(0, 0, null, null, null, null, null);

    /// <summary>Carga fija de ejemplo, solo para las miniaturas de Apariencia y las pruebas.</summary>
    public static readonly SceneLoad Example = new(.35, .30, .52, .28, .12, 54, 49);
}

/// <summary>Escena que reacciona al uso de la PC.</summary>
internal interface ILoadScene : ISkinScene
{
    /// <summary>Se llama antes de cada <see cref="ISkinScene.Draw"/>. La carga cambia cantidades, tamaños o colores;
    /// nunca multiplica el tiempo.</summary>
    void SetLoad(in SceneLoad load);
}
