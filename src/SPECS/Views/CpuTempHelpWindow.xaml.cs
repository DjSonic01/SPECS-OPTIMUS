using System.Windows;
using Specs.ViewModels;

namespace Specs.Views;

/// <summary>Opciones para ver la temperatura real del procesador: driver PawnIO o Core Temp.</summary>
public partial class CpuTempHelpWindow : Window
{
    public CpuTempHelpWindow()
    {
        InitializeComponent();
        Title = L.T("Temperatura del procesador");
        DataContext = new CpuTempHelpViewModel();
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    /// <summary>Abre la ventana sobre la ventana principal.</summary>
    public static void ShowHelp()
    {
        var w = new CpuTempHelpWindow();
        if (Application.Current?.MainWindow is { IsVisible: true } owner && owner != w) w.Owner = owner;
        w.ShowDialog();
    }
}
