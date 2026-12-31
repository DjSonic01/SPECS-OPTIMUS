using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using Specs.ViewModels;
using Button = System.Windows.Controls.Button;
using DataObject = System.Windows.DataObject;
using DragEventArgs = System.Windows.DragEventArgs;
using DragDropEffects = System.Windows.DragDropEffects;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;
using MouseEventArgs = System.Windows.Input.MouseEventArgs;
using Point = System.Windows.Point;

namespace Specs.Views;

public partial class DashboardView : System.Windows.Controls.UserControl
{
    private readonly Dictionary<string, FrameworkElement> _blocks;
    private DashboardViewModel? _vm;
    private DashboardBlock? _drag;
    private Point _dragStart;

    public DashboardView()
    {
        InitializeComponent();
        AccessibleNames.Translate(this);
        _blocks = Host.Children.OfType<FrameworkElement>().ToDictionary(e => (string)e.Tag);
        DataContextChanged += (_, _) => Attach();
        Loaded += (_, _) => Attach();
        Unloaded += (_, _) => Detach();
    }

    private void Attach()
    {
        Detach();
        if (DataContext is not DashboardViewModel vm) return;
        _vm = vm;
        vm.LayoutChanged += Arrange;
        Arrange();
    }

    private void Detach()
    {
        if (_vm is not null) _vm.LayoutChanged -= Arrange;
        _vm = null;
    }

    /// <summary>Ordena y oculta los bloques como lo eligió el usuario.</summary>
    private void Arrange()
    {
        if (_vm is null) return;
        if (!Host.Children.OfType<FrameworkElement>().Select(e => (string)e.Tag).SequenceEqual(_vm.Order))
        {
            Host.Children.Clear();
            foreach (var key in _vm.Order) Host.Children.Add(_blocks[key]);
        }
        foreach (var (key, element) in _blocks) element.Visibility = _vm.IsHidden(key) ? Visibility.Collapsed : Visibility.Visible;
    }

    private void Up_Click(object sender, RoutedEventArgs e) => Shift(sender, -1);
    private void Down_Click(object sender, RoutedEventArgs e) => Shift(sender, 1);

    private void Shift(object sender, int delta)
    {
        if (_vm is null || sender is not Button { DataContext: DashboardBlock block } button) return;
        string tag = (string)button.Tag;
        _vm.Move(block, _vm.Blocks.IndexOf(block) + delta);
        // al mover la fila se pierde el foco: vuelve al mismo botón (o al otro, si este quedó apagado)
        Dispatcher.BeginInvoke(() =>
        {
            var buttons = Descendants<Button>(BlockList).Where(b => ReferenceEquals(b.DataContext, block)).ToList();
            (buttons.FirstOrDefault(b => (string)b.Tag == tag && b.IsEnabled) ?? buttons.FirstOrDefault(b => b.IsEnabled))?.Focus();
        }, System.Windows.Threading.DispatcherPriority.Loaded);
    }

    private static IEnumerable<T> Descendants<T>(DependencyObject root) where T : DependencyObject
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is T t) yield return t;
            foreach (var d in Descendants<T>(child)) yield return d;
        }
    }

    private void Done_Click(object sender, RoutedEventArgs e) => Close();

    private void Customize_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape) return;
        Close();
        e.Handled = true;
    }

    private void Close()
    {
        if (_vm is null) return;
        _vm.IsCustomizing = false;
        CustomizeButton.Focus();
    }

    private void Announce_Updated(object? sender, DataTransferEventArgs e)
    {
        if (Announce.Text.Length > 0) AccessibleNames.Announce(Announce);
    }

    // ---------------- arrastrar ----------------

    private void Row_MouseDown(object sender, MouseButtonEventArgs e)
    {
        // sobre un botón o el interruptor no se arrastra
        var d = e.OriginalSource as DependencyObject;
        while (d is Visual and not System.Windows.Controls.Primitives.ButtonBase) d = VisualTreeHelper.GetParent(d);
        _drag = d is System.Windows.Controls.Primitives.ButtonBase ? null : (sender as FrameworkElement)?.DataContext as DashboardBlock;
        _dragStart = e.GetPosition(this);
    }

    private void Row_MouseMove(object sender, MouseEventArgs e)
    {
        if (_drag is null || e.LeftButton != MouseButtonState.Pressed) return;
        var p = e.GetPosition(this);
        if (Math.Abs(p.X - _dragStart.X) < SystemParameters.MinimumHorizontalDragDistance &&
            Math.Abs(p.Y - _dragStart.Y) < SystemParameters.MinimumVerticalDragDistance) return;
        var item = _drag;
        _drag = null;
        try { DragDrop.DoDragDrop((DependencyObject)sender, new DataObject(typeof(DashboardBlock), item), DragDropEffects.Move); }
        catch (Exception ex) { Specs.Core.Log.Warn($"Panel, arrastrar: {ex.Message}"); }
    }

    private void Row_DragOver(object sender, DragEventArgs e)
    {
        var src = e.Data.GetData(typeof(DashboardBlock)) as DashboardBlock;
        e.Effects = src is not null ? DragDropEffects.Move : DragDropEffects.None;
        e.Handled = true;
        // línea de acento donde va a quedar: abajo si baja, arriba si sube
        if (_vm is null || src is null || sender is not Border { DataContext: DashboardBlock target } b || ReferenceEquals(src, target)) return;
        bool down = _vm.Blocks.IndexOf(src) < _vm.Blocks.IndexOf(target);
        b.BorderThickness = down ? new Thickness(0, 0, 0, 2) : new Thickness(0, 2, 0, 0);
        b.Margin = down ? new Thickness(0, 2, 0, 0) : new Thickness(0, 0, 0, 2);
        b.SetResourceReference(Border.BorderBrushProperty, "AccentBrush");
    }

    private static void Unmark(Border b)
    {
        b.BorderThickness = new Thickness(0, 2, 0, 2);
        b.Margin = new Thickness(0);
        b.BorderBrush = System.Windows.Media.Brushes.Transparent;
    }

    private void Row_DragLeave(object sender, DragEventArgs e)
    {
        if (sender is Border b) Unmark(b);
    }

    private void Row_Drop(object sender, DragEventArgs e)
    {
        if (sender is not Border b) return;
        Unmark(b);
        if (_vm is not null && e.Data.GetData(typeof(DashboardBlock)) is DashboardBlock src && b.DataContext is DashboardBlock target)
            _vm.Move(src, _vm.Blocks.IndexOf(target));
        e.Handled = true;
    }
}
