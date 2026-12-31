using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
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

    /// <summary>
    /// Las flechas recorren lo que está a la vista, títulos plegables incluidos: nunca caen en una opción escondida.
    /// </summary>
    private void Nav_KeyDown(object sender, KeyEventArgs e)
    {
        int delta = e.Key switch { Key.Up => -1, Key.Down => 1, Key.PageUp => -8, Key.PageDown => 8, Key.Home => -999, Key.End => 999, _ => 0 };
        if (delta == 0 || Keyboard.Modifiers != ModifierKeys.None || DataContext is not MainViewModel vm) return;
        if (Keyboard.FocusedElement is not FrameworkElement { DataContext: var current } || current is not (NavItem or NavSection)) return;

        var order = new List<object>();
        foreach (var section in vm.NavSections)
        {
            if (section.CanFold) order.Add(section);
            order.AddRange(vm.NavItems.Where(n => ReferenceEquals(n.Section, section)));
        }
        int from = order.IndexOf(current);
        if (from < 0) return;
        e.Handled = true;
        var next = order[Core.NavRules.Step(order.Select(o => o is not NavItem { IsHidden: true }).ToList(), from, delta)];
        if (next is NavItem item)
        {
            vm.SelectedNav = item;
            Nav.ScrollIntoView(item);
        }
        var target = next is NavItem ? Nav.ItemContainerGenerator.ContainerFromItem(next) as FrameworkElement : Header(Nav, next);
        target?.BringIntoView();
        target?.Focus();
    }

    private static FrameworkElement? Header(DependencyObject root, object section)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is Controls.FoldHeader header && ReferenceEquals(header.DataContext, section)) return header;
            if (Header(child, section) is { } found) return found;
        }
        return null;
    }

    private void ToggleCompact_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is MainViewModel vm) vm.Settings.CompactNav = !vm.Settings.CompactNav;
    }
}
