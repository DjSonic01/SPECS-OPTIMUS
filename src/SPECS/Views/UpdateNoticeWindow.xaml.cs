using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Specs.Core;
using Specs.Services;

namespace Specs.Views;

/// <summary>
/// Aviso de versión nueva, abajo a la derecha del monitor de la ventana principal. Queda hasta que se responda y no
/// toma el foco solo. Quién decide cuándo sale es <see cref="UpdateRules.NoticeAction"/>.
/// </summary>
public partial class UpdateNoticeWindow : Window
{
    private static UpdateNoticeWindow? _open;
    private readonly UpdateService _updates = UpdateService.Instance;

    private UpdateNoticeWindow()
    {
        InitializeComponent();
        AccessibleNames.Translate(this);
        Title = L.T("Versión nueva de SPECS OPTIMUS");
        var bg = (TryFindResource("BgBrush") as SolidColorBrush)?.Color
                 ?? (TryFindResource("BgBrush") as GradientBrush)?.GradientStops.FirstOrDefault()?.Color ?? Colors.Black;
        Base.Background = new SolidColorBrush(Color.FromRgb(bg.R, bg.G, bg.B));
        var work = SystemParameters.WorkArea;
        Left = work.Right - Width - 10;
        Top = work.Bottom - 320;
        _updates.PropertyChanged += Changed;
        Closed += (_, _) =>
        {
            _updates.PropertyChanged -= Changed;
            if (_open == this) _open = null;
            NoticeWindow.Arrange();
        };
        Loaded += (_, _) => { Place(); AccessibleNames.Announce(Heading); NoticeWindow.Arrange(); };
        SizeChanged += (_, _) => { Place(); NoticeWindow.Arrange(); };
        DpiChanged += (_, _) => Dispatcher.BeginInvoke(Place);
        Draw();
    }

    public static void Present()
    {
        if (_open is not null || !UpdateService.Instance.HasNotice) return;
        _open = new UpdateNoticeWindow();
        _open.Show();
    }

    public static void Dismiss() => _open?.Close();

    /// <summary>Alto que ocupa abajo en el monitor principal, para que los demás avisos no lo tapen.</summary>
    public static double TakenOnMainScreen
        => _open is { IsLoaded: true } w && SystemParameters.WorkArea.Contains(new Point(w.Left + w.ActualWidth / 2, w.Top + w.ActualHeight / 2))
            ? w.ActualHeight + 10 : 0;

    private void Changed(object? sender, PropertyChangedEventArgs e)
    {
        if (_updates.HasNotice) Draw();
        else Close();
    }

    private void Draw()
    {
        var version = _updates.NoticeVersion;
        bool ready = _updates.State == UpdateState.Ready;
        Heading.Text = ready ? L.F("SPECS OPTIMUS {0} está lista para instalar", version) : L.F("SPECS OPTIMUS {0} está disponible", version);
        Installed.Text = L.F("Tenés la {0}.", AppInfo.Version);
        // Sin consulta todavía (no hay internet) no hay novedades que mostrar.
        var notes = _updates.Info is { } info ? UpdateRules.FirstLines(UpdateRules.NotesFor(info.Notes, L.Lang), 5) : "";
        if (Notes.Text != notes) Notes.Text = notes;
        Notes.Visibility = notes.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        UpdateButton.Content = ready ? L.T("Instalar ahora") : _updates.UpdateButtonText;
        System.Windows.Automation.AutomationProperties.SetName(UpdateButton, (string)UpdateButton.Content);
        UpdateButton.IsEnabled = !_updates.IsBusy;
    }

    private void Place()
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd == IntPtr.Zero || !GetWindowRect(hwnd, out var r)) return;
        var main = Application.Current.MainWindow is { } m ? new WindowInteropHelper(m).Handle : IntPtr.Zero;
        var screen = main != IntPtr.Zero ? System.Windows.Forms.Screen.FromHandle(main) : System.Windows.Forms.Screen.PrimaryScreen;
        if (screen is null) return;
        var work = screen.WorkingArea;   // en píxeles, como el rectángulo de la ventana
        int gap = (int)(10 * VisualTreeHelper.GetDpi(this).DpiScaleX);
        SetWindowPos(hwnd, IntPtr.Zero, work.Right - (r.Right - r.Left) - gap, work.Bottom - (r.Bottom - r.Top) - gap, 0, 0,
            0x0001 /* sin cambiar el tamaño */ | 0x0004 /* sin cambiar el orden */ | 0x0010 /* sin activar */);
    }

    private async void Update_Click(object sender, RoutedEventArgs e)
    {
        UpdateWindow.Open();   // cierra este aviso
        await _updates.UpdateNowAsync();
    }

    private void Notes_Click(object sender, RoutedEventArgs e) => UpdateWindow.Open();
    private void Later_Click(object sender, RoutedEventArgs e) => _updates.Later();
    private void Skip_Click(object sender, RoutedEventArgs e) => _updates.Skip();
    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    [StructLayout(LayoutKind.Sequential)] private struct Rect32 { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hwnd, out Rect32 rect);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
}
