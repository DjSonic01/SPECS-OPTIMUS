namespace Specs.Core;

/// <summary>Apagado programado en palabras: resumen, tiempo restante y condiciones. Lógica pura, ya traducida.</summary>
public static class PowerPhrases
{
    /// <summary>«1 d 2 h», «1 h 05 min», «12 min 05 s» o «45 s» (las unidades son iguales en los tres idiomas).</summary>
    public static string Left(TimeSpan t)
    {
        if (t < TimeSpan.Zero) t = TimeSpan.Zero;
        t = TimeSpan.FromSeconds(Math.Ceiling(t.TotalSeconds));
        if (t.TotalDays >= 1) return t.Hours == 0 ? $"{t.Days} d" : $"{t.Days} d {t.Hours} h";
        if (t.TotalHours >= 1) return $"{t.Hours} h {t.Minutes:00} min";
        if (t.TotalMinutes >= 1) return $"{t.Minutes} min {t.Seconds:00} s";
        return $"{t.Seconds} s";
    }

    /// <summary>Minutos escritos a mano: «90», «1:30» o «45 min». Null si no se entiende o está fuera de 1 min a 7 días.</summary>
    public static int? ParseMinutes(string? text)
    {
        var s = (text ?? "").Trim().ToLowerInvariant();
        if (s.EndsWith("min")) s = s[..^3].Trim();
        int total;
        var parts = s.Split(':');
        if (parts.Length == 2 && int.TryParse(parts[0], out var h) && int.TryParse(parts[1], out var m) && h is >= 0 and <= 168 && m is >= 0 and < 60)
            total = h * 60 + m;
        else if (!int.TryParse(s, out total)) return null;
        return total is >= 1 and <= 10080 ? total : null;
    }

    public static string Warn(int seconds) => seconds < 120 ? L.F("Te aviso {0} segundos antes.", seconds)
        : L.F("Te aviso {0} minutos antes.", seconds / 60);

    /// <summary>«Hoy a las 23:30», «Mañana a las 07:00» o «El lun 28/12 a las 07:00».</summary>
    public static string Day(DateTime at, DateTime now)
    {
        var time = at.ToString("HH:mm");
        if (at.Date == now.Date) return L.F("Hoy a las {0}", time);
        if (at.Date == now.Date.AddDays(1)) return L.F("Mañana a las {0}", time);
        return L.F("El {0} a las {1}", ShortDate(at), time);
    }

    public static string ShortDate(DateTime d) => d.ToString("ddd dd/MM", L.Culture).Replace(".", "");

    public static string Repeat(IReadOnlyCollection<DayOfWeek> days, TimeSpan time)
    {
        var t = time.ToString(@"hh\:mm");
        if (days.Distinct().Count() == 7) return L.F("Todos los días a las {0}", t);
        var week = new[] { DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday };
        if (days.Count == 5 && week.All(days.Contains)) return L.F("De lunes a viernes a las {0}", t);
        var names = days.OrderBy(d => ((int)d + 6) % 7).Select(d => L.Culture.DateTimeFormat.GetAbbreviatedDayName(d).TrimEnd('.'));
        return L.F("Cada {0} a las {1}", string.Join(", ", names), t);
    }

    /// <summary>La condición como sigue a «Cuando…».</summary>
    public static string When(PowerCondition c) => c.Kind switch
    {
        PowerConditionKind.Idle => L.F("pasen {0} min sin usar el teclado ni el mouse", c.Minutes),
        PowerConditionKind.CpuLow => L.F("el procesador esté por debajo del {0} % durante {1} min", c.Value, c.Minutes),
        PowerConditionKind.NetLow => L.F("la red esté por debajo de {0} KB/s durante {1} min", c.Value, c.Minutes),
        PowerConditionKind.ProcessExit => L.F("se cierre {0}", c.Process.Trim().Length > 0 ? c.Process.Trim() : "…"),
        PowerConditionKind.BatteryLow => L.F("la batería esté en {0} % o menos durante {1} min", c.Value, c.Minutes),
        _ => L.F("el procesador esté a {0} °C o más durante {1} min", c.Value, c.Minutes),
    };

    public static string Join(IEnumerable<PowerCondition> conditions, bool all)
        => string.Join(L.T(all ? " y " : " o "), conditions.Select(When));

    /// <summary>Cuándo va a pasar, sin mayúscula ni punto añadidos.</summary>
    public static string Schedule(PowerPlan p, DateTime now) => p.When switch
    {
        PowerWhen.Conditions => L.F("Cuando {0}", Join(p.Conditions, p.MatchAll)),
        PowerWhen.Weekly => Repeat(p.Days, p.Time),
        _ => Day(p.At, now),
    };

    /// <summary>«Hoy a las 23:30 el equipo se va a apagar. Te aviso 60 segundos antes.»</summary>
    public static string Summary(PowerPlan p, DateTime now)
    {
        var what = L.T(PowerText.Warning(p.Action));
        if (what.Length > 1 && !char.IsUpper(what[1])) what = char.ToLower(what[0], L.Culture) + what[1..];
        var sep = p.When == PowerWhen.Conditions ? ", " : " ";
        return Schedule(p, now) + sep + what + " " + Warn(p.WarnSeconds);
    }

    /// <summary>Nombre corto de la acción, para el widget y la bandeja.</summary>
    public static string Short(PowerAction a) => L.T(a switch
    {
        PowerAction.FullShutdown => "Apagar",
        PowerAction.SafeMode or PowerAction.SafeModeNetwork => "Modo seguro",
        PowerAction.Recovery => "Recuperación",
        PowerAction.Firmware => "BIOS/UEFI",
        PowerAction.ScreenOff => "Pantalla",
        _ => PowerText.Name(a),
    });

    /// <summary>Lo próximo que va a pasar: primero los planes con hora; si solo hay condiciones, el primero (sin hora).</summary>
    public static (PowerPlan Plan, DateTime? At)? Next(IEnumerable<PowerPlan> plans, DateTime now)
    {
        var all = plans.Where(p => p.Enabled).Select(p => (Plan: p, At: PowerRules.NextRun(p, now))).ToList();
        var timed = all.Where(x => x.At is not null).OrderBy(x => x.At).ToList();
        if (timed.Count > 0) return timed[0];
        var waiting = all.Where(x => x.Plan.When == PowerWhen.Conditions).ToList();
        return waiting.Count > 0 ? waiting[0] : null;
    }
}
