using System.Windows;
using Specs.Core;
using Specs.ViewModels;
using WinForms = System.Windows.Forms;

namespace Specs.Services;

/// <summary>Ícono de SPECS en la bandeja de notificaciones (junto al reloj).</summary>
public sealed class TrayService : IDisposable
{
    private readonly Window _window;
    private readonly MainViewModel _vm;
    private WinForms.NotifyIcon? _icon;
    private WinForms.ToolStripMenuItem? _widgetItem;
    private bool _exiting;
    private Action? _balloonClick;
    private bool _hintShown;

    public TrayService(Window window, MainViewModel vm)
    {
        _window = window;
        _vm = vm;
        _window.StateChanged += OnStateChanged;
        _window.Closing += OnClosing;
        Application.Current.SessionEnding += (_, _) => _exiting = true;   // Windows se cierra: no se pregunta nada
        _vm.LiveMonitor.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(LiveMonitorViewModel.Version)) UpdateTooltip(); };
        PowerScheduleService.Instance.Changed += UpdateTooltip;
        Apply();
    }

    public bool HasIcon => _icon is not null;

    /// <summary>Muestra u oculta el ícono según la configuración.</summary>
    public void Apply()
    {
        // En modo seguro no hay ícono: así cerrar cierra y minimizar deja el programa en la barra de tareas.
        if (AppSettings.Current.TrayIcon && _icon is null && !SafeMode.Active) Create();
        else if (!AppSettings.Current.TrayIcon && _icon is not null) { _icon.Visible = false; _icon.Dispose(); _icon = null; }
        // el texto del ícono muestra CPU y RAM: con la ventana oculta le alcanza con la muestra liviana
        if (_icon is not null) _vm.LiveMonitor.Subscribe(this, LiveNeed.Background);
        else _vm.LiveMonitor.Unsubscribe(this);
    }

    private void Create()
    {
        System.Drawing.Icon? ico = null;
        try { if (Environment.ProcessPath is { } exe) ico = System.Drawing.Icon.ExtractAssociatedIcon(exe); } catch (Exception ex) { Log.Warn($"Tray icon: {Log.Cause(ex)}"); }

        var menu = new WinForms.ContextMenuStrip();
        var open = new WinForms.ToolStripMenuItem(L.T("Abrir SPECS OPTIMUS"), null, (_, _) => ShowWindow()) { Font = new System.Drawing.Font(WinForms.Control.DefaultFont, System.Drawing.FontStyle.Bold) };
        _widgetItem = new WinForms.ToolStripMenuItem(L.T("Mostrar widget"), null, (_, _) => _vm.Widgets.ToggleAll());
        var fps = new WinForms.ToolStripMenuItem(L.T("Mostrar contador de FPS"), null, (_, _) => _vm.Fps.IsEnabled = !_vm.Fps.IsEnabled);
        var live = new WinForms.ToolStripMenuItem(L.T("Monitor en vivo"), null, (_, _) => { ShowWindow(); Navigate("Monitor en vivo"); });
        var bench = new WinForms.ToolStripMenuItem(L.T("Pruebas de rendimiento"), null, (_, _) => { ShowWindow(); Navigate("Pruebas de rendimiento"); });
        var power = new WinForms.ToolStripMenuItem(L.T("Apagado programado")) { Visible = !SafeMode.Active };
        foreach (var (text, minutes) in new[] { ("Apagar en 30 minutos", 30), ("Apagar en 1 hora", 60), ("Apagar en 2 horas", 120) })
            power.DropDownItems.Add(new WinForms.ToolStripMenuItem(L.T(text), null, (_, _) => PowerLock.Require(() => ShutdownIn(minutes))));
        var cancelAll = new WinForms.ToolStripMenuItem(L.T("Cancelar todo"), null, (_, _) => PowerLock.Require(PowerScheduleService.Instance.CancelAll));
        power.DropDownItems.Add(new WinForms.ToolStripSeparator());
        power.DropDownItems.Add(cancelAll);
        var profiles = new WinForms.ToolStripMenuItem(L.T("Perfil")) { Visible = !SafeMode.Active };
        profiles.DropDownItems.Add(new WinForms.ToolStripSeparator());   // para que se dibuje la flecha; se llena al abrir
        var update = new WinForms.ToolStripMenuItem("", null, (_, _) => Views.UpdateWindow.Open()) { Visible = false };
        var exit = new WinForms.ToolStripMenuItem(L.T("Salir"), null, (_, _) => PowerFlow.Leave(Exit));
        menu.Items.AddRange(new WinForms.ToolStripItem[] { open, _widgetItem, fps, profiles, new WinForms.ToolStripSeparator(), live, bench, power, new WinForms.ToolStripSeparator(), update, exit });
        menu.Opening += (_, _) =>
        {
            if (_widgetItem is not null)
            {
                bool any = _vm.Widgets.All.Any(w => w.IsEnabled), many = _vm.Widgets.All.Count > 1;
                _widgetItem.Text = L.T(any ? (many ? "Ocultar widgets" : "Ocultar widget") : (many ? "Mostrar widgets" : "Mostrar widget"));
            }
            FillProfiles(profiles);
            update.Visible = UpdateService.Instance.HasNotice;
            update.Text = UpdateService.Instance.NoticeText;
            cancelAll.Enabled = PowerScheduleService.Instance.Plans.Count > 0 || PowerFlow.AnyOpen;
            fps.Text = L.T(_vm.Fps.IsEnabled ? "Ocultar contador de FPS" : "Mostrar contador de FPS");
        };

        _icon = new WinForms.NotifyIcon
        {
            Icon = ico ?? System.Drawing.SystemIcons.Application,
            Text = "SPECS OPTIMUS",
            ContextMenuStrip = menu,
            Visible = true,
        };
        _icon.BalloonTipClicked += (_, _) => _balloonClick?.Invoke();
        _icon.MouseClick += (_, e) => { if (e.Button == WinForms.MouseButtons.Left) ToggleWindow(); };
        UpdateTooltip();
    }

    private void FillProfiles(WinForms.ToolStripMenuItem menu)
    {
        var service = _vm.Profiles;
        menu.DropDownItems.Clear();
        foreach (var p in ProfileService.All)
        {
            var id = p.Id;
            var name = (ProfileRules.IsFactory(id) ? L.T(p.Name) : p.Name).Replace("&", "&&");
            menu.DropDownItems.Add(new WinForms.ToolStripMenuItem(name, null, (_, _) => service.Activate(id)) { Checked = service.ActiveId == id });
        }
        menu.DropDownItems.Add(new WinForms.ToolStripSeparator());
        menu.DropDownItems.Add(new WinForms.ToolStripMenuItem(L.T("Apagar perfil"), null, (_, _) => service.TurnOff()) { Enabled = service.ActiveId.Length > 0 });
    }

    private void ShutdownIn(int minutes)
    {
        var at = DateTime.Now.AddMinutes(minutes);
        var plan = new PowerPlan { Action = PowerAction.Shutdown, When = PowerWhen.Countdown, At = at };
        var (ok, error) = PowerScheduleService.Instance.Add(plan);
        Notify("Apagado programado", !ok || error.Length > 0 ? error : PowerPhrases.Summary(plan, DateTime.Now));
    }

    private void Navigate(string name)
    {
        var item = _vm.NavItems.FirstOrDefault(n => n.Name == name);
        if (item is not null) _vm.SelectedNav = item;
    }

    private void UpdateTooltip()
    {
        if (_icon is null) return;
        var l = _vm.LiveMonitor;
        var text = $"SPECS OPTIMUS\nCPU {l.Cpu.CurrentValue:0}%  RAM {l.Ram.CurrentValue:0}%  {l.CpuTemp}";
        var now = DateTime.Now;
        if (PowerPhrases.Next(PowerScheduleService.Instance.Plans, now) is { } next)
            text += "\n" + PowerPhrases.Short(next.Plan.Action) + ": " + (next.At is { } at ? PowerPhrases.Day(at, now) : L.T("cuando se cumplan las condiciones"));
        _icon.Text = text.Length > 127 ? text[..127] : text;
    }

    /// <summary>Aviso: queda en la campana y se muestra junto al reloj (o en una ventana propia si no hay ícono).</summary>
    public void Notify(string title, string text, Action? click = null)
        => NoticeService.Instance.Post(title, text,
            click?.Method.DeclaringType == typeof(Views.UpdateWindow) ? NoticeKind.Update : NoticeKind.Info, click);

    /// <summary>Globo de notificación junto al reloj (textos ya traducidos).</summary>
    internal void Balloon(string title, string text, Action? click)
    {
        _balloonClick = click;
        try { _icon?.ShowBalloonTip(4000, title, text, WinForms.ToolTipIcon.Info); } catch (Exception ex) { Log.Once("Tray balloon", ex); }
    }

    /// <summary>Esconde la ventana en la bandeja (sin botón en la barra de tareas).</summary>
    public void HideToTray()
    {
        if (_icon is null) { _window.WindowState = WindowState.Minimized; return; }
        _window.ShowInTaskbar = false;
        _window.Hide();
        if (!_hintShown)
        {
            _hintShown = true;
            _balloonClick = null;
            try { _icon.ShowBalloonTip(2500, L.T("SPECS OPTIMUS sigue funcionando"), L.T("Hacé clic en este ícono para abrirlo."), WinForms.ToolTipIcon.Info); } catch (Exception ex) { Log.Once("Tray hint", ex); }
        }
    }

    public void ShowWindow()
    {
        _window.ShowInTaskbar = true;
        _window.Show();
        if (_window.WindowState == WindowState.Minimized) _window.WindowState = WindowState.Normal;
        _window.Activate();
    }

    private void ToggleWindow()
    {
        if (_window.IsVisible && _window.WindowState != WindowState.Minimized) HideToTray();
        else ShowWindow();
    }

    private void OnStateChanged(object? sender, EventArgs e)
    {
        if (_window.WindowState == WindowState.Minimized && AppSettings.Current.MinimizeToTray && _icon is not null)
            HideToTray();
    }

    private void OnClosing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (!_exiting && AppSettings.Current.CloseToTray && _icon is not null)
        {
            e.Cancel = true;
            HideToTray();
        }
        else if (!_exiting && PowerFlow.LeavingAsks)
        {
            e.Cancel = true;
            _window.Dispatcher.BeginInvoke(() => PowerFlow.Leave(Exit));
        }
    }

    public void Exit()
    {
        _exiting = true;
        Application.Current.Shutdown();
    }

    public void Dispose()
    {
        if (_icon is null) return;
        _icon.Visible = false;
        _icon.Dispose();
        _icon = null;
    }
}
