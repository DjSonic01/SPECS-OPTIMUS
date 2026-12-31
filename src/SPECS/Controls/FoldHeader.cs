using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;

namespace Specs.Controls;

/// <summary>Título de una sección plegable: un botón que además dice a los lectores de pantalla si está plegada.</summary>
public sealed class FoldHeader : Button
{
    public static readonly DependencyProperty IsFoldedProperty = DependencyProperty.Register(
        nameof(IsFolded), typeof(bool), typeof(FoldHeader), new PropertyMetadata(false, (d, e) =>
            (UIElementAutomationPeer.FromElement((UIElement)d))?.RaisePropertyChangedEvent(
                ExpandCollapsePatternIdentifiers.ExpandCollapseStateProperty, State((bool)e.OldValue), State((bool)e.NewValue))));

    public bool IsFolded { get => (bool)GetValue(IsFoldedProperty); set => SetValue(IsFoldedProperty, value); }

    private static ExpandCollapseState State(bool folded) => folded ? ExpandCollapseState.Collapsed : ExpandCollapseState.Expanded;

    protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this);

    private sealed class Peer : ButtonAutomationPeer, IExpandCollapseProvider
    {
        public Peer(FoldHeader owner) : base(owner) { }
        private FoldHeader Header => (FoldHeader)Owner;
        public override object? GetPattern(PatternInterface pattern)
            => pattern == PatternInterface.ExpandCollapse ? this : base.GetPattern(pattern);
        public ExpandCollapseState ExpandCollapseState => State(Header.IsFolded);
        public void Expand() { if (Header.IsFolded) OnClick(); }
        public void Collapse() { if (!Header.IsFolded) OnClick(); }
        private void OnClick() => Header.Dispatcher.BeginInvoke(() => Header.Command?.Execute(Header.CommandParameter));
    }
}
