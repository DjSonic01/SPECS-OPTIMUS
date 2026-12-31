using System.ComponentModel;
using System.Windows;
using System.Windows.Interop;
using Specs.Core;
using Specs.Models;
using Specs.Services;

namespace Specs.Views;

/// <summary>Versión nueva: novedades, avance y errores. También informa cómo terminó una actualización.</summary>
public partial class UpdateWindow : Window
{
    private static UpdateWindow? _open;
    private readonly UpdateService _updates = UpdateService.Instance;
    private string? _result;   // página de la versión, cuando la ventana informa un resultado
    private string _said = "";

    private UpdateWindow()
    {
        InitializeComponent();
        AccessibleNames.Translate(this);
        _updates.PropertyChanged += Changed;
        Closed += (_, _) =>
        {
            _updates.PropertyChanged -= Changed;
            if (_open == this) _open = null;
        };
        // La cruz y Alt+F4 valen como «Más tarde»; que se cierre el programa, no.
        SourceInitialized += (_, _) => HwndSource.FromHwnd(new WindowInteropHelper(this).Handle)?.AddHook(
            (IntPtr _, int msg, IntPtr wp, IntPtr _, ref bool _) =>
            {
                if (msg == 0x0112 && (wp.ToInt64() & 0xFFF0) == 0xF060 && _result is null && !_updates.IsDownloading) _updates.Later();
                return IntPtr.Zero;
            });
        // El foco empieza en el botón seguro: Intro sin querer no actualiza.
        Loaded += (_, _) => (LaterButton.IsVisible ? LaterButton : CancelButton).Focus();
    }

    /// <summary>Abre (o trae al frente) la versión nueva disponible.</summary>
    public static void Open()
    {
        var w = _open;
        if (w is { _result: not null }) { w.Close(); w = null; }
        if (w is null)
        {
            // Sin datos todavía (la versión se conoce de una vez anterior): se consulta ahora.
            if (UpdateService.Instance.Info is null) _ = UpdateService.Instance.CheckAsync(manual: true);
            w = _open = new UpdateWindow();
            w.Draw();
        }
        Present(w);
        UpdateService.Instance.Seen();
    }

    public static void ShowResult(string title, string detail, string page)
    {
        _open?.Close();
        var w = _open = new UpdateWindow { _result = page };
        w.Heading.Text = title;
        w.Versions.Text = detail;
        w.Draw();
        Present(w);
    }

    private static void Present(Window w)
    {
        if (!w.IsVisible && Application.Current.MainWindow is { IsVisible: true, WindowState: not WindowState.Minimized } owner)
        {
            w.Owner = owner;
            w.WindowStartupLocation = WindowStartupLocation.CenterOwner;
        }
        w.Show();
        w.Activate();
    }

    private void Changed(object? sender, PropertyChangedEventArgs e) => Draw();

    private void Draw()
    {
        static Visibility Visible(bool b) => b ? Visibility.Visible : Visibility.Collapsed;
        Title = L.T("Actualización de SPECS OPTIMUS");
        LaterButton.IsCancel = false;
        CancelButton.IsCancel = false;
        if (_result is not null)
        {
            Details.Visibility = Bar.Visibility = Status.Visibility = Visible(false);
            UpdateButton.Visibility = SkipButton.Visibility = CancelButton.Visibility = Visible(false);
            NotesButton.Visibility = Visible(true);
            Versions.Visibility = Visible(Versions.Text.Length > 0);
            LaterButton.Content = L.T("Cerrar");
            AutomationName(LaterButton);
            LaterButton.IsCancel = true;
            return;
        }
        var info = _updates.Info;
        bool downloading = _updates.IsDownloading, busy = _updates.IsBusy;
        Heading.Text = info is null ? L.T("Actualizaciones") : L.F("Hay una versión nueva: {0}", UpdateRules.Text(info.Version));
        Versions.Text = L.F("Tenés la {0}.", AppInfo.Version)
            + (info is { Size: > 0 } ? " " + L.F("Descarga: {0}.", Format.Bytes((ulong)info.Size)) : "");
        Details.Visibility = Visible(info is not null);
        if (info is not null)
        {
            var notes = UpdateRules.NotesFor(info.Notes, L.Lang);
            notes = notes.Length > 0 ? notes : L.T("Esta versión no trae notas.");
            if (Notes.Text != notes) Notes.Text = notes;
        }
        Warning.Visibility = Visible(_updates.CanInstallHere);
        Bar.Visibility = Visible(downloading);
        Bar.Value = _updates.Progress;
        NotesButton.Visibility = Visible(false);
        UpdateButton.Content = _updates.UpdateButtonText;
        AutomationName(UpdateButton);
        UpdateButton.Visibility = Visible(info is not null && !downloading);
        UpdateButton.IsEnabled = !busy;
        SkipButton.Visibility = Visible(info is not null && !busy);
        CancelButton.Visibility = Visible(downloading);
        LaterButton.Visibility = Visible(!downloading);
        (downloading ? CancelButton : LaterButton).IsCancel = true;   // Escape
        if (downloading && !CancelButton.IsKeyboardFocused && IsLoaded) CancelButton.Focus();

        // Sin repetir abajo lo que ya dice el título.
        Status.Visibility = Visible(_updates.Message.Length > 0 && _updates.Message != Heading.Text);
        if (_said != _updates.Message)
        {
            Status.Text = _said = _updates.Message;
            AccessibleNames.Announce(Status);
        }
    }

    private static void AutomationName(System.Windows.Controls.Button b)
        => System.Windows.Automation.AutomationProperties.SetName(b, (string)b.Content);

    private async void Update_Click(object sender, RoutedEventArgs e) => await _updates.UpdateNowAsync();

    private void Notes_Click(object sender, RoutedEventArgs e) => Links.Open(_result ?? UpdateRules.ReleasesUrl);

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        _updates.Cancel();
        LaterButton.Visibility = Visibility.Visible;
        LaterButton.Focus();
    }

    private void Skip_Click(object sender, RoutedEventArgs e) { _updates.Skip(); Close(); }

    private void Later_Click(object sender, RoutedEventArgs e)
    {
        if (_result is null) _updates.Later();
        Close();
    }
}
