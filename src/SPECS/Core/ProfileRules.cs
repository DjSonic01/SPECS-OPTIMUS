namespace Specs.Core;

/// <summary>Un perfil: cada ajuste es opcional («» o null = no cambiar).</summary>
public sealed class Profile
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Theme { get; set; } = "";
    public string Accent { get; set; } = "";
    public bool? Animate { get; set; }
    public bool? Widgets { get; set; }
    public bool? Fps { get; set; }
    public bool? Alerts { get; set; }
    /// <summary>"", <see cref="ProfileRules.Saver"/>, <see cref="ProfileRules.Balanced"/> o <see cref="ProfileRules.High"/>.</summary>
    public string Power { get; set; } = "";

    // Activación automática (apagada de fábrica)
    public bool OnSchedule { get; set; }
    /// <summary>Un bit por día; el primero es el lunes.</summary>
    public int Days { get; set; } = 127;
    public string From { get; set; } = "09:00";
    public string To { get; set; } = "18:00";
    public bool OnGame { get; set; }

    public Profile Copy() => (Profile)MemberwiseClone();
}

/// <summary>Un ajuste que cambió un perfil: lo que había y lo que puso.</summary>
public sealed class BackupEntry
{
    public string Key { get; set; } = "";
    public string Before { get; set; } = "";
    public string After { get; set; } = "";
}

/// <summary>Las decisiones de los perfiles, sin Windows.</summary>
public static class ProfileRules
{
    public const string Game = "juego", Work = "trabajo", Night = "noche";
    public const string Saver = "ahorro", Balanced = "equilibrado", High = "alto";
    public const int MaxUser = 8, MaxName = 24;

    // claves de los ajustes que se pueden cambiar
    public const string KeyTheme = "theme", KeyAccent = "accent", KeyAnimate = "animate", KeyWidgets = "widgets",
                        KeyFps = "fps", KeyAlerts = "alerts", KeyPower = "power";

    public static readonly Guid SaverPlan = new("a1841308-3541-4fab-bc81-f71556f20b4a");
    public static readonly Guid HighPlan = new("8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c");
    public static readonly Guid UltimatePlan = new("e9a42b02-d5df-448d-aa00-03f14749eb61");
    public static readonly Guid EfficiencyOverlay = new("961cc777-2547-4f9d-8174-7d86181b8a7a");
    public static readonly Guid PerformanceOverlay = new("ded574b5-45a0-4f42-8737-46345c09c238");

    // ---------- lista ----------

    public static List<Profile> Factory() => new()
    {
        new() { Id = Game, Name = "Juego", Animate = false, Widgets = false, Fps = true, Power = High, From = "18:00", To = "23:00" },
        new() { Id = Work, Name = "Trabajo", Animate = false, Fps = false, Alerts = true, Power = Balanced, Days = 31 },
        new() { Id = Night, Name = "Noche", Theme = "Medianoche", Animate = false, Widgets = false, Power = Saver, From = "22:00", To = "07:00" },
    };

    public static bool IsFactory(string id) => id is Game or Work or Night;

    /// <summary>Los tres de fábrica (como los haya dejado el usuario) y después los suyos, ya revisados.</summary>
    public static List<Profile> Normalize(IEnumerable<Profile?>? saved)
    {
        var list = (saved ?? Array.Empty<Profile>()).Where(p => p is not null && IsValidId(p.Id)).Select(p => Clean(p!)).ToList();
        var result = Factory().Select(f =>
        {
            var p = list.FirstOrDefault(x => x.Id == f.Id) ?? f;
            p.Name = f.Name;
            return p;
        }).ToList();
        result.AddRange(list.Where(p => !IsFactory(p.Id)).DistinctBy(p => p.Id).Take(MaxUser));
        return result;
    }

    private static bool IsValidId(string? id)
        => id is not null && (IsFactory(id) || (id.Length is > 1 and <= 4 && id[0] == 'u' && id.Skip(1).All(char.IsAsciiDigit)));

    private static Profile Clean(Profile p)
    {
        var c = p.Copy();
        c.Name = (c.Name ?? "").Trim();
        if (c.Name.Length > MaxName) c.Name = c.Name[..MaxName];
        if (c.Name.Length == 0) c.Name = "Perfil";
        c.Theme ??= "";
        if (c.Theme.Length > 0 && !SkinRules.IsKnownTheme(c.Theme)) c.Theme = "";
        c.Accent ??= "";
        if (c.Power is not (Saver or Balanced or High)) c.Power = "";
        c.Days &= 127;
        if (!SkinScheduleRules.TryTime(c.From, out _)) c.From = "09:00";
        if (!SkinScheduleRules.TryTime(c.To, out _)) c.To = "18:00";
        return c;
    }

