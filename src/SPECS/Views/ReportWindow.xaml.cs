using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using Specs.Core;
using Specs.Services;

namespace Specs.Views;

/// <summary>Reportar un problema: arma el texto, lo muestra tal cual y lo abre en GitHub.</summary>
public partial class ReportWindow : Window
{
    private Scrubber? _scrubber;
    private string _title = "", _body = "", _url = "";
    private readonly string _windows = WindowsVersion();

    private ReportWindow()
    {
        InitializeComponent();
        AccessibleNames.Translate(this);
        Title = L.T("Reportar un problema");
        // Los campos de varias líneas empiezan a escribir arriba, no en el medio.
        foreach (var box in new[] { WhatBox, ExpectedBox, Preview }) box.Template = (ControlTemplate)TopText();
        Draw();
        Loaded += async (_, _) =>
        {
            WhatBox.Focus();
            var known = await Task.Run(PersonalData.Collect);
            _scrubber = new Scrubber(known, L.T("oculto"));
            Draw();
        };
    }

    public static void Open()
    {
        var w = new ReportWindow();
        if (Application.Current.MainWindow is { IsVisible: true } owner)
        {
            w.Owner = owner;
            w.WindowStartupLocation = WindowStartupLocation.CenterOwner;
        }
        w.ShowDialog();
    }

    private static object TopText() => System.Windows.Markup.XamlReader.Parse(
        "<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='TextBox'>" +
        "<Border x:Name='bd' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='1' CornerRadius='8'>" +
        "<ScrollViewer x:Name='PART_ContentHost' Margin='{TemplateBinding Padding}'/></Border>" +
        "<ControlTemplate.Triggers><Trigger Property='IsKeyboardFocusWithin' Value='True'>" +
        "<Setter TargetName='bd' Property='BorderBrush' Value='{DynamicResource AccentBrush}'/></Trigger></ControlTemplate.Triggers></ControlTemplate>");

    private static string WindowsVersion()
    {
        var v = Environment.OSVersion.Version;
        string display = "";
        try
        {
            using var k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion");
            display = k?.GetValue("DisplayVersion") as string ?? "";
        }
        catch (Exception ex) { Log.Warn($"Windows version: {ex.Message}"); }
        string name = v.Major < 10 ? $"Windows {v.Major}.{v.Minor}" : v.Build >= 22000 ? "Windows 11" : "Windows 10";
        return $"{name} {display} (build {v.Build})".Replace("  ", " ");
    }

    private void Draw()
    {
        var s = _scrubber;
        string what = s?.Text(WhatBox.Text) ?? "", expected = s?.Text(ExpectedBox.Text) ?? "";
        var data = string.Join("\n", new[]
        {
            $"SPECS OPTIMUS {AppInfo.Version}",
            _windows,
            L.F("Idioma: {0}", L.Languages.First(l => l.Code == L.Lang).Name),
            L.F("Apariencia: {0}", L.T(ThemeService.CurrentTheme.Name)),
        });
        var body = IssueLink.Body(new[] { (L.T("Qué pasó"), what), (L.T("Qué esperaba"), expected), (L.T("Datos del programa"), data) });
        _title = IssueLink.Title(what, L.F("Problema en SPECS OPTIMUS {0}", AppInfo.Version));
        (_url, _body) = IssueLink.Build(IssueLink.Template(L.Lang), _title, body);
        Preview.Text = s is null ? L.T("Preparando el texto…") : L.F("Título: {0}", _title) + "\n\n" + _body;

        // Última revisión: si quedara un dato personal, no se manda.
        var leaks = s?.Leaks(_title + "\n" + what + "\n" + expected) ?? new();
        OpenButton.IsEnabled = CopyButton.IsEnabled = s is not null && leaks.Count == 0 && WhatBox.Text.Trim().Length > 0;
        Status.Text = leaks.Count > 0 ? L.F("Quedan datos personales ({0}): sacalos del texto para poder mandarlo.", string.Join(", ", leaks.Select(L.T)))
            : WhatBox.Text.Trim().Length == 0 ? L.T("Contá qué pasó para poder mandarlo.")
            : _body.Length < body.Length ? L.T("El texto es muy largo: se recortó. Con «Copiar» podés pegarlo en GitHub.") : "";
    }

    private void Text_Changed(object sender, TextChangedEventArgs e) => Draw();

    private void Open_Click(object sender, RoutedEventArgs e)
    {
        UpdateService.Open(_url);
        Status.Text = L.T("Se abrió el navegador. Revisá el texto y tocá el botón de GitHub para enviarlo.");
    }

    private void Copy_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Clipboard.SetText(L.F("Título: {0}", _title) + "\n\n" + _body);
            Status.Text = L.T("Texto copiado.");
        }
        catch (Exception ex) { Log.Warn($"Clipboard: {ex.Message}"); Status.Text = L.T("No se pudo copiar. Probá de nuevo."); }
    }

    private void Logs_Click(object sender, RoutedEventArgs e)
    {
        try { Process.Start(new ProcessStartInfo(Path.GetDirectoryName(Log.LogPath)!) { UseShellExecute = true })?.Dispose(); }
        catch (Exception ex) { Log.Warn($"Open logs: {ex.Message}"); }
    }
}
