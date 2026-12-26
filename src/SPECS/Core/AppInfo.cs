using System.Reflection;

namespace Specs.Core;

/// <summary>Nombre y versión del programa. La versión sale del ensamblado (SPECS.csproj → Version).</summary>
public static class AppInfo
{
    private static readonly Version Assembled = Assembly.GetExecutingAssembly().GetName().Version ?? new Version(0, 0, 0);

    /// <summary>Versión completa: 3.1.0.</summary>
    public static string Version { get; } = Assembled.ToString(3);
    /// <summary>Versión corta: 3.1.</summary>
    public static string ShortVersion { get; } = Assembled.ToString(2);
    public static string Product { get; } = "SPECS OPTIMUS " + ShortVersion;
}