    public static string NewId(IEnumerable<Profile> list)
    {
        int n = 1;
        while (list.Any(p => p.Id == "u" + n)) n++;
        return "u" + n;
    }

    public static bool CanAdd(IEnumerable<Profile> list) => list.Count(p => !IsFactory(p.Id)) < MaxUser;

    // ---------- cuándo ----------

    /// <summary>Días y franja; puede cruzar la medianoche (el día que cuenta es el que empieza). Horas iguales: todo el día.</summary>
    public static bool InSchedule(Profile p, DateTime now)
    {
        if (!p.OnSchedule || !SkinScheduleRules.TryTime(p.From, out var from) || !SkinScheduleRules.TryTime(p.To, out var to)) return false;
        bool Day(DateTime d) => (p.Days & (1 << (((int)d.DayOfWeek + 6) % 7))) != 0;
        var t = now.TimeOfDay;
        if (from == to) return Day(now);
        if (from < to) return Day(now) && t >= from && t < to;
        return (t >= from && Day(now)) || (t < to && Day(now.AddDays(-1)));
    }

    /// <summary>¿Alguno de sus disparadores automáticos se cumple?</summary>
    public static bool Triggered(Profile p, bool gameRunning, DateTime now) => (p.OnGame && gameRunning) || InSchedule(p, now);

    /// <summary>
    /// Perfil que tiene que estar activo ("" = ninguno): el elegido a mano; si no, el de juego; si no, el del horario.
    /// Los que el usuario apagó esperan a que se termine lo que los activó.
    /// </summary>
    public static string Decide(IReadOnlyList<Profile> profiles, string? manual, bool gameRunning, DateTime now, ICollection<string> dismissed)
    {
        if (profiles.FirstOrDefault(p => p.Id == manual) is { } m) return m.Id;
        var free = profiles.Where(p => !dismissed.Contains(p.Id)).ToList();
        return ((gameRunning ? free.FirstOrDefault(p => p.OnGame) : null) ?? free.FirstOrDefault(p => InSchedule(p, now)))?.Id ?? "";
    }

    public static bool NeedsGameDetection(IEnumerable<Profile> profiles) => profiles.Any(p => p.OnGame);

    // ---------- guardar y restaurar ----------

    private static string Text(bool value) => value ? "true" : "false";

    /// <summary>Cada widget se anota por separado, por su posición: mostrar uno a mano no deja ocultos a los demás.</summary>
    public static string WidgetKey(int index) => $"{KeyWidgets}:{index}";
    public static bool TryWidget(string key, out int index)
    {
        index = -1;
        return key.StartsWith(KeyWidgets + ":", StringComparison.Ordinal) && int.TryParse(key.AsSpan(KeyWidgets.Length + 1), out index) && index >= 0;
    }

    /// <summary>Se quitó un widget con un perfil activo: lo suyo se descarta y los siguientes se corren un lugar.</summary>
    public static void WidgetRemoved(List<BackupEntry> backup, int index)
    {
        backup.RemoveAll(e => TryWidget(e.Key, out int i) && i == index);
        foreach (var e in backup)
            if (TryWidget(e.Key, out int i) && i > index) e.Key = WidgetKey(i - 1);
    }

    /// <summary>
    /// Lo que cambia al activar el perfil. <paramref name="current"/> trae lo que hay ahora (sin una clave = no se
    /// puede leer o no se toca). Lo que ya está como pide el perfil no se anota: no hay nada que restaurar.
    /// </summary>
    public static List<BackupEntry> Plan(Profile p, IReadOnlyDictionary<string, string> current, int widgets, string powerTarget)
    {
        var list = new List<BackupEntry>();
        void Add(string key, string? wanted)
        {
            if (wanted is null || !current.TryGetValue(key, out var before) || before == wanted) return;
            list.Add(new BackupEntry { Key = key, Before = before, After = wanted });
        }
        Add(KeyTheme, p.Theme.Length > 0 ? p.Theme : null);
        Add(KeyAccent, p.Accent.Length > 0 ? p.Accent : null);
        Add(KeyAnimate, p.Animate is { } a ? Text(a) : null);
        if (p.Widgets is { } w)
        {
            // «mostrar» no agrega widgets si ya hay alguno a la vista
            var all = Enumerable.Range(0, widgets).Select(WidgetKey).ToList();
            if (!w || !all.Any(k => current.TryGetValue(k, out var now) && now == "true"))
                foreach (var k in all) Add(k, Text(w));
        }
        Add(KeyFps, p.Fps is { } f ? Text(f) : null);
        Add(KeyAlerts, p.Alerts is { } al ? Text(al) : null);
        Add(KeyPower, p.Power.Length > 0 && powerTarget.Length > 0 ? powerTarget : null);
        return list;
    }

