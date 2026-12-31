using System.Security.Cryptography;

namespace Specs.Core;

/// <summary>Lo que se guarda de la contraseña de Apagado programado: nunca la contraseña, solo su derivación.</summary>
public sealed class PowerLockData
{
    public int Iterations { get; set; }
    public string Salt { get; set; } = "";
    public string Hash { get; set; } = "";
    /// <summary>Pedirla también para cancelar o posponer la cuenta regresiva.</summary>
    public bool AlsoCountdown { get; set; }
    /// <summary>Errores seguidos y hasta cuándo no se puede volver a probar (UTC).</summary>
    public int Failures { get; set; }
    public DateTime? BlockedUntil { get; set; }
    /// <summary>Pase de un solo uso para el proceso elevado que sigue a una acción ya autorizada.</summary>
    public string PassAction { get; set; } = "";
    public DateTime? PassUntil { get; set; }
}

public enum PowerLockGate { Allow, Ask, Deny }

/// <summary>Reglas de la contraseña. Lógica pura: no toca el sistema ni el disco.</summary>
public static class PowerLockRules
{
    public const int MinLength = 4, MaxLength = 128, Iterations = 600_000, SaltBytes = 16, HashBytes = 32, FreeTries = 5;
    public static readonly TimeSpan Session = TimeSpan.FromMinutes(5), PassLife = TimeSpan.FromMinutes(2);
    private static readonly TimeSpan EarlySlack = TimeSpan.FromMinutes(2);

    /// <summary>Por qué no sirve la contraseña nueva, o null si sirve.</summary>
    public static string? CheckNew(string password, string repeat)
    {
        if (password.Length < MinLength) return "La contraseña tiene que tener al menos 4 caracteres.";
        if (password.Length > MaxLength) return "La contraseña es demasiado larga.";
        return password == repeat ? null : "Las dos contraseñas no coinciden.";
    }

    public static PowerLockData Create(string password, bool alsoCountdown = false)
    {
        var salt = RandomNumberGenerator.GetBytes(SaltBytes);
        return new()
        {
            Iterations = Iterations, AlsoCountdown = alsoCountdown,
            Salt = Convert.ToBase64String(salt), Hash = Convert.ToBase64String(Derive(password, salt, Iterations)),
        };
    }

    private static byte[] Derive(string password, byte[] salt, int iterations)
    {
#if PRUEBAS
        // Wine no implementa la derivación de Windows: en la compilación de pruebas se hace a mano (mismo resultado).
        if (Environment.GetEnvironmentVariable("WINEPREFIX") is not null)
        {
            using var hmac = new HMACSHA256(System.Text.Encoding.UTF8.GetBytes(password));
            var u = hmac.ComputeHash([.. salt, 0, 0, 0, 1]);
            var key = (byte[])u.Clone();
            for (int i = 1; i < iterations; i++)
            {
                u = hmac.ComputeHash(u);
                for (int k = 0; k < key.Length; k++) key[k] ^= u[k];
            }
            return key;
        }
#endif
        return Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, HashBytes);
    }

    /// <summary>Los datos están completos. Menos vueltas que las de fábrica es un archivo retocado.</summary>
    public static bool IsValid(PowerLockData? d)
    {
        static bool Bytes(string? s, int n) => s is not null && Convert.TryFromBase64String(s, new byte[s.Length], out int read) && read == n;
        return d is { Iterations: >= Iterations and <= 10_000_000, Failures: >= 0 } && Bytes(d.Salt, SaltBytes) && Bytes(d.Hash, HashBytes);
    }

    /// <summary>Comparación en tiempo fijo.</summary>
    public static bool Matches(PowerLockData d, string password)
        => password.Length <= MaxLength && IsValid(d)
           && CryptographicOperations.FixedTimeEquals(Derive(password, Convert.FromBase64String(d.Salt), d.Iterations), Convert.FromBase64String(d.Hash));

    /// <summary>Espera que corresponde después de tantos errores seguidos.</summary>
    public static TimeSpan Wait(int failures) => failures switch
    {
        < FreeTries => TimeSpan.Zero,
        FreeTries => TimeSpan.FromSeconds(30),
        FreeTries + 1 => TimeSpan.FromMinutes(1),
        _ => TimeSpan.FromMinutes(5),
    };

    /// <summary>Cuánto falta para poder probar. Un reloj atrasado a mano no alarga la espera más de lo que corresponde.</summary>
    public static TimeSpan Remaining(PowerLockData d, DateTime utc)
    {
        if (d.BlockedUntil is not { } until || until <= utc) return TimeSpan.Zero;
        var left = until - utc;
        var max = Wait(d.Failures);
        return left < max ? left : max;
    }

    public static void Fail(PowerLockData d, DateTime utc)
    {
        if (d.Failures < int.MaxValue) d.Failures++;
        var wait = Wait(d.Failures);
        d.BlockedUntil = wait > TimeSpan.Zero ? utc + wait : null;
    }

    public static void Succeed(PowerLockData d) { d.Failures = 0; d.BlockedUntil = null; }

    public static void GivePass(PowerLockData d, PowerAction action, DateTime utc)
    {
        d.PassAction = PowerRules.Word(action);
        d.PassUntil = utc + PassLife;
    }

    /// <summary>Consume el pase si es para esa acción y sigue vigente.</summary>
    public static bool TakePass(PowerLockData d, PowerAction action, DateTime utc)
    {
        bool ok = d.PassAction == PowerRules.Word(action) && d.PassUntil is { } until && until >= utc && until - utc <= PassLife;
        if (ok) (d.PassAction, d.PassUntil) = ("", null);
        return ok;
    }

    public static PowerLockGate Gate(bool protectedByPassword, bool unlocked, bool canAsk)
        => !protectedByPassword || unlocked ? PowerLockGate.Allow : canAsk ? PowerLockGate.Ask : PowerLockGate.Deny;

    /// <summary>
    /// El aviso de ese plan todavía no corresponde: abrirlo ahora (con «--energia» a mano) adelantaría la acción, así que
    /// es una orden como cualquier otra. A su hora no lo es: lo programado se cumple sin contraseña.
    /// </summary>
    public static bool IsEarly(PowerPlan p, DateTime now)
        => PowerRules.DueRun(p, now) is null && PowerRules.DueRun(p, now + EarlySlack) is null;
}
