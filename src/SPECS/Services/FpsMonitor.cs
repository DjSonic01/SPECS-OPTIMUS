using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Diagnostics.Tracing;
using Microsoft.Diagnostics.Tracing.Session;
using Specs.Core;

namespace Specs.Services;

/// <summary>Lectura de FPS de un proceso.</summary>
public sealed record FpsReading(int Pid, string Process, double? Fps, double? FrameTimeMs, double? Low1, string Api);

/// <summary>
/// Contador de FPS independiente del fabricante de la placa de video (integradas, NVIDIA, AMD e Intel).
/// Usa el mismo método que PresentMon / FrameView: escucha los eventos ETW que Windows emite cada vez que
/// un programa presenta un cuadro (DXGI para DirectX 10/11/12 y la mayoría de Vulkan/OpenGL modernos, Direct3D 9,
/// y como respaldo el núcleo gráfico DxgKrnl). No inyecta nada en los juegos (no lo detectan los antitrampas).
/// Requiere permisos de administrador: Windows sólo permite sesiones ETW en tiempo real a administradores.
/// </summary>
public sealed class FpsMonitor : IDisposable
{
    private static readonly Guid DxgiProvider = new("ca11c036-0102-4a2d-a6ad-f03cfed5d3c9");
    private static readonly Guid D3D9Provider = new("783aca0a-790e-4d7f-8451-aa850511c6b9");
    private static readonly Guid DxgKrnlProvider = new("802ec45a-1e99-4b83-9920-87c98277ba9d");
    private const int DxgiPresentStart = 42, DxgiPresentMpoStart = 55, D3D9PresentStart = 1, DxgKrnlPresentInfo = 184;
    // Palabras clave tomadas de los manifiestos que usa PresentMon (Present_Start de DXGI/D3D9, Present_Info de DxgKrnl).
    private const ulong DxgiPresentKeyword = 0x8000000000000002, D3D9PresentKeyword = 0x8000000000000002, DxgKrnlPresentKeyword = 0x8000000;
    private const string SessionName = "SPECS-Optimus-FPS";
    // Nombre usado por versiones anteriores (para cerrar una sesión que haya quedado abierta).
    private static readonly string[] LegacySessionNames = { "SPECS-" + "DjSonic-FPS" };

    private readonly FpsTracker _tracker = new();
    private readonly object _gate = new();
    private readonly int _ownPid = Environment.ProcessId;
    private TraceEventSession? _session;
    private Timer? _flush;
    private Timer? _sessionTimer;

    // ---------- historial de partidas ----------
    private sealed class LiveSession
    {
        public string Name = "", Api = "";
        public DateTime Start;
        public readonly List<float> Samples = new();
        public int Ticks, Foreground, Idle;
    }
    private readonly Dictionary<int, LiveSession> _sessions = new();

    /// <summary>Programas que dibujan cuadros pero no son juegos (no se registran como partidas).</summary>
    private static readonly HashSet<string> NotGames = new(StringComparer.OrdinalIgnoreCase)
    {
        "chrome", "msedge", "firefox", "opera", "opera_gx", "brave", "vivaldi", "msedgewebview2", "Discord", "Spotify",
        "steamwebhelper", "EpicGamesLauncher", "obs64", "vlc", "mpc-hc64", "PotPlayerMini64", "Teams", "ms-teams", "Zoom",
        "Code", "devenv", "Photoshop", "explorer", "WINWORD", "EXCEL", "POWERPNT", "Outlook", "olk", "Notion", "Slack",
    };
    private int _generation;
    private volatile bool _running;

    public static FpsMonitor Instance { get; } = new();

    public string Status { get; private set; } = "Detenido";
    public bool IsRunning => _running;
    /// <summary>Hay una partida que se está registrando.</summary>
    public bool HasSession { get { lock (_gate) return _sessions.Values.Any(s => s.Foreground > 0 && s.Foreground >= s.Ticks / 2); } }

    public void Start()
    {
        if (_running) return;
        bool admin;
        try { admin = TraceEventSession.IsElevated() ?? false; } catch { admin = false; }
        if (!admin)
        {
            Status = "Requiere administrador: el contador lee los eventos de video de Windows (ETW). Usá «Ejecutar como administrador».";
            return;
        }
        _running = true;
        Status = "Iniciando…";
        int gen = Interlocked.Increment(ref _generation);
        new Thread(() => Run(gen)) { IsBackground = true, Name = "SPECS FPS (ETW)" }.Start();
    }

