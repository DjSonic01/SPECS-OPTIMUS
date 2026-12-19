using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using Specs.ViewModels;

namespace Specs.Views;

public partial class DriversView : UserControl
{
    public DriversView() => InitializeComponent();

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (DataContext is not DriversViewModel vm) return;
        vm.EnsureLoaded();
        var view = CollectionViewSource.GetDefaultView(vm.Drivers);
        if (view.GroupDescriptions.Count == 0) view.GroupDescriptions.Add(new PropertyGroupDescription("Category"));
    }
}
