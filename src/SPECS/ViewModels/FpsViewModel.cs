using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using Specs.Core;
using Specs.Services;

namespace Specs.ViewModels;

/// <summary>Contador de FPS superpuesto (overlay) sobre juegos y programas.</summary>
public sealed class FpsViewModel : ObservableObject
{
    private readonly DispatcherTimer _timer = new(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(250) };
    private Views.FpsOverlay? _overlay;
    private string _fpsText = "—", _detailText = "", _processText = "", _statusText = "";
    private double _fpsValue;

    public FpsViewModel()
    {
        _timer.Tick += (_, _) => Tick();
        ThemeService.ThemeChanged += () => OnPropertyChanged(nameof(TextBrush));
    }

    public static string[] Corners { get; } = { "Arriba a la izquierda", "Arriba a la derecha" };
    public string[] CornerNames => Corners;
    public string[] FontNames => FontCatalog.Names.Where(n => n != FontCatalog.ThemeDefault).ToArray();
    public string[] ColorNames => WidgetViewModel.ColorPalette.Skip(1).Select(c => c.Name).ToArray();

    private static void Save() => AppSettings.Current.Save();

    public bool IsEnabled
    {
        get => AppSettings.Current.FpsEnabled;
        set { AppSettings.Current.FpsEnabled = value; Save(); OnPropertyChanged(); OnPropertyChanged(nameof(ToggleText)); Sync(); }
    }

    public string ToggleText => IsEnabled ? "Ocultar contador de FPS" : "Mostrar contador de FPS";

    public string Corner
    {
        get => Corners.Contains(AppSettings.Current.FpsCorner) ? AppSettings.Current.FpsCorner : Corners[0];
        set { AppSettings.Current.FpsCorner = value; Save(); OnPropertyChanged(); _overlay?.Reposition(); }
    }

    public double Scale
    {
        get => Math.Clamp(AppSettings.Current.FpsScale, 0.5, 3);
        set { AppSettings.Current.FpsScale = Math.Round(Math.Clamp(value, 0.5, 3), 2); Save(); OnPropertyChanged(); OnPropertyChanged(nameof(ScaleText)); }
    }
    public string ScaleText => $"{Scale * 100:0} %";

    public string FontName
    {
        get => FontCatalog.IsKnown(AppSettings.Current.FpsFont) ? AppSettings.Current.FpsFont : "Bahnschrift";
        set { AppSettings.Current.FpsFont = value; Save(); OnPropertyChanged(); OnPropertyChanged(nameof(FontFamily)); OnPropertyChanged(nameof(EffectiveFontSize)); }
    }
    public FontFamily FontFamily => FontCatalog.Get(FontName);

    public double FontSize
    {
        get => Math.Clamp(AppSettings.Current.FpsFontSize, 10, 72);
        set { AppSettings.Current.FpsFontSize = Math.Round(Math.Clamp(value, 10, 72)); Save(); OnPropertyChanged(); OnPropertyChanged(nameof(EffectiveFontSize)); OnPropertyChanged(nameof(DetailFontSize)); }
    }
    public double EffectiveFontSize => FontSize * FontCatalog.Scale(FontName);
    public double DetailFontSize => Math.Max(9, FontSize * 0.45);

    public string ColorName
    {
        get => AppSettings.Current.FpsColor;
        set { AppSettings.Current.FpsColor = value; Save(); OnPropertyChanged(); OnPropertyChanged(nameof(TextBrush)); }
    }
    public Brush TextBrush => WidgetViewModel.BrushFor(ColorName) ?? Brushes.Lime;

    public double TextOpacity
    {
        get => Math.Clamp(AppSettings.Current.FpsTextOpacity, 0.2, 1);
        set { AppSettings.Current.FpsTextOpacity = Math.Round(Math.Clamp(value, 0.2, 1), 2); Save(); OnPropertyChanged(); OnPropertyChanged(nameof(TextOpacityText)); }
    }
    public string TextOpacityText => $"{TextOpacity * 100:0} %";