    private void Run(int gen)
    {
        TraceEventSession? session = null;
        try
        {
            // Si quedó una sesión con este nombre (cierre inesperado), TraceEvent la reemplaza.
            session = new TraceEventSession(SessionName) { StopOnDispose = true, BufferSizeMB = 8, BufferQuantumKB = 64 };
            lock (_gate) { if (gen != _generation) { session.Dispose(); return; } _session = session; }
            // Igual que PresentMon: sólo las palabras clave y los eventos de «presentar cuadro» (filtro por ID).
            // Así el resto de los programas que dibujan con DirectX (navegadores incluidos) no generan eventos de más.
            session.EnableProvider(DxgiProvider, TraceEventLevel.Informational, DxgiPresentKeyword,
                new TraceEventProviderOptions { EventIDsToEnable = new List<int> { DxgiPresentStart, DxgiPresentMpoStart } });
            session.EnableProvider(D3D9Provider, TraceEventLevel.Informational, D3D9PresentKeyword,
                new TraceEventProviderOptions { EventIDsToEnable = new List<int> { D3D9PresentStart } });
            // DxgKrnl: sólo «Present_Info» (palabra clave Present), respaldo para Vulkan/OpenGL que no pasan por DXGI.
            session.EnableProvider(DxgKrnlProvider, TraceEventLevel.Informational, DxgKrnlPresentKeyword,
                new TraceEventProviderOptions { EventIDsToEnable = new List<int> { DxgKrnlPresentInfo } });
            session.Source.AllEvents += OnEvent;
            // Windows entrega los eventos en tiempo real por tandas (cada ~1 s); forzamos la entrega 5 veces por segundo.
            _flush = new Timer(_ => { try { _session?.Flush(); } catch (Exception ex) { Log.Once("FPS flush", ex); } }, null, 200, 200);
            _sessionTimer = new Timer(_ => { try { UpdateSessions(); } catch (Exception ex) { Log.Warn($"FPS sessions: {ex.Message}"); } }, null, 1000, 1000);
            Status = "Midiendo";
            Log.Info("FPS monitor ETW session started.");
            session.Source.Process();   // bloquea hasta que se cierra la sesión
        }
        catch (Exception ex)
        {
            Log.Error("FPS monitor failed", ex);
            if (gen == _generation) Status = L.F("No se pudo iniciar el contador: {0}", ex.Message);
        }
        finally
        {
            if (gen == _generation) _running = false;
        }
    }

