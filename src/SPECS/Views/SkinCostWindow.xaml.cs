using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using Specs.Core;
using Specs.ViewModels;

namespace Specs.Views;

/// <summary>«¿Cuánto gasta cada skin?».</summary>
public partial class SkinCostWindow : Window
{
    private readonly SkinCostViewModel _vm;

    private SkinCostWindow(SettingsViewModel settings)
    {
        _vm = new SkinCostViewModel(settings);
        DataContext = _vm;
        InitializeComponent();
        AccessibleNames.Translate(this);
        Title = L.T("¿Cuánto gasta cada skin?");
        _vm.PropertyChanged += OnChanged;
        Loaded += (_, _) => ScopeBox.Focus();
    }

    public static void Open(SettingsViewModel settings)
    {
        var w = new SkinCostWindow(settings);
        if (Application.Current.MainWindow is { IsVisible: true } owner)
        {
            w.Owner = owner;
            w.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            w._vm.Visible = () => owner.IsVisible && owner.WindowState != WindowState.Minimized;
        }
        w.ShowDialog();
    }

    private void OnChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SkinCostViewModel.Status)) AccessibleNames.Announce(StatusText);
        // el foco no queda en un botón que acaba de esconderse
        if (e.PropertyName == nameof(SkinCostViewModel.Running))
            Dispatcher.BeginInvoke(() => (_vm.Running ? CancelButton : StartButton).Focus());
    }

    // cerrar cancela: la medición devuelve la apariencia al salir
    protected override void OnClosed(EventArgs e)
    {
        _vm.Cancel();
        base.OnClosed(e);
    }

    private void Use_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: SkinCostRow row }) _vm.Use(row);
    }

    private void Copy_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Clipboard.SetText(_vm.AsText());
            MessageLine(L.T("Texto copiado."));
        }
        catch (Exception ex)
        {
            Log.Warn($"Clipboard: {Log.Cause(ex)}");
            MessageLine(L.T("No se pudo copiar. Probá de nuevo."));
        }
    }

    private void MessageLine(string text)
    {
        StatusText.SetCurrentValue(TextBlock.TextProperty, text);
        AccessibleNames.Announce(StatusText);
    }
}
