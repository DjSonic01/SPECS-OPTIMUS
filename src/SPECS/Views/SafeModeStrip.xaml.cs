namespace Specs.Views;

public partial class SafeModeStrip : System.Windows.Controls.UserControl
{
    public SafeModeStrip()
    {
        InitializeComponent();
        Loaded += (_, _) => AccessibleNames.Translate(this);
    }
}
