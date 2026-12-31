using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Threading;
using Specs.Core;

namespace Specs.Services;

/// <summary>
/// Modo juego: cuando un programa ocupa toda la pantalla en primer plano (un juego en pantalla completa o sin bordes),
/// pasa el equipo a máximo rendimiento, libera memoria RAM y cierra los programas que el usuario eligió.
/// Al terminar el juego vuelve el plan de energía anterior.
/// </summary>
public sealed class GameModeService
{
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out int pid);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hWnd, out RECT r);
    [DllImport("user32.dll")] private static extern IntPtr GetShellWindow();
    [DllImport("user32.dll")] private static extern IntPtr GetDesktopWindow();
    [DllImport("user32.dll")] private static extern int GetWindowLong(IntPtr hWnd, int index);
    private const int GWL_STYLE = -16, WS_CAPTION = 0x00C00000;
    [DllImport("powrprof.dll")] internal static extern uint PowerGetEffectiveOverlayScheme(out Guid overlay);
    [DllImport("powrprof.dll")] internal static extern uint PowerSetActiveOverlayScheme(Guid overlay);
    [StructLayout(LayoutKind.Sequential)] private struct RECT { public int Left, Top, Right, Bottom; }

    private static readonly Guid HighPerf = new("8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c");
    private static readonly Guid Ultimate = new("e9a42b02-d5df-448d-aa00-03f14749eb61");
    private static readonly Guid BestPerformanceOverlay = new("ded574b5-45a0-4f42-8737-46345c09c238");

    /// <summary>Programas de pantalla completa que no son juegos.</summary>
    private static readonly HashSet<string> NotGames = new(StringComparer.OrdinalIgnoreCase)
    {
        "explorer", "SPECS", "chrome", "msedge", "firefox", "opera", "opera_gx", "brave", "vivaldi", "iexplore",
        "vlc", "mpc-hc64", "mpc-hc", "mpc-be64", "PotPlayerMini64", "wmplayer", "Microsoft.Media.Player", "Video.UI",
        "ApplicationFrameHost", "SearchHost", "StartMenuExperienceHost", "ShellExperienceHost", "LockApp",
        "Teams", "ms-teams", "Zoom", "WWAHost", "Netflix", "Spotify", "mpv", "PowerToys.PowerLauncher", "POWERPNT", "Photos", "Microsoft.Photos", "obs64", "TextInputHost", "steamwebhelper",
    };

    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(3) };
    private int _candidatePid, _candidateHits;
    private int _gamePid;
    private string _gameName = "";
    private DateTime _lastSeen;
    private bool _recovered;
    /// <summary>El modo juego hizo sus cambios para el juego en curso (si no, solo se lo detectó).</summary>
    private bool _acting;

    public static GameModeService? Instance { get; private set; }
    public bool IsActive => _gamePid != 0;
    /// <summary>El modo juego está manejando la energía: los perfiles no la tocan.</summary>
    public bool OwnsPower => _acting && AppSettings.Current.GameModePower;
    /// <summary>Un perfil necesita saber si hay un juego, aunque el modo juego esté apagado.</summary>
    public Func<bool>? DetectionNeeded { get; set; }
    /// <summary>Empezó o terminó un juego.</summary>
    public event Action? GameChanged;
    public string Status { get; private set; } = SafeMode.Active ? "No disponible en modo seguro." : "Esperando un juego…";
    public event Action? StatusChanged;

    public GameModeService()
    {
        Instance = this;
        _timer.Tick += (_, _) => Tick();
    }

    public void Sync()
    {
        if (SafeMode.Active) return;
        // Si la sesión anterior se cortó durante un juego, el plan de energía quedó cambiado.
        if (!_recovered) { _recovered = true; if (!IsActive) RestorePower(); }
        bool enabled = AppSettings.Current.GameModeEnabled, detect = DetectionNeeded?.Invoke() == true;
        if (enabled)
        {
            _timer.Start();
            if (IsActive && !_acting) Act(_gamePid, _gameName);
            else SetStatus(IsActive ? Status : "Activado: esperando un juego en pantalla completa.");
        }
        else
        {
            if (_acting) Undo("Modo juego desactivado");
            if (detect) _timer.Start();
            else { _timer.Stop(); if (IsActive) Forget(); }
            SetStatus("Desactivado.");
        }
    }

    private void SetStatus(string s) { Status = s; StatusChanged?.Invoke(); }

    private void Tick()
    {
        try
        {
            var (pid, name, full) = Foreground();
            if (IsActive)
            {
                bool alive = ProcessAlive(_gamePid);
                if (pid == _gamePid && full) _lastSeen = DateTime.Now;
                if (!alive || DateTime.Now - _lastSeen > TimeSpan.FromMinutes(2)) End(alive ? L.F("{0} dejó la pantalla completa", _gameName) : L.F("{0} se cerró", _gameName));
                return;
            }
            if (full && pid > 0 && !NotGames.Contains(name))
            {
                _candidateHits = pid == _candidatePid ? _candidateHits + 1 : 1;
                _candidatePid = pid;
                if (_candidateHits >= 3) Begin(pid, name);   // ~9 s seguidos en pantalla completa
            }
            else { _candidatePid = 0; _candidateHits = 0; }
        }
        catch (Exception ex) { Log.Warn($"Game mode: {ex.Message}"); }
    }

    private static (int pid, string name, bool fullscreen) Foreground()
    {
        var hwnd = GetForegroundWindow();
        if (hwnd == IntPtr.Zero || hwnd == GetShellWindow() || hwnd == GetDesktopWindow()) return (0, "", false);
        GetWindowThreadProcessId(hwnd, out int pid);
        if (pid == Environment.ProcessId) return (0, "", false);
        string name;
        try { using var p = Process.GetProcessById(pid); name = p.ProcessName; } catch { return (0, "", false); }
        if (!GetWindowRect(hwnd, out var r)) return (pid, name, false);
        var scr = System.Windows.Forms.Screen.FromHandle(hwnd).Bounds;
        // pantalla completa = cubre todo el monitor y no tiene barra de título (una ventana maximizada normal sí la tiene)
        bool caption = (GetWindowLong(hwnd, GWL_STYLE) & WS_CAPTION) == WS_CAPTION;
        bool full = !caption && r.Left <= scr.Left && r.Top <= scr.Top && r.Right >= scr.Right && r.Bottom >= scr.Bottom;
        return (pid, name, full);
    }

    private static bool ProcessAlive(int pid)
    {
        try { using var p = Process.GetProcessById(pid); return !p.HasExited; } catch { return false; }
    }

    private void Begin(int pid, string name)
    {
        _gamePid = pid; _gameName = name; _lastSeen = DateTime.Now;
        if (AppSettings.Current.GameModeEnabled) Act(pid, name);
        GameChanged?.Invoke();
    }

    private void Act(int pid, string name)
    {
        var s = AppSettings.Current;
        _acting = true;
        var done = new List<string>();
        if (s.GameModePower && SetPerformancePower()) done.Add(L.T("máximo rendimiento"));
        if (s.GameModeRam)
        {
            // Conjuntos de trabajo, caché del sistema y lista en espera de baja prioridad (lo seguro); en segundo plano.
            _ = Task.Run(() =>
            {
                try { MemoryOptimizer.Optimize(new MemoryOptimizer.Options(true, true, true, false, false, false)); }
                catch (Exception ex) { Log.Warn($"Game mode RAM: {ex.Message}"); }
            });
            done.Add(L.T("RAM liberada"));
        }
        if (s.GameModeCloseApps && s.GameModeApps.Count > 0)
        {
            int closed = CloseApps(s.GameModeApps, s.GameModeForceClose);
            if (closed > 0) done.Add(L.F("{0} programa(s) cerrados", closed));
        }
        string what = done.Count > 0 ? string.Join(", ", done) : L.T("sin cambios");
        SetStatus(L.F("Activo para «{0}»: {1}.", name, what));
        Log.Info($"Game mode ON for {name}: {what}");
        if (s.GameModeNotify) App.Tray?.Notify("Modo juego activado", $"{name}: {what}.");
    }

    private void End(string why)
    {
        if (_acting) Undo(why);
        Forget();
        SetStatus(AppSettings.Current.GameModeEnabled ? L.F("{0}. Esperando el próximo juego…", why) : "Desactivado.");
    }

    private void Undo(string why)
    {
        _acting = false;
        RestorePower();
        Log.Info($"Game mode OFF: {why}");
        if (AppSettings.Current.GameModeNotify) App.Tray?.Notify("Modo juego terminado", L.F("{0}. Se restauró el plan de energía.", why));
    }

    private void Forget()
    {
        _gamePid = 0; _gameName = ""; _candidatePid = 0; _candidateHits = 0;
        GameChanged?.Invoke();
    }

    // ---------- energía ----------

    private bool SetPerformancePower()
    {
        try
        {
            string list = Powercfg("/list");
            Guid? target = list.Contains(Ultimate.ToString(), StringComparison.OrdinalIgnoreCase) ? Ultimate
                         : list.Contains(HighPerf.ToString(), StringComparison.OrdinalIgnoreCase) ? HighPerf : null;
            if (target is { } g)
            {
                var active = ParseGuid(Powercfg("/getactivescheme"));
                if (active == g) return true;
                if (active is not { } current) return false;   // sin saber cuál había, no se cambia
                var st = AppSettings.Current;
                st.GameModePrevScheme = PowerPlanRules.Remember(st.GameModePrevScheme, current);
                st.SaveNow();
                Powercfg($"/setactive {g}");
                return true;
            }
            // Equipos con «Modo de energía» (sin plan de alto rendimiento): se usa el modo «Mejor rendimiento».
            if (PowerGetEffectiveOverlayScheme(out var cur) == 0)
            {
                if (cur == BestPerformanceOverlay) return true;
                var st = AppSettings.Current;
                st.GameModePrevOverlay = PowerPlanRules.Remember(st.GameModePrevOverlay, cur);
                st.SaveNow();
                return PowerSetActiveOverlayScheme(BestPerformanceOverlay) == 0;
            }
        }
        catch (Exception ex) { Log.Warn($"Game mode power: {ex.Message}"); }
        return false;
    }

    /// <summary>Vuelve al plan guardado. Lo que no se pueda restaurar queda guardado para el próximo arranque.</summary>
    private static void RestorePower()
    {
        var st = AppSettings.Current;
        if (st.GameModePrevScheme.Length == 0 && st.GameModePrevOverlay.Length == 0) return;
        try
        {
            if (st.GameModePrevScheme.Length > 0)
            {
                var (g, fallback) = PowerPlanRules.SchemeToRestore(st.GameModePrevScheme, Powercfg("/list"));
                if (g is { } plan)
                {
                    if (fallback) Log.Warn($"Game mode: el plan de energía {st.GameModePrevScheme} ya no existe; se activa Equilibrado.");
                    Powercfg($"/setactive {plan}");
                    if (ParseGuid(Powercfg("/getactivescheme")) == plan) { st.GameModePrevScheme = ""; Log.Info($"Game mode: plan de energía restaurado ({plan})."); }
                    else Log.Warn($"Game mode: no se pudo activar el plan {plan}.");
                }
            }
            if (Guid.TryParse(st.GameModePrevOverlay, out var o) && PowerSetActiveOverlayScheme(o) == 0) st.GameModePrevOverlay = "";
        }
        catch (Exception ex) { Log.Warn($"Game mode restore: {ex.Message}"); }
        st.SaveNow();
    }

    internal static Guid? ParseGuid(string text)
    {
        var m = System.Text.RegularExpressions.Regex.Match(text, "[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}");
        return m.Success ? Guid.Parse(m.Value) : null;
    }

    internal static string Powercfg(string args)
    {
        var psi = new ProcessStartInfo(System.IO.Path.Combine(Environment.SystemDirectory, "powercfg.exe"), args)
        { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true };
        using var p = Process.Start(psi)!;
        string o = p.StandardOutput.ReadToEnd();
        p.WaitForExit(5000);
        return o;
    }

    // ---------- programas a cerrar ----------

    private static int CloseApps(IEnumerable<string> names, bool force)
    {
        int n = 0;
        foreach (var raw in names)
        {
            var name = System.IO.Path.GetFileNameWithoutExtension(raw.Trim());
            if (name.Length == 0) continue;
            foreach (var p in Process.GetProcessesByName(name))
            {
                try
                {
                    if (p.Id == Environment.ProcessId) continue;
                    bool closed = p.MainWindowHandle != IntPtr.Zero && p.CloseMainWindow() && p.WaitForExit(5000);
                    if (!closed && force) { p.Kill(); closed = true; }
                    if (closed) n++;
                }
                catch (Exception ex) { Log.Warn($"Game mode close {name}: {ex.Message}"); }
                finally { p.Dispose(); }
            }
        }
        return n;
    }

    /// <summary>Al salir del programa con un juego en curso se restaura el plan de energía.</summary>
    public void Shutdown() { if (IsActive) RestorePower(); }
}
