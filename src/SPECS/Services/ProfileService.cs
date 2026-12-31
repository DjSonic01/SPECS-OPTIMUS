using System.Windows.Threading;
using Specs.Core;
using Specs.ViewModels;

namespace Specs.Services;

/// <summary>
/// Activa y apaga perfiles: guarda en disco lo que había, aplica lo que pide el perfil y al apagarlo vuelve atrás lo
/// que el usuario no haya cambiado. Qué perfil toca y qué se restaura lo decide <see cref="ProfileRules"/>.
/// </summary>
public sealed class ProfileService
{
    private readonly SettingsViewModel _settings;
    private readonly WidgetsViewModel _widgets;
    private readonly FpsViewModel _fps;
    private readonly ConfigExtrasViewModel _extras;
    private readonly GameModeService _game;
    private readonly SkinScheduleService _schedule;
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(30) };
    private readonly HashSet<string> _dismissed = new();
    private bool _started;
    /// <summary>El modo juego manejaba la energía al activar el perfil: la suya queda para cuando termine.</summary>
    private bool _powerPending;

    public ProfileService(SettingsViewModel settings, WidgetsViewModel widgets, FpsViewModel fps, ConfigExtrasViewModel extras,
        GameModeService game, SkinScheduleService schedule)
    {
        _settings = settings; _widgets = widgets; _fps = fps; _extras = extras; _game = game; _schedule = schedule;
        _timer.Tick += (_, _) => Evaluate();
        _game.DetectionNeeded = () => _started && ProfileRules.NeedsGameDetection(All);
        _game.GameChanged += Evaluate;
        _schedule.Held = () => Active is { Theme.Length: > 0 };
        _settings.MeasuringEnded += Evaluate;
        _widgets.Removed += index =>
        {
            ProfileRules.WidgetRemoved(AppSettings.Current.ProfileBackup, index);
            AppSettings.Current.Save();
        };
    }

    public static List<Profile> All => ProfileRules.Normalize(AppSettings.Current.Profiles);
    public string ActiveId { get; private set; } = "";
    public Profile? Active => All.FirstOrDefault(p => p.Id == ActiveId);
    /// <summary>Lo que no se pudo cambiar del perfil activo ("" = todo bien).</summary>
    public string Problem { get; private set; } = "";
    public event Action? Changed;

    /// <summary>Al abrir el programa: se deshace lo que haya quedado puesto y se activa lo que toque.</summary>
    public void Start()
    {
        if (SafeMode.Active) return;
        _started = true;
        Restore();
        _timer.Start();
        _game.Sync();
        Evaluate();
    }

    public void Activate(string id)
    {
        if (!_started) return;
        AppSettings.Current.ActiveProfile = id;
        _dismissed.Remove(id);
        Evaluate();
        AppSettings.Current.Save();
    }

    /// <summary>Apaga el perfil; los automáticos esperan a que termine lo que los activó.</summary>
    public void TurnOff()
    {
        if (!_started) return;
        foreach (var p in All)
            if (ProfileRules.Triggered(p, _game.IsActive, DateTime.Now)) _dismissed.Add(p.Id);
        AppSettings.Current.ActiveProfile = "";
        Evaluate();
        AppSettings.Current.Save();
    }

    /// <summary>Guarda la lista editada; si cambió el perfil activo, se vuelve a aplicar.</summary>
    public void Save(List<Profile> profiles, string? edited = null)
    {
        AppSettings.Current.Profiles = profiles;
        if (!profiles.Any(p => p.Id == AppSettings.Current.ActiveProfile)) AppSettings.Current.ActiveProfile = "";
        AppSettings.Current.Save();
        if (_started)
        {
            _game.Sync();
            Evaluate(edited is not null && edited == ActiveId);
        }
        Changed?.Invoke();
    }

    public void Evaluate() => Evaluate(false);

    private void Evaluate(bool again)
    {
        if (!_started || _settings.Measuring) return;
        var all = All;
        var now = DateTime.Now;
        _dismissed.RemoveWhere(id => all.FirstOrDefault(p => p.Id == id) is not { } p || !ProfileRules.Triggered(p, _game.IsActive, now));
        var target = ProfileRules.Decide(all, AppSettings.Current.ActiveProfile, _game.IsActive, now, _dismissed);
        if (target == ActiveId && !again)
        {
            if (_powerPending && !_game.OwnsPower && Active is { } waiting) LatePower(waiting);
            return;
        }
        try
        {
            Restore();
            ActiveId = target;
            Problem = "";
            if (all.FirstOrDefault(p => p.Id == target) is { } profile) Apply(profile);
            Log.Info($"Profile: {(target.Length > 0 ? target : "none")}");
        }
        catch (Exception ex) { Log.Error($"Profile {target} failed", ex); }
        _schedule.Check();
        Changed?.Invoke();
    }

    private void Apply(Profile p)
    {
        var current = Read(new[] { ProfileRules.KeyTheme, ProfileRules.KeyAccent, ProfileRules.KeyAnimate, ProfileRules.KeyWidgets, ProfileRules.KeyFps, ProfileRules.KeyAlerts }, "");
        string power = "";
        _powerPending = p.Power.Length > 0 && _game.OwnsPower;
        if (p.Power.Length > 0 && !_game.OwnsPower)
        {
            power = ProfileRules.PowerTarget(p.Power, TryPowercfg("/list"));
            if (ReadPower(power) is { } now) current[ProfileRules.KeyPower] = now;
            else NoPower(p.Power);
        }
        var plan = ProfileRules.Plan(p, current, _widgets.All.Count, power);
        // primero a disco: si el programa se corta en el medio, al abrir se restaura
        AppSettings.Current.ProfileBackup = plan;
        AppSettings.Current.SaveNow();
        foreach (var e in plan.ToList())
            if (!Set(e.Key, e.After) && e.Key == ProfileRules.KeyPower) { plan.Remove(e); NoPower(p.Power); }
        AppSettings.Current.SaveNow();
    }

    /// <summary>Terminó el juego: se pone la energía del perfil, que sigue activo.</summary>
    private void LatePower(Profile p)
    {
        _powerPending = false;
        var backup = AppSettings.Current.ProfileBackup;
        var power = ProfileRules.PowerTarget(p.Power, TryPowercfg("/list"));
        if (ReadPower(power) is not { } now) { NoPower(p.Power); Changed?.Invoke(); return; }
        if (now == power || backup.Any(e => e.Key == ProfileRules.KeyPower)) return;
        var entry = new BackupEntry { Key = ProfileRules.KeyPower, Before = now, After = power };
        backup.Add(entry);
        AppSettings.Current.SaveNow();
        if (!SetPower(power)) { backup.Remove(entry); NoPower(p.Power); Changed?.Invoke(); }
        AppSettings.Current.SaveNow();
    }

    private void NoPower(string mode)
    {
        Problem = L.F("Este equipo no permite el modo de energía «{0}»: no se cambió.", ModeName(mode));
        Log.Warn($"Profile power mode {mode} not available");
        App.Tray?.Notify("Perfiles", Problem);
    }

    public static string ModeName(string mode) => L.T(mode switch
    {
        ProfileRules.Saver => "Ahorro",
        ProfileRules.Balanced => "Equilibrado",
        _ => "Alto rendimiento",
    });

    /// <summary>Vuelve atrás lo que puso el perfil y sigue igual.</summary>
    private void Restore()
    {
        var backup = AppSettings.Current.ProfileBackup;
        if (backup is null || backup.Count == 0) return;
        var power = backup.FirstOrDefault(e => e.Key == ProfileRules.KeyPower);
        var current = Read(backup.Select(e => e.Key), power?.After ?? "");
        if (power is not null) HandToGameMode(power);
        foreach (var (key, value) in ProfileRules.Restore(backup, current)) Set(key, value);
        AppSettings.Current.ProfileBackup = new();
        AppSettings.Current.SaveNow();
    }

    /// <summary>Si el modo juego guardó como «anterior» el plan del perfil, tiene que volver al de antes del perfil.</summary>
    private static void HandToGameMode(BackupEntry power)
    {
        var s = AppSettings.Current;
        if (!ProfileRules.TryPower(power.After, out var overlay, out var after) || !ProfileRules.TryPower(power.Before, out _, out var before)) return;
        var saved = overlay ? s.GameModePrevOverlay : s.GameModePrevScheme;
        if (!Guid.TryParse(saved, out var g) || g != after) return;
        if (overlay) s.GameModePrevOverlay = before.ToString(); else s.GameModePrevScheme = before.ToString();
    }

    private Dictionary<string, string> Read(IEnumerable<string> keys, string powerKind)
    {
        var s = AppSettings.Current;
        var d = new Dictionary<string, string>();
        static string Flag(bool b) => b ? "true" : "false";
        foreach (var key in keys)
            if (ProfileRules.TryWidget(key, out int w)) { if (w < _widgets.All.Count) d[key] = Flag(_widgets.All[w].IsEnabled); }
            else switch (key)
            {
                case ProfileRules.KeyTheme: d[key] = s.Theme; break;
                case ProfileRules.KeyAccent: d[key] = s.Accent; break;
                case ProfileRules.KeyAnimate: d[key] = s.AnimateSkins is { } a ? Flag(a) : ""; break;
                case ProfileRules.KeyWidgets: for (int i = 0; i < _widgets.All.Count; i++) d[ProfileRules.WidgetKey(i)] = Flag(_widgets.All[i].IsEnabled); break;
                case ProfileRules.KeyFps: d[key] = Flag(s.FpsEnabled); break;
                case ProfileRules.KeyAlerts: d[key] = Flag(s.AlertsEnabled); break;
                case ProfileRules.KeyPower: if (ReadPower(powerKind) is { } p) d[key] = p; break;
            }
        return d;
    }

    private bool Set(string key, string value)
    {
        if (ProfileRules.TryWidget(key, out int index))
        {
            if (index < _widgets.All.Count) _widgets.All[index].IsEnabled = value == "true";
            return true;
        }
        switch (key)
        {
            case ProfileRules.KeyTheme: _settings.UseTheme(value); break;
            case ProfileRules.KeyAccent: _settings.UseAccent(value); break;
            case ProfileRules.KeyAnimate: _settings.UseAnimation(value.Length == 0 ? null : value == "true"); break;
            case ProfileRules.KeyFps: _fps.IsEnabled = value == "true"; break;
            case ProfileRules.KeyAlerts: _extras.AlertsEnabled = value == "true"; break;
            case ProfileRules.KeyPower: return SetPower(value);
        }
        return true;
    }

    // ---------- energía ----------

    private static string TryPowercfg(string args)
    {
        try { return GameModeService.Powercfg(args); }
        catch (Exception ex) { Log.Warn($"Profile powercfg: {ex.Message}"); return ""; }
    }

    /// <summary>El plan o modo que hay ahora, del mismo tipo que <paramref name="kind"/>; null si no se puede leer.</summary>
    private static string? ReadPower(string kind)
    {
        if (!ProfileRules.TryPower(kind, out var overlay, out _)) return null;
        try
        {
            if (overlay) return GameModeService.PowerGetEffectiveOverlayScheme(out var cur) == 0 ? "overlay:" + cur : null;
            return GameModeService.ParseGuid(TryPowercfg("/getactivescheme")) is { } g ? "plan:" + g : null;
        }
        catch (Exception ex) { Log.Warn($"Profile power read: {ex.Message}"); return null; }
    }

    private static bool SetPower(string value)
    {
        if (!ProfileRules.TryPower(value, out var overlay, out var g)) return false;
        try
        {
            if (overlay) return GameModeService.PowerSetActiveOverlayScheme(g) == 0;
            TryPowercfg($"/setactive {g}");
            return GameModeService.ParseGuid(TryPowercfg("/getactivescheme")) == g;
        }
        catch (Exception ex) { Log.Warn($"Profile power: {ex.Message}"); return false; }
    }

    /// <summary>Al salir se devuelve la energía; lo demás se restaura (y se vuelve a aplicar) al abrir.</summary>
    public void Shutdown()
    {
        if (!_started) return;
        _timer.Stop();
        _started = false;
        var backup = AppSettings.Current.ProfileBackup;
        if (backup.FirstOrDefault(e => e.Key == ProfileRules.KeyPower) is not { } power) return;
        if (ReadPower(power.After) == power.After) SetPower(power.Before);
        backup.Remove(power);
        AppSettings.Current.SaveNow();
    }
}
