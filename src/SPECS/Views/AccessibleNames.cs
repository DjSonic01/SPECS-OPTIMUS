using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using Specs.Core;

namespace Specs.Views;

/// <summary>Nombres y avisos para lectores de pantalla.</summary>
internal static class AccessibleNames
{
    /// <summary>
    /// La traducción automática no llega a los nombres para lectores de pantalla escritos en el XAML, ni al contenido
    /// fijo de botones y listas (se ve traducido, pero el lector lo leería en español).
    /// </summary>
    public static void Translate(DependencyObject root)
    {
        foreach (var child in LogicalTreeHelper.GetChildren(root).OfType<FrameworkElement>())
        {
            foreach (var p in new[] { AutomationProperties.NameProperty, AutomationProperties.HelpTextProperty })
                if (child.GetBindingExpression(p) is null && child.GetValue(p) is string { Length: > 0 } text)
                    child.SetValue(p, L.T(text));
            if (child is ContentControl { Content: string content } c && c.GetBindingExpression(ContentControl.ContentProperty) is null
                && AutomationProperties.GetName(c).Length == 0)
                AutomationProperties.SetName(c, L.T(content));
            Translate(child);
        }
    }

    /// <summary>WPF no avisa solo que cambió una región «en vivo»: hay que levantar el evento.</summary>
    public static void Announce(UIElement element) => element.Dispatcher.BeginInvoke(() =>
        UIElementAutomationPeer.CreatePeerForElement(element)?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged));
}
