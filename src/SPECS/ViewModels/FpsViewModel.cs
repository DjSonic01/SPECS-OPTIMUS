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

    private readonly LiveMonitorViewModel _live;
    private bool _liveSubscribed;
    private string _systemText = "";

    public FpsViewModel(LiveMonitorViewModel live)
    {
        _live = live;
        _timer.Tick += (_, _) => Tick();
        ThemeService.ThemeChanged += () => OnPropertyChanged(nameof(TextBrush));
        FpsSessionStore.Changed += () => Application.Current?.Dispatcher.BeginInvoke(RefreshSessions);
        ClearSessionsCommand = new RelayCommand(() =>
        {
            if (Msg.Show("¿Borrar todo el historial de partidas?", "SPECS OPTIMUS", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
                FpsSessionStore.Clear();
        });
        RefreshSessions();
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
    public string HotkeyText => HotkeyService.Get("fps") is { Length: > 0 } k ? k : "sin atajo (se configura en Configuración)";

    // Datos del sistema en el contador
    public bool ShowCpu { get => AppSettings.Current.FpsShowCpu; set { AppSettings.Current.FpsShowCpu = value; Save(); OnPropertyChanged(); SyncLive(); } }
    public bool ShowGpu { get => AppSettings.Current.FpsShowGpu; set { AppSettings.Current.FpsShowGpu = value; Save(); OnPropertyChanged(); SyncLive(); } }
    public bool ShowRam { get => AppSettings.Current.FpsShowRam; set { AppSettings.Current.FpsShowRam = value; Save(); OnPropertyChanged(); SyncLive(); } }
    public string SystemText { get => _systemText; private set => Set(ref _systemText, value); }

    private void SyncLive()
    {
        bool need = IsEnabled && (ShowCpu || ShowGpu || ShowRam);
        if (need && !_liveSubscribed) { _live.Subscribe(this); _liveSubscribed = true; }
        else if (!need && _liveSubscribed) { _live.Unsubscribe(this); _liveSubscribed = false; SystemText = ""; }
    }

    private string BuildSystemText()
    {
        var lines = new List<string>();
        if (ShowCpu) lines.Add($"CPU {_live.Cpu.CurrentValue:0} %" + (_live.CpuTempValue > 0 ? $"  {_live.CpuTempValue:0} °C" : ""));
        if (ShowGpu && _live.HasGpu) lines.Add($"GPU {_live.Gpu.CurrentValue:0} %" + (_live.GpuTempValue > 0 ? $"  {_live.GpuTempValue:0} °C" : ""));
        if (ShowRam) lines.Add($"RAM {_live.Ram.CurrentValue:0} %");
        return string.Join("\n", lines);
    }

    // ---------- historial de partidas ----------
    public bool RecordSessions { get => AppSettings.Current.FpsRecordSessions; set { AppSettings.Current.FpsRecordSessions = value; Save(); OnPropertyChanged(); } }
    public bool Background { get => AppSettings.Current.FpsBackground; set { AppSettings.Current.FpsBackground = value; Save(); OnPropertyChanged(); Sync(); } }
    public System.Collections.ObjectModel.ObservableCollection<FpsSession> Sessions { get; } = new();
    private FpsSession? _selectedSession;
    public FpsSession? SelectedSession
    {
        get => _selectedSession;
        set
        {
            Set(ref _selectedSession, value);
            SessionSeries = value is null ? Array.Empty<Controls.IChartSeries>() : new Controls.IChartSeries[] { new StaticSeries("FPS", value.Samples.Select(x => (double)x).ToList(), "Chart1Brush") };
            SessionMax = value is null ? 60 : Math.Max(30, Math.Ceiling(value.MaxFps / 30) * 30);
            var prev = value is null ? null : FpsSessionStore.PreviousOf(value);
            SessionCompare = value is null ? "" : prev is null ? "Primera partida registrada de este juego."
                : L.F("Comparado con la partida anterior ({0}): promedio {1}, 1 % bajo {2}.", prev.DateText, Delta(value.AvgFps, prev.AvgFps), Delta(value.Low1, prev.Low1));
            OnPropertyChanged(nameof(SessionSeries)); OnPropertyChanged(nameof(SessionMax)); OnPropertyChanged(nameof(SessionCompare)); OnPropertyChanged(nameof(HasSession));
        }
    }
    public IReadOnlyList<Controls.IChartSeries> SessionSeries { get; private set; } = Array.Empty<Controls.IChartSeries>();
    public double SessionMax { get; private set; } = 60;
    public string SessionCompare { get; private set; } = "";
    public bool HasSession => SelectedSession is not null;
    public bool HasSessions => Sessions.Count > 0;
    public RelayCommand ClearSessionsCommand { get; }

    private static string Delta(double now, double before) =>
        before <= 0 ? "—" : $"{(now - before) / before * 100:+0;-0;0} % ({before:0} → {now:0})";

    private void RefreshSessions()
    {
        var sel = SelectedSession;
        Sessions.Clear();
        foreach (var x in FpsSessionStore.Items.OrderByDescending(x => x.Start)) Sessions.Add(x);
        SelectedSession = sel is not null && Sessions.Contains(sel) ? sel : Sessions.FirstOrDefault();
        OnPropertyChanged(nameof(HasSessions));
    }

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

    public void RefreshHotkey() => OnPropertyChanged(nameof(HotkeyText));

    public void Sync()
    {
        if (SafeMode.Active) return;
        OnPropertyChanged(nameof(HotkeyText));
        SyncLive();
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
            // Con «registrar partidas en segundo plano» el monitor sigue midiendo aunque el contador esté oculto.
            if (Background && RecordSessions) FpsMonitor.Instance.Start(); else FpsMonitor.Instance.Stop();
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
                StatusText = L.F("Midiendo «{0}» ({1}): {2:0.0} FPS", r.Process, r.Api, fps);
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
            if (_liveSubscribed) SystemText = BuildSystemText();
            _overlay?.KeepOnTop();
        }
        catch (Exception ex) { Log.Warn($"FPS tick: {ex.Message}"); }
    }
}

/// <summary>Serie fija para graficar una partida guardada.</summary>
public sealed class StaticSeries : Controls.IChartSeries
{
    public StaticSeries(string name, IReadOnlyList<double> values, string colorKey) { Name = name; Values = values; ColorKey = colorKey; }
    public string Name { get; }
    public IReadOnlyList<double> Values { get; }
    public int Count => Values.Count;
    public string ColorKey { get; }
}
