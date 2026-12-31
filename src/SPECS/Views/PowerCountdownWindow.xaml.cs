using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Specs.Core;
using Specs.Services;

namespace Specs.Views;

/// <summary>Abandoned: se cerró sin que el usuario cancelara (salir de SPECS o de la sesión).</summary>
public enum CountdownEnd { Run, Cancel, Late, Postponed, Abandoned }

/// <summary>Aviso con cuenta regresiva propia, antes de cualquier acción de energía.</summary>
public partial class PowerCountdownWindow : Window
{
    private readonly int _seconds;
    private readonly bool _test;
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(250) };
    private readonly EventWaitHandle _cancel = PowerFlow.CancelSignal();
    private DateTime _end, _lastTick, _lastCheck;
    private bool _finished, _closing, _userClose;
    private int _announced = -1;

    public event Action<CountdownEnd>? Finished;
    /// <summary>Deja programado el posterior; false si no se pudo (la cuenta sigue).</summary>
    public Func<int, bool>? Postpone;
    /// <summary>Si devuelve false (el plan se canceló en otro lado), el aviso se cancela.</summary>
    public Func<bool>? StillValid;

    public PowerCountdownWindow(PowerAction action, int seconds, bool test)
    {
        InitializeComponent();
        _seconds = seconds;
        _test = test;
        Title = L.T(test ? "Prueba del aviso" : "Apagado programado");
        WhatText.Text = L.T(PowerText.Warning(action));
        AccessibleNames.Translate(this);   // nombres para lectores de pantalla

        _timer.Tick += (_, _) => Tick();
        Loaded += (_, _) =>
        {
            CancelButton.Focus();   // el botón seguro: Intro o la barra espaciadora sin querer no apagan
            _announced = -1;        // el primer aviso se repite con la ventana ya abierta, si no el lector no lo oye
            Draw((int)Math.Ceiling(Math.Max(0, (_end - DateTime.UtcNow).TotalSeconds)));
        };
        // La cruz y Alt+F4 son el usuario; cualquier otro cierre es SPECS o la sesión que terminan.
        Closing += (_, e) =>
        {
            // Si cancelar pide contraseña, la cruz no cierra: pide.
            if (_userClose && !_finished && AsksToCancel)
            {
                _userClose = false;
                e.Cancel = true;
                Dispatcher.BeginInvoke(() => Guard(true, () => Finish(CountdownEnd.Cancel)));
                return;
            }
            _closing = true;
            Finish(_userClose ? CountdownEnd.Cancel : CountdownEnd.Abandoned);
        };
        SourceInitialized += (_, _) => HwndSource.FromHwnd(new WindowInteropHelper(this).Handle)?.AddHook(
            (IntPtr _, int msg, IntPtr wp, IntPtr _, ref bool _) =>
            {
                if (msg == 0x0112 && (wp.ToInt64() & 0xFFF0) == 0xF060) _userClose = true; // WM_SYSCOMMAND, SC_CLOSE
                return IntPtr.Zero;
            });
        Restart(DateTime.UtcNow);
        _timer.Start();
    }

    /// <summary>Cancela desde afuera.</summary>
    public void Cancel() => Finish(CountdownEnd.Cancel);

    private void Restart(DateTime now)
    {
        _end = now.AddSeconds(_seconds);
        _lastTick = now;
        _announced = -1;
        Draw(_seconds);
    }

    private void Tick()
    {
        if (_finished) return;
        var now = DateTime.UtcNow;
        var gap = now - _lastTick;
        _lastTick = now;
        if (_cancel.WaitOne(0)) { Finish(CountdownEnd.Cancel); return; }
        if (StillValid is not null && now - _lastCheck > TimeSpan.FromSeconds(1))
        {
            _lastCheck = now;
            if (!StillValid()) { Finish(CountdownEnd.Cancel); return; }
        }
        // El equipo estuvo suspendido (o trabado): no se ejecuta de golpe.
        bool slept = gap > TimeSpan.FromSeconds(10);
        if (slept && now - _end > TimeSpan.FromMinutes(5)) { Finish(CountdownEnd.Late); return; }
        if (slept) { Restart(now); return; }
        int left = (int)Math.Ceiling((_end - now).TotalSeconds);
        if (left > 0) { Draw(left); return; }
        if (!_test) { Finish(CountdownEnd.Run); return; }
        EndTest();
    }

    private void EndTest()
    {
        _timer.Stop();
        Draw(0);
        Say(HintText.Text = L.T("Era una prueba: no se hizo nada."));
        Actions.Visibility = Visibility.Collapsed;
        CloseButton.Visibility = Visibility.Visible;
        CloseButton.IsCancel = true;
        CloseButton.Focus();
    }

    private void Draw(int left)
    {
        SecondsText.Text = left >= 60 ? $"{left / 60}:{left % 60:00}" : left.ToString();
        UnitText.Text = L.T(left >= 60 ? "minutos" : "segundos");
        double f = Math.Clamp((double)left / _seconds, 0, 0.9999);
        const double r = 71, c = 75; // radio al centro del trazo del anillo
        double a = f * 2 * Math.PI;
        var figure = new PathFigure { StartPoint = new Point(c, c - r) };
        figure.Segments.Add(new ArcSegment(new Point(c + r * Math.Sin(a), c - r * Math.Cos(a)), new Size(r, r), 0, f > 0.5, SweepDirection.Clockwise, true));
        Ring.Data = left > 0 ? new PathGeometry(new[] { figure }) : null;

        AutomationProperties.SetName(SecondsText, $"{L.T("Tiempo restante")}: {SecondsText.Text} {UnitText.Text}");

        // Anuncio para lectores de pantalla: al empezar, cada minuto y, en el último, cada 10 s.
        if (_announced >= 0 && (left % (left > 60 ? 60 : 10) != 0 || left == _announced || left == 0)) return;
        var rest = left > 60 ? L.F("faltan {0}", PowerPhrases.Left(TimeSpan.FromSeconds(left))) : L.F("Quedan {0} segundos.", left);
        Say(_announced < 0 ? $"{WhatText.Text} {rest}" : rest);
        _announced = left;
    }

    private void Say(string text)
    {
        Announce.Text = text;
        AccessibleNames.Announce(Announce);
    }

    private void Finish(CountdownEnd end)
    {
        if (_finished) return;
        _finished = true;
        _timer.Stop();
        _cancel.Dispose();
        if (!_closing) Hide();   // antes de actuar: el aviso no queda a la vista al bloquear o suspender
        Finished?.Invoke(end);
        Dispatcher.BeginInvoke(Close);   // diferido: Finish también se llama desde Closing
    }

    /// <summary>La prueba del aviso no hace nada: nunca pide.</summary>
    private bool AsksToCancel => !_test && PowerLock.AlsoCountdown;

    /// <summary>Mientras se escribe la contraseña la cuenta sigue; si ya terminó, lo pedido no se hace.</summary>
    private void Guard(bool ask, Action then)
    {
        if (!ask) { then(); return; }
        PowerLock.Require(() => { if (!_finished) then(); }, beside: this);
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => Guard(AsksToCancel, () => Finish(CountdownEnd.Cancel));

    private void Now_Click(object sender, RoutedEventArgs e)
    {
        if (_test) { _end = DateTime.UtcNow; return; }
        Guard(true, () => Finish(CountdownEnd.Run));   // hacerlo antes es hacer una acción ahora
    }

    private void Postpone_Click(object sender, RoutedEventArgs e)
    {
        if (_test) { EndTest(); return; }
        int minutes = int.Parse((string)((Button)sender).Tag);
        Guard(AsksToCancel, () =>
        {
            if (Postpone?.Invoke(minutes) == true) Finish(CountdownEnd.Postponed);
            else Say(HintText.Text = L.T("No se pudo posponer: la cuenta sigue."));
        });
    }
}
