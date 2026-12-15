namespace Specs.ViewModels;

/// <summary>Página «Configuración»: opciones del sistema (inicio, bandeja, widget).</summary>
public sealed class ConfigViewModel
{
    public ConfigViewModel(SettingsViewModel settings, WidgetViewModel widget) { S = settings; Widget = widget; }
    public SettingsViewModel S { get; }
    public WidgetViewModel Widget { get; }
}
