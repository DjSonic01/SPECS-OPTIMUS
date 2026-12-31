using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Specs.ViewModels;

namespace Specs.Views;

public partial class WidgetSettingsView : UserControl
{
    private Point _dragStart;
    private WidgetOption? _dragItem;

    public WidgetSettingsView() => InitializeComponent();

    private static bool FromButton(DependencyObject? d)
    {
        while (d is not null and not Border { AllowDrop: true })
        {
            if (d is ButtonBase) return true;
            d = d is Visual or System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d);
        }
        return false;
    }

    private void OrderRow_MouseDown(object sender, MouseButtonEventArgs e)
    {
        // Las flechas siguen funcionando como botones; el arrastre empieza desde el resto de la fila.
        _dragItem = FromButton(e.OriginalSource as DependencyObject) ? null : (sender as FrameworkElement)?.DataContext as WidgetOption;
        _dragStart = e.GetPosition(this);
    }

    private void OrderRow_MouseMove(object sender, MouseEventArgs e)
    {
        if (_dragItem is null || e.LeftButton != MouseButtonState.Pressed) return;
        var p = e.GetPosition(this);
        if (Math.Abs(p.X - _dragStart.X) < SystemParameters.MinimumHorizontalDragDistance &&
            Math.Abs(p.Y - _dragStart.Y) < SystemParameters.MinimumVerticalDragDistance) return;
        var item = _dragItem;
        _dragItem = null;
        try { DragDrop.DoDragDrop((DependencyObject)sender, new DataObject(typeof(WidgetOption), item), DragDropEffects.Move); }
        catch (Exception ex) { Log.Once("Widget drag", ex); }
    }

    private static WidgetOption? Dragged(DragEventArgs e) => e.Data.GetData(typeof(WidgetOption)) as WidgetOption;

    private void OrderRow_DragEnter(object sender, DragEventArgs e)
    {
        if (sender is not Border b || Dragged(e) is not { } src || b.DataContext is not WidgetOption target || ReferenceEquals(src, target)) return;
        if (DataContext is not WidgetViewModel vm) return;
        // Línea de inserción: abajo si el elemento baja (queda después), arriba si sube (queda antes).
        bool down = vm.ShownOptions.IndexOf(src) < vm.ShownOptions.IndexOf(target);
        var accent = (TryFindResource("AccentBrush") as SolidColorBrush)?.Color ?? Colors.DeepSkyBlue;
        double edge = Math.Min(0.25, 2.0 / Math.Max(8, b.ActualHeight));
        var g = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
        if (down)
        {
            g.GradientStops.Add(new GradientStop(Colors.Transparent, 0));
            g.GradientStops.Add(new GradientStop(Colors.Transparent, 1 - edge));
            g.GradientStops.Add(new GradientStop(accent, 1 - edge));
            g.GradientStops.Add(new GradientStop(accent, 1));
        }
        else
        {
            g.GradientStops.Add(new GradientStop(accent, 0));
            g.GradientStops.Add(new GradientStop(accent, edge));
            g.GradientStops.Add(new GradientStop(Colors.Transparent, edge));
            g.GradientStops.Add(new GradientStop(Colors.Transparent, 1));
        }
        b.BorderBrush = g;
    }

    private void OrderRow_DragOver(object sender, DragEventArgs e)
    {
        e.Effects = Dragged(e) is not null ? DragDropEffects.Move : DragDropEffects.None;
        e.Handled = true;
    }

    private void OrderRow_DragLeave(object sender, DragEventArgs e)
    {
        if (sender is Border b) b.BorderBrush = Brushes.Transparent;
    }

    private void OrderRow_Drop(object sender, DragEventArgs e)
    {
        if (sender is not Border b) return;
        b.BorderBrush = Brushes.Transparent;
        if (Dragged(e) is { } src && b.DataContext is WidgetOption target && DataContext is WidgetViewModel vm)
            vm.MoveTo(src, target);
        e.Handled = true;
    }
}
