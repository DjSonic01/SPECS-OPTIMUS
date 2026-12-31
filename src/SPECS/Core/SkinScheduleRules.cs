using System.Globalization;

namespace Specs.Core;

/// <summary>Cambio de skin según la hora: un tramo de día y uno de noche.</summary>
public static class SkinScheduleRules
{
    public static bool TryTime(string? text, out TimeSpan time)
    {
        bool ok = TimeSpan.TryParseExact(text, @"hh\:mm", CultureInfo.InvariantCulture, out time);
        return ok && time >= TimeSpan.Zero && time < TimeSpan.FromDays(1);
    }

    /// <summary>
    /// Tramo en curso: si es el de día y desde cuándo. El comienzo identifica al tramo: mientras no cambie, lo que el
    /// usuario elija a mano se respeta. Con las dos horas iguales es siempre de día.
    /// </summary>
    public static (bool Day, DateTime Since) Current(DateTime now, TimeSpan dayAt, TimeSpan nightAt)
    {
        var starts = new[] { -1, 0 }.SelectMany(d => new[]
        {
            (Day: false, Since: now.Date.AddDays(d) + nightAt),
            (Day: true, Since: now.Date.AddDays(d) + dayAt),
        });
        // a igual hora gana el de día
        return starts.Where(x => x.Since <= now).OrderBy(x => x.Since).ThenBy(x => x.Day).Last();
    }
}
