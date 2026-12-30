using System.Windows;
using System.Windows.Input;
using Specs.ViewModels;

namespace Specs.Views;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        IsVisibleChanged += (_, _) => TellShown();
        InputBindings.Add(new KeyBinding(new Core.RelayCommand(() => { SearchBox.Focus(); SearchBox.SelectAll(); }), Key.F, ModifierKeys.Control));
    }

    private void Min_Click(object sender, RoutedEventArgs e) => SystemCommands.MinimizeWindow(this);

    private void Max_Click(object sender, RoutedEventArgs e)
    {
        if (WindowState == WindowState.Maximized) SystemCommands.RestoreWindow(this);
        else SystemCommands.MaximizeWindow(this);
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    protected override void OnStateChanged(EventArgs e)
    {
        base.OnStateChanged(e);
        TellShown();
        // Sin marco de Windows, una ventana maximizada se pasa unos píxeles de la pantalla: se compensa
        // y se limita al área de trabajo para no tapar la barra de tareas.
        if (WindowState == WindowState.Maximized)
        {
            var wa = SystemParameters.WorkArea;
            MaxHeight = wa.Height + 14;
            RootFrame.Margin = new Thickness(7);
            RootFrame.BorderThickness = new Thickness(0);
            MaxButton.Content = "\uE923";
            MaxButton.ToolTip = "Restaurar";
        }
        else
        {
            MaxHeight = double.PositiveInfinity;
            RootFrame.Margin = new Thickness(0);
            RootFrame.BorderThickness = new Thickness(1);
            MaxButton.Content = "\uE922";
            MaxButton.ToolTip = "Maximizar";
        }
    }

    /// <summary>Con la ventana oculta o minimizada las pantallas dejan de medir.</summary>
    private void TellShown() => (DataContext as MainViewModel)?.SetWindowShown(IsVisible && WindowState != WindowState.Minimized);

    private void ToggleCompact_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is MainViewModel vm) vm.Settings.CompactNav = !vm.Settings.CompactNav;
    }
}
