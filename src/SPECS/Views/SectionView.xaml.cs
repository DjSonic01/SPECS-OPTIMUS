using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Specs.Models;
using Specs.ViewModels;

namespace Specs.Views;

public partial class SectionView : UserControl
{
    public SectionView() => InitializeComponent();

    private void Row_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount != 2 || sender is not FrameworkElement { DataContext: InfoItem item }) return;
        try
        {
            Clipboard.SetText($"{item.Name}: {item.Value}");
            if (Window.GetWindow(this)?.DataContext is MainViewModel vm) vm.ShowToast(L.F("Copiado: {0}", item.Name));
        }
        catch { /* portapapeles ocupado */ }
    }
}
