using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Specs.Views;

public partial class ProfilesView : UserControl
{
    public ProfilesView() => InitializeComponent();

    /// <summary>El botón está por desaparecer: el foco pasa antes al siguiente, para no perderlo con el teclado.</summary>
    private void KeepFocus(object sender, RoutedEventArgs e) => ((UIElement)sender).MoveFocus(new TraversalRequest(FocusNavigationDirection.Next));
}
