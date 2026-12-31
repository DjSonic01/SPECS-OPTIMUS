using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Specs.Services;

namespace Specs.Views;

/// <summary>
/// Aviso propio en la esquina inferior derecha, para cuando no hay ícono en la bandeja. No toma el foco,
/// se cierra solo a los 8 segundos (no mientras el mouse esté encima) y se apilan hasta 3.
/// Con el teclado, los avisos se leen desde la campana de la ventana principal.
/// </summary>
public partial class NoticeWindow : Window
{
    private const int MaxVisible = 3, Gap = 10;
    private static readonly List<NoticeWindow> Open = new();   // del más viejo al más nuevo
    private readonly NoticeItem _item;
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(8) };

    private NoticeWindow(NoticeItem item)
    {
        InitializeComponent();
        AccessibleNames.Translate(this);
        _item = item;
        Glyph.Text = item.Glyph;
        TitleText.Text = item.Title;
        BodyText.Text = item.Text;
        var bg = (TryFindResource("BgBrush") as SolidColorBrush)?.Color
                 ?? (TryFindResource("BgBrush") as GradientBrush)?.GradientStops.FirstOrDefault()?.Color ?? Colors.Black;
        Base.Background = new SolidColorBrush(Color.FromRgb(bg.R, bg.G, bg.B));

        _timer.Tick += (_, _) => Close();
        MouseEnter += (_, _) => _timer.Stop();
        MouseLeave += (_, _) => _timer.Start();
        Loaded += (_, _) => { Arrange(); _timer.Start(); AccessibleNames.Announce(TitleText); };
        SizeChanged += (_, _) => Arrange();
        Closed += (_, _) => { _timer.Stop(); Open.Remove(this); Arrange(); };
        SourceInitialized += (_, _) =>
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            SetWindowLong(hwnd, GWL_EXSTYLE, GetWindowLong(hwnd, GWL_EXSTYLE) | WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW);
            HwndSource.FromHwnd(hwnd)?.AddHook((IntPtr _, int msg, IntPtr _, IntPtr _, ref bool handled) =>
            {
                if (msg != WM_MOUSEACTIVATE) return IntPtr.Zero;
                handled = true;
                return MA_NOACTIVATE;   // un clic tampoco le quita el foco a lo que se esté usando
            });
        };
    }

    public static void Present(NoticeItem item)
    {
        while (Open.Count >= MaxVisible) { var old = Open[0]; Open.RemoveAt(0); old.Close(); }
        var w = new NoticeWindow(item);
        Open.Add(w);
        var work = SystemParameters.WorkArea;   // monitor principal
        w.Left = work.Right - w.Width - Gap;
        w.Top = work.Bottom;
        w.Show();
    }

    /// <summary>Se apilan desde abajo, por encima del aviso de versión nueva si está en la misma esquina.</summary>
    internal static void Arrange()
    {
        var work = SystemParameters.WorkArea;
        double bottom = work.Bottom - Gap - UpdateNoticeWindow.TakenOnMainScreen;
        for (int i = Open.Count - 1; i >= 0; i--)
        {
            var w = Open[i];
            w.Left = work.Right - w.Width - Gap;
            w.Top = bottom - w.ActualHeight;
            bottom = w.Top - Gap;
        }
    }

    private void Card_Click(object sender, MouseButtonEventArgs e)
    {
        Close();
        NoticeService.Instance.Open(_item);
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    /// <summary>Hay algo a pantalla completa (un juego o una presentación): no se muestra nada encima.</summary>
    public static bool GameInFullScreen()
    {
        try
        {
            // 2 = programa a pantalla completa, 3 = Direct3D a pantalla completa, 4 = presentación
            if (SHQueryUserNotificationState(out int state) == 0 && state is 2 or 3 or 4) return true;
            var hwnd = GetForegroundWindow();
            if (hwnd == IntPtr.Zero || hwnd == GetShellWindow() || hwnd == GetDesktopWindow()) return false;
            GetWindowThreadProcessId(hwnd, out int pid);
            if (pid == Environment.ProcessId) return false;
            if ((GetWindowLong(hwnd, GWL_STYLE) & WS_CAPTION) == WS_CAPTION || !GetWindowRect(hwnd, out var r)) return false;
            var screen = System.Windows.Forms.Screen.FromHandle(hwnd).Bounds;
            return r.Left <= screen.Left && r.Top <= screen.Top && r.Right >= screen.Right && r.Bottom >= screen.Bottom;
        }
        catch { return false; }
    }

    private const int GWL_STYLE = -16, GWL_EXSTYLE = -20, WS_CAPTION = 0x00C00000;
    private const int WS_EX_TOOLWINDOW = 0x80, WS_EX_NOACTIVATE = 0x08000000;
    private const int WM_MOUSEACTIVATE = 0x21, MA_NOACTIVATE = 3;
    [StructLayout(LayoutKind.Sequential)] private struct Rect32 { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll")] private static extern int GetWindowLong(IntPtr hwnd, int index);
    [DllImport("user32.dll")] private static extern int SetWindowLong(IntPtr hwnd, int index, int value);
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern IntPtr GetShellWindow();
    [DllImport("user32.dll")] private static extern IntPtr GetDesktopWindow();
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hwnd, out Rect32 rect);
    [DllImport("user32.dll")] private static extern int GetWindowThreadProcessId(IntPtr hwnd, out int pid);
    [DllImport("shell32.dll")] private static extern int SHQueryUserNotificationState(out int state);
}
