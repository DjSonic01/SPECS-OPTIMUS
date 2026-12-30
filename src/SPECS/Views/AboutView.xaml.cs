using System.Windows.Controls;

namespace Specs.Views;

public partial class AboutView : UserControl
{
    public AboutView() => InitializeComponent();

    private void Report_Click(object sender, System.Windows.RoutedEventArgs e) => ReportWindow.Open();
}
