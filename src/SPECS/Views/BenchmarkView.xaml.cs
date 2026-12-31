namespace Specs.Views;

public partial class BenchmarkView : System.Windows.Controls.UserControl
{
    public BenchmarkView()
    {
        InitializeComponent();
        AccessibleNames.Translate(this);
    }

    /// <summary>La cuenta regresiva no se anuncia segundo a segundo: solo los cambios de paso.</summary>
    private string _announced = "";

    private void Status_Updated(object? sender, System.Windows.Data.DataTransferEventArgs e)
    {
        var text = CompareStatus.Text;
        var kind = new string(text.Where(c => !char.IsDigit(c)).ToArray());
        if (text.Length == 0 || kind == _announced) return;
        _announced = kind;
        AccessibleNames.Announce(CompareStatus);
    }
}
