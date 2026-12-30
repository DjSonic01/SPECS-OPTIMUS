using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Specs.Services;

namespace Specs.Views;

/// <summary>Campana de la barra superior: avisos sin leer y la lista de los últimos.</summary>
public partial class NoticeBell : UserControl
{
    private static NoticeService Notices => NoticeService.Instance;

    public NoticeBell()
    {
        InitializeComponent();
        AccessibleNames.Translate(this);
        DataContext = Notices;
    }

    private void Bell_Click(object sender, RoutedEventArgs e)
    {
        var bg = (TryFindResource("BgBrush") as SolidColorBrush)?.Color
                 ?? (TryFindResource("BgBrush") as GradientBrush)?.GradientStops.FirstOrDefault()?.Color ?? Colors.Black;
        Base.Background = new SolidColorBrush(Color.FromRgb(bg.R, bg.G, bg.B));
        // alineado por la derecha con la campana, para que no se salga de la ventana
        Panel.HorizontalOffset = Bell.ActualWidth - Base.Width;
        foreach (var item in Notices.Items) item.Refresh();
        Panel.IsOpen = true;
    }

    private void Panel_Opened(object? sender, EventArgs e)
    {
        // Con la lista abierta, un clic en la campana solo la cierra.
        Bell.IsHitTestVisible = false;
        Dispatcher.BeginInvoke(() => Base.MoveFocus(new TraversalRequest(FocusNavigationDirection.First)), DispatcherPriority.Input);
    }

    private void Panel_Closed(object? sender, EventArgs e)
        => Dispatcher.BeginInvoke(() => Bell.IsHitTestVisible = true, DispatcherPriority.Input);

    private void Panel_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape) return;
        e.Handled = true;
        Close();
    }

    private void Close()
    {
        Panel.IsOpen = false;
        Bell.Focus();
    }

    private void Item_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is not NoticeItem item) return;
        Close();
        Notices.Open(item);
    }

    private void ReadAll_Click(object sender, RoutedEventArgs e) => Notices.MarkAllRead();

    private void Clear_Click(object sender, RoutedEventArgs e) => Notices.Clear();
}
