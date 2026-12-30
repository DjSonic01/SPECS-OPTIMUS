using System.Windows;
using Specs.Core;

namespace Specs.Views;

/// <summary>Formato del informe y si se ocultan los datos personales. Las dos elecciones se recuerdan.</summary>
public partial class ExportWindow : Window
{
    /// <summary>Extensión y nombre para el cuadro de «Guardar como».</summary>
    private static readonly (string Ext, string Name)[] Formats =
    {
        ("html", "Informe HTML"), ("pdf", "Informe PDF"), ("json", "JSON"), ("txt", "Texto"), ("csv", "CSV"),
    };

    private ExportWindow()
    {
        InitializeComponent();
        AccessibleNames.Translate(this);
        Title = L.T("Exportar informe");
        FormatBox.ItemsSource = Formats.Select(f => L.T(f.Name)).ToList();
        FormatBox.SelectedIndex = Math.Max(0, Array.FindIndex(Formats, f => f.Ext == AppSettings.Current.ReportFormat));
        HideBox.IsChecked = AppSettings.Current.ReportHidePersonal;
        Loaded += (_, _) => FormatBox.Focus();
    }

    public bool HidePersonal => HideBox.IsChecked == true;
    public string Extension => Formats[Math.Max(0, FormatBox.SelectedIndex)].Ext;
    public string Filter => $"{L.T(Formats[Math.Max(0, FormatBox.SelectedIndex)].Name)} (*.{Extension})|*.{Extension}";

    /// <summary>null si se canceló.</summary>
    public static ExportWindow? Ask()
    {
        var w = new ExportWindow();
        if (Application.Current.MainWindow is { IsVisible: true } owner)
        {
            w.Owner = owner;
            w.WindowStartupLocation = WindowStartupLocation.CenterOwner;
        }
        return w.ShowDialog() == true ? w : null;
    }

    private void Export_Click(object sender, RoutedEventArgs e)
    {
        AppSettings.Current.ReportFormat = Extension;
        AppSettings.Current.ReportHidePersonal = HidePersonal;
        AppSettings.Current.Save();
        DialogResult = true;
    }
}
