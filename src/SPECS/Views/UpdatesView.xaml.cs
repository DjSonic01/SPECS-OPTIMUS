using System.Windows.Controls;

namespace Specs.Views;

/// <summary>Configuración → Actualizaciones.</summary>
public partial class UpdatesView : UserControl
{
    public UpdatesView() => InitializeComponent();

    private void UpdateStatus_Changed(object? sender, System.Windows.Data.DataTransferEventArgs e)
    {
        if (sender is TextBlock { Text.Length: > 0 } text) AccessibleNames.Announce(text);
    }
}
