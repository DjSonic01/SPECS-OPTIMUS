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
    private bool _hintShown;

    public TrayService(Window window, MainViewModel vm)
    {
        _window = window;
        _vm = vm;
        _window.StateChanged += OnStateChanged;
        _window.Closing += OnClosing;
        _vm.LiveMonitor.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(LiveMonitorViewModel.Version)) UpdateTooltip(); };
        Apply();
    }

    /// <summary>Muestra u oculta el ícono según la configuración.</summary>
    public void Apply()
    {
        if (AppSettings.Current.TrayIcon && _icon is null) Create();
        else if (!AppSettings.Current.TrayIcon && _icon is not null) { _icon.Visible = false; _icon.Dispose(); _icon = null; }
    }

    private void Create()
    {
        System.Drawing.Icon? ico = null;
        try { if (Environment.ProcessPath is { } exe) ico = System.Drawing.Icon.ExtractAssociatedIcon(exe); } catch { }

        var menu = new WinForms.ContextMenuStrip();
        var open = new WinForms.ToolStripMenuItem(L.T("Abrir SPECS OPTIMUS"), null, (_, _) => ShowWindow()) { Font = new System.Drawing.Font(WinForms.Control.DefaultFont, System.Drawing.FontStyle.Bold) };
        _widgetItem = new WinForms.ToolStripMenuItem(L.T("Mostrar widget"), null, (_, _) => _vm.Widgets.ToggleAll());
        var fps = new WinForms.ToolStripMenuItem(L.T("Mostrar contador de FPS"), null, (_, _) => _vm.Fps.IsEnabled = !_vm.Fps.IsEnabled);
        var live = new WinForms.ToolStripMenuItem(L.T("Monitor en vivo"), null, (_, _) => { ShowWindow(); Navigate("Monitor en vivo"); });
        var bench = new WinForms.ToolStripMenuItem(L.T("Pruebas de rendimiento"), null, (_, _) => { ShowWindow(); Navigate("Pruebas de rendimiento"); });
        var exit = new WinForms.ToolStripMenuItem(L.T("Salir"), null, (_, _) => Exit());
        menu.Items.AddRange(new WinForms.ToolStripItem[] { open, _widgetItem, fps, new WinForms.ToolStripSeparator(), live, bench, new WinForms.ToolStripSeparator(), exit });
        menu.Opening += (_, _) =>
        {
            if (_widgetItem is not null)
            {
                bool any = _vm.Widgets.All.Any(w => w.IsEnabled), many = _vm.Widgets.All.Count > 1;
                _widgetItem.Text = L.T(any ? (many ? "Ocultar widgets" : "Ocultar widget") : (many ? "Mostrar widgets" : "Mostrar widget"));
            }
            fps.Text = L.T(_vm.Fps.IsEnabled ? "Ocultar contador de FPS" : "Mostrar contador de FPS");
        };

        _icon = new WinForms.NotifyIcon
        {
            Icon = ico ?? System.Drawing.SystemIcons.Application,
            Text = "SPECS OPTIMUS",
            ContextMenuStrip = menu,
            Visible = true,
        };
        _icon.MouseClick += (_, e) => { if (e.Button == WinForms.MouseButtons.Left) ToggleWindow(); };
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
        _icon.Text = text.Length > 127 ? text[..127] : text;
    }

    /// <summary>Globo de notificación junto al reloj.</summary>
    public void Notify(string title, string text)
    {
        try { _icon?.ShowBalloonTip(4000, L.T(title), L.T(text), WinForms.ToolTipIcon.Info); } catch { }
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
            try { _icon.ShowBalloonTip(2500, L.T("SPECS OPTIMUS sigue funcionando"), L.T("Hacé clic en este ícono para abrirlo."), WinForms.ToolTipIcon.Info); } catch { }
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
