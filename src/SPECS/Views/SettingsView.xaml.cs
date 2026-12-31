using System.Windows;
using System.Windows.Controls;
using Specs.ViewModels;

namespace Specs.Views;

public partial class SettingsView : UserControl
{
    public SettingsView() => InitializeComponent();

    private void MeasureSkins(object sender, RoutedEventArgs e)
    {
        if (DataContext is SettingsViewModel vm) SkinCostWindow.Open(vm);
    }

    /// <summary>«Ir»: lleva la vista (y el foco) hasta la tarjeta de la skin en uso.</summary>
    private void GoToSkin(object sender, RoutedEventArgs e)
    {
        if (DataContext is not SettingsViewModel vm || vm.RevealSkinInUse() is not { } card) return;
        SkinList.UpdateLayout();
        if (SkinList.ItemContainerGenerator.ContainerFromItem(card) is not ListBoxItem item) return;
        item.BringIntoView();
        item.Focus();
    }
}
