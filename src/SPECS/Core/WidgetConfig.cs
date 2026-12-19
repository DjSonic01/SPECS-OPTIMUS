namespace Specs.Core;

/// <summary>Configuración de un widget de escritorio (el principal vive en AppSettings; los adicionales en WidgetConfig).</summary>
public interface IWidgetConfig
{
    bool WidgetEnabled { get; set; }
    bool WidgetTopmost { get; set; }
    string WidgetMode { get; set; }
    bool WidgetLocked { get; set; }
    double WidgetOpacity { get; set; }
    double WidgetCorner { get; set; }
    string WidgetStyle { get; set; }
    double WidgetScale { get; set; }
    bool WidgetRestore { get; set; }
    List<string> WidgetOrder { get; set; }
    string WidgetDiskSort { get; set; }
    string WidgetFont { get; set; }
    string WidgetLabelFont { get; set; }
    string WidgetExtraFont { get; set; }
    double WidgetExtraSize { get; set; }
    string WidgetTextColor { get; set; }
    string WidgetContrast { get; set; }
    Dictionary<string, string> WidgetColors { get; set; }
    bool WidgetShowIcon { get; set; }
    bool WidgetShowName { get; set; }
    bool WidgetShowSignature { get; set; }
    string WidgetExtra { get; set; }
    double WidgetLeft { get; set; }
    double WidgetTop { get; set; }
    List<string> WidgetItems { get; set; }
    /// <summary>Tamaño del texto de los valores y de las etiquetas, en % (100 = normal).</summary>
    double WidgetValueSize { get; set; }
    double WidgetLabelSize { get; set; }
    /// <summary>Tamaño del texto de cada elemento, en % (los que no figuran van al 100 %).</summary>
    Dictionary<string, double> WidgetItemSizes { get; set; }
    /// <summary>Qué muestran los núcleos de la CPU: «Temperatura» o «Uso».</summary>
    string WidgetCoreMode { get; set; }
    string WidgetGpuMode { get; set; }
}

/// <summary>Widget adicional: mismas opciones que el principal, guardadas en AppSettings.ExtraWidgets.</summary>
public sealed class WidgetConfig : IWidgetConfig
{
    public string Name { get; set; } = "Widget";
    public bool WidgetEnabled { get; set; }
    public bool WidgetTopmost { get; set; } = true;
    public string WidgetMode { get; set; } = "escritorio";
    public bool WidgetLocked { get; set; }
    public double WidgetOpacity { get; set; } = 0.85;
    public double WidgetCorner { get; set; } = 16;
    public string WidgetStyle { get; set; } = "Línea";
    public double WidgetScale { get; set; } = 1.0;
    public bool WidgetRestore { get; set; } = true;
    public List<string> WidgetOrder { get; set; } = new();
    public string WidgetDiskSort { get; set; } = "Letra (A → Z)";
    public string WidgetFont { get; set; } = "Del tema";
    public string WidgetLabelFont { get; set; } = "Del tema";
    public string WidgetExtraFont { get; set; } = "Del tema";
    public double WidgetExtraSize { get; set; } = 11;
    public string WidgetTextColor { get; set; } = "Del tema";
    public string WidgetContrast { get; set; } = "Normal";
    public Dictionary<string, string> WidgetColors { get; set; } = new();
    public bool WidgetShowIcon { get; set; } = true;
    public bool WidgetShowName { get; set; } = true;
    public bool WidgetShowSignature { get; set; } = true;
    public string WidgetExtra { get; set; } = "Nada";
    public double WidgetLeft { get; set; } = double.NaN;
    public double WidgetTop { get; set; } = double.NaN;
    public List<string> WidgetItems { get; set; } = new() { "CPU", "RAM", "GPU", "Temp. CPU", "Red" };
    public double WidgetValueSize { get; set; } = 100;
    public double WidgetLabelSize { get; set; } = 100;
    public Dictionary<string, double> WidgetItemSizes { get; set; } = new();
    public string WidgetCoreMode { get; set; } = "Temperatura";
    public string WidgetGpuMode { get; set; } = "Temperatura";
}
