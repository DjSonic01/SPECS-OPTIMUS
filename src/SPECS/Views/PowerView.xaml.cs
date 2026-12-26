using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using Specs.Core;
using Specs.ViewModels;

namespace Specs.Views;

public partial class PowerView : UserControl
{
    public PowerView()
    {
        InitializeComponent();
        IsVisibleChanged += (_, _) => (DataContext as PowerViewModel)?.SetVisible(IsVisible);
        Unloaded += (_, _) => (DataContext as PowerViewModel)?.SetVisible(false);
        Loaded += (_, _) =>
        {
            (DataContext as PowerViewModel)?.SetVisible(IsVisible);
            AccessibleNames.Translate(this);
        };
    }

    private void Live_Updated(object? sender, System.Windows.Data.DataTransferEventArgs e) => AccessibleNames.Announce((UIElement)sender!);

    // El resumen cambia solo con el reloj: se anuncia únicamente cuando pasa a explicar un error.
    private void Summary_Updated(object? sender, System.Windows.Data.DataTransferEventArgs e)
    {
        if (DataContext is PowerViewModel { HasError: true }) Live_Updated(sender, e);
    }

    private void Processes_DropDownOpened(object? sender, EventArgs e) => (DataContext as PowerViewModel)?.RefreshProcesses();

    private void Browse_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog { Title = L.T("Elegí el programa o archivo que se abre antes"), Filter = L.T("Todos los archivos") + "|*.*" };
        if (dlg.ShowDialog() == true && DataContext is PowerViewModel vm) vm.RunBefore = dlg.FileName;
    }
}
