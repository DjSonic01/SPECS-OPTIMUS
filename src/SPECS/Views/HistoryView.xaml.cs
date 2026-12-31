namespace Specs.Views;

public partial class HistoryView : System.Windows.Controls.UserControl
{
    public HistoryView()
    {
        InitializeComponent();
        AccessibleNames.Translate(this);
    }

    private void Status_Updated(object? sender, System.Windows.Data.DataTransferEventArgs e)
    {
        if (MonthStatus.Text.Length > 0) AccessibleNames.Announce(MonthStatus);
    }
}
