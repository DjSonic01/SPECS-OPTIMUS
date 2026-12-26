using System.Runtime.InteropServices;

namespace Specs.Core;

/// <summary>Modo seguro de Windows. En una compilación de pruebas, SPECS_MODO_SEGURO (1 o 2) lo simula.</summary>
public static class SafeMode
{
    [DllImport("user32.dll")] private static extern int GetSystemMetrics(int index);

    private static readonly int Kind = Detect();

    public static bool Active => Kind != 0;
    /// <summary>Modo seguro con funciones de red.</summary>
    public static bool Network => Kind == 2;

    private static int Detect()
    {
#if PRUEBAS
        switch (Environment.GetEnvironmentVariable("SPECS_MODO_SEGURO")) { case "1": return 1; case "2": return 2; }
#endif
        try { return GetSystemMetrics(67); } // SM_CLEANBOOT
        catch { return 0; }
    }
}