    private void OnEvent(TraceEvent e)
    {
        int id = (int)e.ID;
        PresentSource src;
        if (e.ProviderGuid == DxgiProvider && (id == DxgiPresentStart || id == DxgiPresentMpoStart)) src = PresentSource.Dxgi;
        else if (e.ProviderGuid == D3D9Provider && id == D3D9PresentStart) src = PresentSource.D3D9;
        else if (e.ProviderGuid == DxgKrnlProvider && id == DxgKrnlPresentInfo) src = PresentSource.Kernel;
        else return;

        int pid = e.ProcessID;
        if (pid <= 4 || pid == _ownPid) return;
        double ts = e.TimeStampRelativeMSec;
        long now = Stopwatch.GetTimestamp();
        lock (_gate) _tracker.OnPresent(pid, ts, src, now);
    }

    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out int pid);

    /// <summary>Procesos que dibujan pero no son juegos (compositor, shell, etc.).</summary>
    private static readonly HashSet<string> Ignored = new(StringComparer.OrdinalIgnoreCase)
    {
        "dwm", "explorer", "SPECS", "ShellExperienceHost", "StartMenuExperienceHost", "SearchHost", "SearchApp",
        "TextInputHost", "ApplicationFrameHost", "LockApp", "csrss", "ctfmon", "SystemSettings", "Widgets"
    };

    /// <summary>
    /// FPS del programa en primer plano (el juego). Si el primer plano no está dibujando (escritorio, SPECS, un lanzador),
    /// muestra el proceso que más cuadros está presentando.
    /// </summary>
    public FpsReading Read()
    {
        int fgPid = 0;
        try { GetWindowThreadProcessId(GetForegroundWindow(), out fgPid); } catch (Exception ex) { Log.Once("FPS foreground window", ex); }
        long now = Stopwatch.GetTimestamp();

        lock (_gate)
        {
            _tracker.Prune(now);
            int pid = fgPid;
            string name = ProcName(pid);
            var r = pid > 0 && pid != _ownPid && !Ignored.Contains(name) ? _tracker.Evaluate(pid, now) : default;
            if (r.Fps is null)
            {
                int best = 0; double bestFps = 0;
                foreach (var p in _tracker.Pids)
                {
                    if (Ignored.Contains(ProcName(p))) continue;
                    var e = _tracker.Evaluate(p, now);
                    if (e.Fps is { } f && f > bestFps) { bestFps = f; best = p; }
                }
                if (best != 0) { pid = best; name = ProcName(best); r = _tracker.Evaluate(best, now); }
            }
            return new FpsReading(pid, name, r.Fps, r.FrameTimeMs, r.Low1, r.Api ?? "");
        }
    }

    private static readonly Dictionary<int, (string Name, long At)> NameCache = new();

    private static string ProcName(int pid)
    {
        if (pid <= 0) return "";
        long now = Stopwatch.GetTimestamp();
        if (NameCache.TryGetValue(pid, out var c) && FpsTracker.TicksToMs(now - c.At) < 10_000) return c.Name;
        string n;
        try { using var p = Process.GetProcessById(pid); n = p.ProcessName; } catch { n = ""; }
        if (NameCache.Count > 512) NameCache.Clear();
        NameCache[pid] = (n, now);
        return n;
    }

    public void Stop()
    {
        TraceEventSession? s;
        try { _sessionTimer?.Dispose(); } catch { /* ya estaba cerrado */ }
        _sessionTimer = null;
        var pending = new List<FpsSession>();
        lock (_gate)
        {
            Interlocked.Increment(ref _generation);
            s = _session; _session = null;
            foreach (var (pid, ls) in _sessions) if (Finish(pid, ls) is { } fs) pending.Add(fs);
            _sessions.Clear();
            _tracker.Clear();
        }
        foreach (var fs in pending) FpsSessionStore.Add(fs);
        try { _flush?.Dispose(); } catch { /* ya estaba cerrado */ }
        _flush = null;
        try { s?.Dispose(); } catch (Exception ex) { Log.Warn($"FPS session close: {Log.Cause(ex)}"); }
        _running = false;
        Status = "Detenido";
    }

    public void Dispose() => Stop();

    /// <summary>Una vez por segundo: detecta partidas que empiezan y terminan y guarda sus estadísticas.</summary>
    private void UpdateSessions()
    {
        if (!AppSettings.Current.FpsRecordSessions) return;
        int fg = 0;
        try { GetWindowThreadProcessId(GetForegroundWindow(), out fg); } catch (Exception ex) { Log.Once("FPS session window", ex); }
        var finished = new List<FpsSession>();
        lock (_gate)
        {
            long now = Stopwatch.GetTimestamp();
            var pids = _tracker.Pids.ToList();
            foreach (var pid in pids)
            {
                string name = ProcName(pid);
                if (name.Length == 0 || Ignored.Contains(name) || NotGames.Contains(name)) continue;
                var e = _tracker.Evaluate(pid, now);
                bool active = e.Fps is >= 1;
                if (!_sessions.TryGetValue(pid, out var ls))
                {
                    if (!active) continue;
                    _sessions[pid] = ls = new LiveSession { Name = name, Start = DateTime.Now };
                    _tracker.ResetSession(pid);
                }
                if (active)
                {
                    ls.Samples.Add((float)e.Fps!.Value);
                    ls.Ticks++; ls.Idle = 0; ls.Api = e.Api;
                    if (pid == fg) ls.Foreground++;
                }
                else ls.Idle++;
            }
            foreach (var (pid, ls) in _sessions.ToList())
            {
                if (pids.Contains(pid) && ls.Idle < 10) continue;
                _sessions.Remove(pid);
                if (Finish(pid, ls) is { } fs) finished.Add(fs);
            }
        }
        foreach (var fs in finished)
        {
            Log.Info($"FPS session saved: {fs.Game} {fs.AvgFps:0} FPS");
            FpsSessionStore.Add(fs);
        }
    }

    /// <summary>Arma el registro de la partida, o null si fue demasiado corta o no estuvo en primer plano.</summary>
    private FpsSession? Finish(int pid, LiveSession ls)
    {
        if (ls.Ticks < 60 || ls.Foreground < ls.Ticks / 2 || ls.Samples.Count == 0) return null;
        var stats = _tracker.Session(pid);
        double avg = stats?.AverageFps ?? ls.Samples.Average(x => x);
        if (avg < 5) return null;
        double low = stats?.OnePercentLow ?? ls.Samples.Min();
        // hasta 600 puntos para el gráfico
        var pts = new List<float>();
        int bucket = Math.Max(1, (int)Math.Ceiling(ls.Samples.Count / 600.0));
        for (int i = 0; i < ls.Samples.Count; i += bucket)
            pts.Add(ls.Samples.Skip(i).Take(bucket).Average());
        return new FpsSession
        {
            Game = ls.Name, Api = ls.Api, Start = ls.Start, DurationSec = ls.Ticks,
            AvgFps = Math.Round(avg, 1), Low1 = Math.Round(low, 1), MinFps = ls.Samples.Min(), MaxFps = ls.Samples.Max(), Samples = pts,
        };
    }

    /// <summary>
    /// Si SPECS se cerró de golpe con el contador encendido, la sesión de Windows puede quedar abierta.
    /// Al arrancar (como administrador) se cierra si el contador no está en uso.
    /// </summary>
    public static void CloseOrphanSession()
    {
        try
        {
            if (!(TraceEventSession.IsElevated() ?? false)) return;
            var active = TraceEventSession.GetActiveSessionNames();
            foreach (var name in LegacySessionNames.Append(SessionName))
            {
                if (!active.Contains(name)) continue;
                using var s = TraceEventSession.GetActiveSession(name);
                s?.Stop();
                Log.Info($"Closed orphan FPS ETW session {name}.");
            }
        }
        catch (Exception ex) { Log.Warn($"Orphan FPS session: {ex.Message}"); }
    }
}
