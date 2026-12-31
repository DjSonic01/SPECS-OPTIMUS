using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using Specs.Core;
using Specs.ViewModels;

namespace Specs.Views;

public partial class DesktopWidget : Window
{
    private const int WM_WINDOWPOSCHANGING = 0x0046;
    private const int GWL_EXSTYLE = -20;
    private const int GWLP_HWNDPARENT = -8;
    private const int WS_EX_TOOLWINDOW = 0x00000080;
    private const int WS_EX_NOACTIVATE = 0x08000000;
    private const uint SWP_NOSIZE = 0x0001, SWP_NOMOVE = 0x0002, SWP_NOZORDER = 0x0004, SWP_NOACTIVATE = 0x0010, SWP_SHOWWINDOW = 0x0040;
    private static readonly IntPtr HWND_BOTTOM = new(1);

    [StructLayout(LayoutKind.Sequential)]
    private struct WINDOWPOS { public IntPtr hwnd, hwndInsertAfter; public int x, y, cx, cy; public uint flags; }

    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [DllImport("user32.dll")] private static extern int GetWindowLong(IntPtr h, int idx);
    [DllImport("user32.dll")] private static extern int SetWindowLong(IntPtr h, int idx, int val);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] private static extern IntPtr SetWindowLongPtr(IntPtr h, int idx, IntPtr val);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] private static extern IntPtr GetWindowLongPtr(IntPtr h, int idx);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr FindWindow(string? cls, string? name);
    [DllImport("user32.dll")] private static extern bool IsWindow(IntPtr h);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr h, int cmd);

    private IntPtr _hwnd;
    private IntPtr _desktopOwner;
    private bool _resizing;
    [DllImport("user32.dll")] private static extern bool GetCursorPos(out PointInt p);
    [StructLayout(LayoutKind.Sequential)] private struct PointInt { public int X, Y; }

    private WidgetViewModel? Vm => DataContext as WidgetViewModel;

    public DesktopWidget(IWidgetConfig s)
    {
        InitializeComponent();
        WindowStartupLocation = WindowStartupLocation.Manual;
        if (!double.IsNaN(s.WidgetLeft) && !double.IsNaN(s.WidgetTop))
        {
            Left = s.WidgetLeft;
            Top = s.WidgetTop;
        }
        else
        {
            Left = SystemParameters.WorkArea.Right - 310;
            Top = SystemParameters.WorkArea.Top + 40;
        }
        SourceInitialized += OnSourceInitialized;
        Loaded += (_, _) => ClampToScreen();
        SizeChanged += (_, _) => { if (IsLoaded && !_resizing) ClampToScreen(); };   // al estirar, se acomoda recién al soltar
        Menu.Opened += (_, _) => SyncMenu();
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged += OnDisplayChanged;
        Closed += (_, _) => Microsoft.Win32.SystemEvents.DisplaySettingsChanged -= OnDisplayChanged;
        DataContextChanged += (_, e) =>
        {
            if (e.NewValue is WidgetViewModel vm)
            {
                ApplyShadow(vm);
                vm.PropertyChanged += (_, p) =>
                {
                    if (p.PropertyName == nameof(WidgetViewModel.CanResize) && !vm.CanResize) Grip.Visibility = Visibility.Collapsed;
                    if (p.PropertyName == nameof(WidgetViewModel.ShadowOpacity)) ApplyShadow(vm);
                    if (p.PropertyName == nameof(WidgetViewModel.Scale) && !_resizing) Dispatcher.BeginInvoke(ClampToScreen, DispatcherPriority.Background);
                };
            }
        };
    }

    private void ApplyShadow(WidgetViewModel vm)
    {
        if (Resources["TextShadow"] is System.Windows.Media.Effects.DropShadowEffect fx && !fx.IsFrozen)
            fx.Opacity = vm.ShadowOpacity;
    }

    private void OnDisplayChanged(object? sender, EventArgs e) => Dispatcher.BeginInvoke(ClampToScreen);

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        _hwnd = new WindowInteropHelper(this).Handle;
        SetWindowLong(_hwnd, GWL_EXSTYLE, GetWindowLong(_hwnd, GWL_EXSTYLE) | WS_EX_TOOLWINDOW);
        HwndSource.FromHwnd(_hwnd)?.AddHook(WndProc);
        ApplyMode();
    }

    /// <summary>Aplica el modo: "sobre el escritorio" (anclado al escritorio) o "siempre encima".</summary>
    public void ApplyMode()
    {
        bool top = Vm?.IsTopmost == true;
        Topmost = top;
        if (_hwnd == IntPtr.Zero) return;
        int ex = GetWindowLong(_hwnd, GWL_EXSTYLE);
        SetWindowLong(_hwnd, GWL_EXSTYLE, top ? ex & ~WS_EX_NOACTIVATE : ex | WS_EX_NOACTIVATE);

        if (top)
        {
            SetWindowLongPtr(_hwnd, GWLP_HWNDPARENT, IntPtr.Zero);
            _desktopOwner = IntPtr.Zero;
        }
        else
        {
            AttachToDesktop();
        }
    }

    /// <summary>
    /// El widget pasa a ser "propiedad" de la ventana del escritorio (Progman). Así queda siempre por encima del
    /// fondo de pantalla, por debajo de las demás ventanas, y no desaparece cuando el Explorador reordena el
    /// escritorio (cambio de fondo, Win+D, etc.).
    /// </summary>
    private void AttachToDesktop()
    {
        var progman = FindWindow("Progman", null);
        if (progman != IntPtr.Zero && progman != _desktopOwner)
        {
            SetWindowLongPtr(_hwnd, GWLP_HWNDPARENT, progman);
            _desktopOwner = progman;
        }
        SetWindowPos(_hwnd, HWND_BOTTOM, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
    }

    /// <summary>Lo llama un vigilante cada 5 s: re-ancla al escritorio, lo vuelve a mostrar y lo mantiene en pantalla.</summary>
    public void EnsureOnDesktop()
    {
        if (_hwnd == IntPtr.Zero) return;
        if (Vm?.IsTopmost != true)
        {
            if (_desktopOwner == IntPtr.Zero || !IsWindow(_desktopOwner) || FindWindow("Progman", null) != _desktopOwner)
                AttachToDesktop();
        }
        if (!IsWindowVisible(_hwnd) || IsIconic(_hwnd) || !IsVisible)
        {
            Show();
            ShowWindow(_hwnd, 4 /* SW_SHOWNOACTIVATE */);
            if (Vm?.IsTopmost != true) SetWindowPos(_hwnd, HWND_BOTTOM, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_SHOWWINDOW);
        }
        ClampToScreen();
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WM_WINDOWPOSCHANGING && Vm?.IsTopmost != true)
        {
            var pos = Marshal.PtrToStructure<WINDOWPOS>(lParam);
            pos.hwndInsertAfter = HWND_BOTTOM;
            pos.flags &= ~SWP_NOZORDER;
            Marshal.StructureToPtr(pos, lParam, false);
        }
        return IntPtr.Zero;
    }

    /// <summary>Mantiene el widget completo dentro del área visible del monitor donde está.</summary>
    public void ClampToScreen()
    {
        if (_hwnd == IntPtr.Zero || ActualWidth <= 0) return;
        var screen = System.Windows.Forms.Screen.FromHandle(_hwnd);
        var wa = screen.WorkingArea;
        var src = PresentationSource.FromVisual(this);
        double sx = 1, sy = 1;
        if (src?.CompositionTarget is { } ct) { sx = ct.TransformFromDevice.M11; sy = ct.TransformFromDevice.M22; }
        double left = wa.Left * sx, top = wa.Top * sy, right = wa.Right * sx, bottom = wa.Bottom * sy;

        double w = ActualWidth, h = ActualHeight;
        double nl = Math.Max(left, Math.Min(Left, right - w));
        double nt = Math.Max(top, Math.Min(Top, bottom - h));
        if (Math.Abs(nl - Left) > 0.5 || Math.Abs(nt - Top) > 0.5) { Left = nl; Top = nt; }
        Vm?.SavePosition(Left, Top);
    }

    // ---------------- menú ----------------

    private bool _menuBuilt;

    private void SyncMenu()
    {
        if (Vm is null) return;
        if (!_menuBuilt)
        {
            _menuBuilt = true;
            // Una entrada por unidad (C:, D:, …) debajo de «Disco (total)».
            int idx = Menu.Items.IndexOf(MiDisk);
            foreach (var o in Vm.Options.Where(o => o.Name.StartsWith("Disco ")))
            {
                var mi = new MenuItem { Header = L.F("Actividad {0}", L.T(o.Name)), Tag = o.Name, IsCheckable = true, StaysOpenOnClick = true };
                mi.Click += Toggle_Click;
                Menu.Items.Insert(++idx, mi);
            }
            foreach (var opt in Core.DriveSort.Options)
            {
                var mi = new MenuItem { Header = opt, Tag = opt, IsCheckable = true };
                mi.Click += (s2, _) => { if (Vm is not null && s2 is MenuItem { Tag: string t }) Vm.DiskSort = t; };
                MiDiskSort.Items.Add(mi);
            }
        }
        foreach (var mi in MiDiskSort.Items.OfType<MenuItem>()) mi.IsChecked = (string)mi.Tag == Vm.DiskSort;
        foreach (var item in Menu.Items.OfType<MenuItem>())
            if (item.Tag is string key)
                item.IsChecked = Vm.Options.FirstOrDefault(o => o.Name == key)?.IsOn == true;
        MiDesktop.IsChecked = !Vm.IsTopmost;
        MiTop.IsChecked = Vm.IsTopmost;
        MiLock.IsChecked = Vm.IsLocked;
        MiSize.IsEnabled = Vm.CanResize;
        MiSize.Header = Vm.CanResize ? "Tamaño" : "Tamaño (bloqueado)";
    }

    private void Toggle_Click(object sender, RoutedEventArgs e)
    {
        if (sender is MenuItem { Tag: string key } mi && Vm?.Options.FirstOrDefault(o => o.Name == key) is { } opt)
            opt.IsOn = mi.IsChecked;
    }

    private void Desktop_Click(object sender, RoutedEventArgs e) { if (Vm is not null) Vm.IsTopmost = false; SyncMenu(); }
    private void Top_Click(object sender, RoutedEventArgs e) { if (Vm is not null) Vm.IsTopmost = true; SyncMenu(); }
    private void Lock_Click(object sender, RoutedEventArgs e) { if (Vm is not null) Vm.IsLocked = !Vm.IsLocked; SyncMenu(); }

    private static double Num(object sender) => double.Parse((string)((MenuItem)sender).Tag, System.Globalization.CultureInfo.InvariantCulture);
    private void Opacity_Click(object sender, RoutedEventArgs e) { if (Vm is not null) Vm.WidgetOpacity = Num(sender); }
    private void Corner_Click(object sender, RoutedEventArgs e) { if (Vm is not null) Vm.CornerValue = Num(sender); }
    private void Scale_Click(object sender, RoutedEventArgs e) { if (Vm is { CanResize: true }) Vm.Scale = Num(sender); }
    private void Style_Click(object sender, RoutedEventArgs e) { if (sender is MenuItem { Tag: string t } && Vm is not null) Vm.ChartStyle = t; }
    private void Contrast_Click(object sender, RoutedEventArgs e) { if (sender is MenuItem { Tag: string t } && Vm is not null) Vm.Contrast = t; }

    private void MoreOptions_Click(object sender, RoutedEventArgs e)
    {
        if (Application.Current.MainWindow?.DataContext is MainViewModel main)
        {
            App.Tray?.ShowWindow();
            var item = main.NavItems.FirstOrDefault(n => n.Name == "Widget");
            if (item is not null) main.SelectedNav = item;
        }
    }

    private void Gear_Click(object sender, RoutedEventArgs e)
    {
        Menu.PlacementTarget = sender as UIElement;
        Menu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
        Menu.IsOpen = true;
    }

    // ---------------- mover ----------------

    private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (Vm is { IsLocked: true } || e.OriginalSource is System.Windows.Controls.Primitives.Thumb) return;
        try { DragMove(); } catch (InvalidOperationException) { /* el botón ya se había soltado */ }
        ClampToScreen();
    }

    // ---------------- agarradera de tamaño ----------------

    private void Window_MouseEnter(object sender, MouseEventArgs e)
    {
        // la agarradera aparece apenas el cursor entra al widget
        if (Vm?.CanResize == true) Grip.Visibility = Visibility.Visible;
    }

    private void Window_MouseLeave(object sender, MouseEventArgs e)
    {
        if (!_resizing) Grip.Visibility = Visibility.Collapsed;
    }

    // Estirar desde la esquina: se calcula con la posición absoluta del cursor en la pantalla (no con el desplazamiento
    // que informa la agarradera, que se mueve junto con el widget y provocaba temblores). La esquina sigue al cursor
    // y el widget crece o se achica en proporción, como mucho una vez por cuadro de pantalla.
    private double _dragScale, _startScale, _startW, _startH;
    private PointInt _startCursor;
    private bool _applyQueued;

    private void Grip_DragStarted(object sender, System.Windows.Controls.Primitives.DragStartedEventArgs e)
    {
        _resizing = true;
        _dragScale = _startScale = Vm?.Scale ?? 1;
        _startW = Math.Max(ActualWidth, 50);
        _startH = Math.Max(ActualHeight, 50);
        GetCursorPos(out _startCursor);
    }

    private void Grip_DragDelta(object sender, System.Windows.Controls.Primitives.DragDeltaEventArgs e)
    {
        if (Vm is not { CanResize: true }) return;
        if (!GetCursorPos(out var now)) return;
        var dpi = System.Windows.Media.VisualTreeHelper.GetDpi(this);
        double dx = (now.X - _startCursor.X) / dpi.DpiScaleX, dy = (now.Y - _startCursor.Y) / dpi.DpiScaleY;
        // proyección del movimiento sobre la diagonal del widget: avanza o retrocede la esquina sin deformar
        double factor = 1 + (dx * _startW + dy * _startH) / (_startW * _startW + _startH * _startH);
        double target = Math.Round(Math.Clamp(_startScale * factor, 0.5, 3), 2);
        if (Math.Abs(target - _dragScale) < 0.01) return;
        _dragScale = target;
        if (_applyQueued) return;
        _applyQueued = true;
        Dispatcher.BeginInvoke(() => { _applyQueued = false; if (Vm is { } vm) vm.Scale = _dragScale; }, DispatcherPriority.Render);
    }

    private void Grip_DragCompleted(object sender, System.Windows.Controls.Primitives.DragCompletedEventArgs e)
    {
        if (Vm is { } vm && Math.Abs(vm.Scale - _dragScale) >= 0.005) vm.Scale = _dragScale;
        _resizing = false;
        ClampToScreen();
        if (!IsMouseOver) Grip.Visibility = Visibility.Collapsed;
    }
}