    public double BgOpacity
    {
        get => Math.Clamp(AppSettings.Current.FpsBgOpacity, 0, 1);
        set { AppSettings.Current.FpsBgOpacity = Math.Round(Math.Clamp(value, 0, 1), 2); Save(); OnPropertyChanged(); OnPropertyChanged(nameof(BgOpacityText)); }
    }
    public string BgOpacityText => $"{BgOpacity * 100:0} %";

    public bool ShowFrameTime { get => AppSettings.Current.FpsShowFrameTime; set { AppSettings.Current.FpsShowFrameTime = value; Save(); OnPropertyChanged(); } }
    public bool ShowLow { get => AppSettings.Current.FpsShowLow; set { AppSettings.Current.FpsShowLow = value; Save(); OnPropertyChanged(); } }
    public bool ShowProcess { get => AppSettings.Current.FpsShowProcess; set { AppSettings.Current.FpsShowProcess = value; Save(); OnPropertyChanged(); } }
    public bool Hotkey { get => AppSettings.Current.FpsHotkey; set { AppSettings.Current.FpsHotkey = value; Save(); OnPropertyChanged(); _overlayHost?.ApplyHotkey(); } }

    // ---------- lectura ----------
    public string FpsText { get => _fpsText; private set => Set(ref _fpsText, value); }
    public double FpsValue { get => _fpsValue; private set => Set(ref _fpsValue, value); }
    public string DetailText { get => _detailText; private set => Set(ref _detailText, value); }
    public string ProcessText { get => _processText; private set => Set(ref _processText, value); }
    public string StatusText { get => _statusText; private set => Set(ref _statusText, value); }
    public bool HasDetail => DetailText.Length > 0;
    public bool IsAdmin => CleanupService.IsAdmin();
    public bool IsNotAdmin => !IsAdmin;

    public RelayCommand ToggleCommand => new(() => IsEnabled = !IsEnabled);

    /// <summary>Ventana invisible que recibe la tecla rápida (se crea en Sync).</summary>
    private Views.FpsHotkeyHost? _overlayHost;

    public void Sync()
    {
        _overlayHost ??= new Views.FpsHotkeyHost(this);
        _overlayHost.ApplyHotkey();

        if (IsEnabled)
        {
            FpsMonitor.Instance.Start();
            if (_overlay is null)
            {
                _overlay = new Views.FpsOverlay { DataContext = this };
                _overlay.Closed += (_, _) => _overlay = null;
                _overlay.Show();
            }
            _timer.Start();
            Tick();
        }
        else
        {
            _timer.Stop();
            _overlay?.Close();
            FpsMonitor.Instance.Stop();
            FpsText = "—"; DetailText = ""; ProcessText = "";
            StatusText = "El contador está apagado.";
        }
    }

    private void Tick()
    {
        try
        {
            var r = FpsMonitor.Instance.IsRunning ? FpsMonitor.Instance.Read() : null;
            if (r?.Fps is { } fps)
            {
                FpsValue = fps;
                FpsText = $"{fps:0}";
                var parts = new List<string>();
                if (ShowFrameTime && r.FrameTimeMs is { } ft) parts.Add($"{ft:0.0} ms");
                if (ShowLow && r.Low1 is { } low) parts.Add($"1% {low:0}");
                DetailText = string.Join("  ·  ", parts);
                ProcessText = ShowProcess ? $"{r.Process} · {r.Api}" : "";
                StatusText = $"Midiendo «{r.Process}» ({r.Api}): {fps:0.0} FPS";
            }
            else
            {
                FpsValue = 0;
                FpsText = "—";
                DetailText = FpsMonitor.Instance.IsRunning ? "" : IsAdmin ? "iniciando…" : "requiere administrador";
                ProcessText = ShowProcess && r is { Process.Length: > 0 } ? r.Process : "";
                StatusText = FpsMonitor.Instance.IsRunning
                    ? "Esperando un juego o programa que esté dibujando cuadros (abrí un juego en modo ventana o pantalla completa sin bordes)."
                    : FpsMonitor.Instance.Status;
            }
            OnPropertyChanged(nameof(HasDetail));
            _overlay?.KeepOnTop();
        }
        catch (Exception ex) { Log.Warn($"FPS tick: {ex.Message}"); }
    }
}
