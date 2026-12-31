using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using Specs.ViewModels;

namespace Specs.Views;

/// <summary>
/// Ventana superpuesta del contador de FPS: siempre encima, transparente a los clics (no molesta al jugar)
/// y ubicada en la esquina elegida del monitor donde está el juego.
/// Funciona sobre juegos en ventana y en «pantalla completa sin bordes»; en pantalla completa exclusiva
/// Windows no permite dibujar encima sin inyectarse en el juego (algo que SPECS no hace a propósito).
/// </summary>
public partial class FpsOverlay : Window
{
    private const int GWL_EXSTYLE = -20;
    private const int WS_EX_TRANSPARENT = 0x20, WS_EX_TOOLWINDOW = 0x80, WS_EX_LAYERED = 0x80000, WS_EX_NOACTIVATE = 0x08000000, WS_EX_TOPMOST = 0x8;
    private static readonly IntPtr HWND_TOPMOST = new(-1);
    private const uint SWP_NOSIZE = 0x1, SWP_NOMOVE = 0x2, SWP_NOACTIVATE = 0x10, SWP_SHOWWINDOW = 0x40;

    [DllImport("user32.dll")] private static extern int GetWindowLong(IntPtr h, int i);
    [DllImport("user32.dll")] private static extern int SetWindowLong(IntPtr h, int i, int v);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint f);
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();

    private IntPtr _hwnd;
    private System.Windows.Forms.Screen? _lastScreen;

    public FpsOverlay()
    {
        InitializeComponent();
        SourceInitialized += (_, _) =>
        {
            _hwnd = new WindowInteropHelper(this).Handle;
            SetWindowLong(_hwnd, GWL_EXSTYLE, GetWindowLong(_hwnd, GWL_EXSTYLE) | WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW | WS_EX_LAYERED | WS_EX_NOACTIVATE | WS_EX_TOPMOST);
            Reposition();
        };
        SizeChanged += (_, _) => Reposition();
    }

    /// <summary>Coloca el contador en la esquina elegida del monitor del programa en primer plano.</summary>
    public void Reposition()
    {
        if (_hwnd == IntPtr.Zero || DataContext is not FpsViewModel vm) return;
        try
        {
            var fg = GetForegroundWindow();
            var screen = fg != IntPtr.Zero ? System.Windows.Forms.Screen.FromHandle(fg) : System.Windows.Forms.Screen.PrimaryScreen!;
            _lastScreen = screen;
            var b = screen.Bounds;   // límites completos (los juegos en pantalla completa tapan la barra de tareas)
            var src = PresentationSource.FromVisual(this);
            double sx = 1, sy = 1;
            if (src?.CompositionTarget is { } ct) { sx = ct.TransformFromDevice.M11; sy = ct.TransformFromDevice.M22; }
            const double margin = 10;
            double left = vm.Corner == "Arriba a la derecha" ? b.Right * sx - ActualWidth - margin : b.Left * sx + margin;
            double top = b.Top * sy + margin;
            if (Math.Abs(Left - left) > 0.5) Left = left;
            if (Math.Abs(Top - top) > 0.5) Top = top;
        }
        catch (Exception ex) { Log.Once("FPS overlay position", ex); }
    }

    /// <summary>Lo llama el temporizador: lo mantiene encima del juego y en el monitor correcto.</summary>
    public void KeepOnTop()
    {
        if (_hwnd == IntPtr.Zero) return;
        try
        {
            var fg = GetForegroundWindow();
            if (fg != IntPtr.Zero && fg != _hwnd)
            {
                var scr = System.Windows.Forms.Screen.FromHandle(fg);
                if (_lastScreen is null || scr.DeviceName != _lastScreen.DeviceName) Reposition();
            }
            SetWindowPos(_hwnd, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_SHOWWINDOW);
        }
        catch (Exception ex) { Log.Once("FPS overlay on top", ex); }
    }
}
