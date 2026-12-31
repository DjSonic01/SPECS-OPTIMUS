using System.Windows.Controls;

namespace Specs.Views;

public partial class ConfigView : UserControl
{
    public ConfigView() => InitializeComponent();

    private void Welcome_Click(object sender, System.Windows.RoutedEventArgs e)
    {
        if (DataContext is ViewModels.ConfigViewModel vm) WelcomeWindow.ShowFor(vm.S, vm.Extras);
    }
}
