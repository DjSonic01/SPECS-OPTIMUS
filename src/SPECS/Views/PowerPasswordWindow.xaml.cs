using System.Windows;
using System.Windows.Threading;
using Specs.Core;
using Specs.Services;

namespace Specs.Views;

/// <summary>Pide la contraseña de Apagado programado. Accepted dice si se escribió bien.</summary>
public partial class PowerPasswordWindow : Window
{
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(1) };
    private readonly Window? _beside;
    private bool _busy, _closed;

    public bool Accepted { get; private set; }

    public PowerPasswordWindow(Window? beside = null)
    {
        InitializeComponent();
        _beside = beside;
        var main = Application.Current.MainWindow as MainWindow;
        if (beside is { IsVisible: true })
        {
            Owner = beside;
            WindowStartupLocation = WindowStartupLocation.Manual;
        }
        else if (main is { IsVisible: true, WindowState: not WindowState.Minimized })
        {
            Owner = main;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
        }
        AccessibleNames.Translate(this);
        _timer.Tick += (_, _) => Refresh();
        Loaded += (_, _) => { PlaceBeside(); Refresh(); Box.Focus(); };
        Closed += (_, _) => { _closed = true; _timer.Stop(); };
    }

    /// <summary>Al costado de la cuenta regresiva (o abajo si no entra), para no taparla.</summary>
    private void PlaceBeside()
    {
        if (_beside is not { Content: FrameworkElement content } || Owner != _beside) return;
        if (PresentationSource.FromVisual(_beside)?.CompositionTarget is not { } target) return;
        // La posición se toma de lo que está en pantalla: Left y Top de una ventana centrada al abrir pueden no decirla.
        var corner = target.TransformFromDevice.Transform(content.PointToScreen(new Point(0, 0)));
        double width = content.ActualWidth + content.Margin.Left + content.Margin.Right, height = content.ActualHeight + content.Margin.Top + content.Margin.Bottom;
        double left = corner.X - content.Margin.Left, top = corner.Y - content.Margin.Top;
        var area = SystemParameters.WorkArea;
        const double gap = 16;
        if (left + width + gap + ActualWidth <= area.Right) (Left, Top) = (left + width + gap, top);
        else if (left - gap - ActualWidth >= area.Left) (Left, Top) = (left - gap - ActualWidth, top);
        else (Left, Top) = (left, Math.Max(area.Top, Math.Min(top + height + gap, area.Bottom - ActualHeight)));
    }

    /// <summary>Espera por errores y archivo dañado: no se puede probar.</summary>
    private void Refresh()
    {
        var (state, data) = PowerLockStore.Default.Read();
        var left = data is null ? TimeSpan.Zero : PowerLockRules.Remaining(data, DateTime.UtcNow);
        bool damaged = state == PowerLockState.Damaged;
        if (damaged) Show(L.T("El archivo de la contraseña está dañado. Se puede quitar con «Olvidé la contraseña», en Apagado programado."), announce: true);
        else if (left > TimeSpan.Zero) Show(L.F("Demasiados intentos. Probá de nuevo en {0}.", PowerPhrases.Left(left)), announce: !_timer.IsEnabled);
        else if (_timer.IsEnabled) Show("", announce: false);
        _timer.IsEnabled = !damaged && left > TimeSpan.Zero;
        Box.IsEnabled = OkButton.IsEnabled = !damaged && left <= TimeSpan.Zero && !_busy;
    }

    private void Show(string text, bool announce)
    {
        ErrorText.Text = text;
        ErrorText.Visibility = text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        if (announce && text.Length > 0) AccessibleNames.Announce(ErrorText);
    }

    private async void Ok_Click(object sender, RoutedEventArgs e)
    {
        if (_busy || Box.Password.Length == 0) return;
        _busy = true;
        OkButton.IsEnabled = false;
        var password = Box.Password;
        // Derivar la clave tarda a propósito: fuera del hilo de la interfaz, así la cuenta regresiva no se traba.
        var (result, wait) = await Task.Run(() => PowerLockStore.Default.Verify(password, DateTime.UtcNow));
        _busy = false;
        if (_closed) return; // se cerró mientras se comprobaba: no vale
        if (result == PowerLockCheck.Ok) { Accepted = true; Close(); return; }
        Log.Warn($"Energía: contraseña no aceptada ({result}).");
        Box.Clear();
        Refresh();
        if (wait <= TimeSpan.Zero && result != PowerLockCheck.Damaged)
            Show(L.T(result == PowerLockCheck.Failed ? "No se pudo comprobar la contraseña. Probá de nuevo." : "Contraseña incorrecta."), announce: true);
        if (Box.IsEnabled) Box.Focus();
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => Close();
}