    /// <summary>Lo que hay que volver a poner: solo lo que sigue como lo dejó el perfil.</summary>
    public static List<(string Key, string Value)> Restore(IEnumerable<BackupEntry> backup, IReadOnlyDictionary<string, string> current)
        => backup.Where(e => current.TryGetValue(e.Key, out var now) && now == e.After).Select(e => (e.Key, e.Before)).ToList();

    // ---------- energía ----------

    /// <summary>
    /// «plan:GUID» si el equipo tiene ese plan; si no, «overlay:GUID» (el «Modo de energía» de Windows).
    /// "" si no se pudo leer la lista de planes. Nunca se crea un plan.
    /// </summary>
    public static string PowerTarget(string mode, string? powercfgList)
    {
        var list = PowerPlanRules.Schemes(powercfgList);
        if (list.Count == 0) return "";
        // En los equipos con solo «Equilibrado», los tres modos se manejan con el modo de energía.
        bool onlyModes = !list.Contains(SaverPlan) && !list.Contains(HighPlan) && !list.Contains(UltimatePlan);
        return mode switch
        {
            Saver => list.Contains(SaverPlan) ? Plan(SaverPlan) : Overlay(EfficiencyOverlay),
            Balanced => onlyModes ? Overlay(Guid.Empty) : list.Contains(PowerPlanRules.Balanced) ? Plan(PowerPlanRules.Balanced) : "",
            High => list.Contains(UltimatePlan) ? Plan(UltimatePlan) : list.Contains(HighPlan) ? Plan(HighPlan) : Overlay(PerformanceOverlay),
            _ => "",
        };
        static string Plan(Guid g) => "plan:" + g;
        static string Overlay(Guid g) => "overlay:" + g;
    }

    public static bool TryPower(string? value, out bool overlay, out Guid guid)
    {
        overlay = value?.StartsWith("overlay:", StringComparison.Ordinal) == true;
        guid = Guid.Empty;
        int at = value?.IndexOf(':') ?? -1;
        return at > 0 && (overlay || value!.StartsWith("plan:", StringComparison.Ordinal)) && Guid.TryParse(value![(at + 1)..], out guid);
    }

    // ---------- copia de preferencias ----------

    /// <summary>Lo que viaja: sin disparadores ni energía (lo que hace que el programa actúe).</summary>
    public static List<Profile> Portable(IEnumerable<Profile> profiles) => profiles.Select(p =>
    {
        var c = new Profile { Id = p.Id, Name = p.Name, Theme = p.Theme, Accent = p.Accent, Animate = p.Animate, Widgets = p.Widgets, Fps = p.Fps, Alerts = p.Alerts };
        return c;
    }).ToList();

    /// <summary>
    /// Perfiles de un archivo sobre los de este equipo: los disparadores y la energía son los de acá, y solo si es el
    /// mismo perfil (mismo identificador y, en los propios, mismo nombre). Los propios de este equipo que no vienen en el
    /// archivo se conservan, salvo al volver a una copia anterior (<paramref name="exact"/>).
    /// </summary>
    public static List<Profile> Merge(IEnumerable<Profile>? local, IEnumerable<Profile> imported, bool exact = false)
    {
        var mine = Normalize(local);
        var theirs = imported.Where(p => IsValidId(p.Id)).ToList();
        // el mismo identificador con otro nombre es otro perfil: el que llega toma uno libre
        foreach (var p in theirs.Where(p => !IsFactory(p.Id) && mine.Any(m => m.Id == p.Id && m.Name != p.Name)).ToList())
            if (!exact) p.Id = NewId(mine.Concat(theirs));
        foreach (var p in theirs)
        {
            var old = mine.FirstOrDefault(m => m.Id == p.Id && (IsFactory(p.Id) || m.Name == p.Name));
            var basis = old ?? Factory().FirstOrDefault(f => f.Id == p.Id);
            p.Power = old is not null ? old.Power : basis?.Power ?? "";
            p.OnSchedule = old?.OnSchedule ?? false;
            p.OnGame = old?.OnGame ?? false;
            p.Days = basis?.Days ?? 127;
            p.From = basis?.From ?? "09:00";
            p.To = basis?.To ?? "18:00";
        }
        if (exact) return Normalize(theirs);
        return Normalize(theirs.Where(p => IsFactory(p.Id) || mine.Any(m => m.Id == p.Id))
            .Concat(mine.Where(m => !theirs.Any(p => p.Id == m.Id)))
            .Concat(theirs.Where(p => !IsFactory(p.Id) && !mine.Any(m => m.Id == p.Id))));
    }
}
