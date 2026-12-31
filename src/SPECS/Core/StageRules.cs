namespace Specs.Core;

/// <summary>Movimiento de los personajes de las skins cuya cantidad depende del uso de la PC.</summary>
public static class StageRules
{
    /// <summary>
    /// Ida y vuelta por un cuarto con una pausa cada tres tramos, siempre donde terminó el último: nunca salta de lugar.
    /// <paramref name="u"/> es el camino recorrido y <paramref name="walk"/> el largo del cuarto.
    /// </summary>
    public static (double Pos, bool Back, bool Wait) Room(double u, double walk)
    {
        double k = Math.Floor(u / walk), cycle = Math.Floor(k / 4), step = k - cycle * 4;
        bool wait = step == 3;
        double done = cycle * 3 + step + (wait ? 0 : u / walk - k);   // tramos caminados
        double turn = done - Math.Floor(done / 2) * 2;                // 0‥1 de ida, 1‥2 de vuelta
        bool back = wait ? (cycle * 3 + 2) % 2 != 0 : turn >= 1;      // en la pausa sigue mirando hacia donde iba
        return ((turn <= 1 ? turn : 2 - turn) * walk, back, wait);
    }
}

/// <summary>
/// Quiénes están en escena cuando la cantidad sigue al uso de la PC. Nadie aparece ni desaparece a la vista: se entra y
/// se sale solo cuando la escena avisa que en ese momento no se ve, y para irse el uso tiene que haber bajado con margen.
/// </summary>
public sealed class Crowd
{
    public const double Margin = 1.5;
    private readonly bool[] _in;
    private bool _ready;

    public Crowd(int total) => _in = new bool[total];
    public int Count => _in.Count(x => x);
    public bool this[int i] => _in[i];

    /// <summary>La primera vez entran todos los que corresponden; después, de a uno y por donde no se ve.</summary>
    public void Start(double wanted)
    {
        if (_ready) return;
        _ready = true;
        for (int i = 0; i < _in.Length; i++) _in[i] = i < wanted;
    }

    public bool Wants(int i, double wanted) => !_in[i] && i < wanted;
    public bool ShouldLeave(int i, double wanted) => _in[i] && i >= wanted + Margin;
    public void Enter(int i) => _in[i] = true;
    public void Leave(int i) => _in[i] = false;
}

/// <summary>
/// Aparición gradual (0‥1) de lo que se suma o se va sin caminar. Se suma si hace falta durante unos segundos y se va
/// recién cuando sobra un buen rato: un pico corto o un uso que oscila no cambian nada.
/// </summary>
public sealed class Fader
{
    public const double Arrive = 2, Linger = 20;
    private readonly double[] _v, _held;
    private readonly bool[] _on;
    private double _last = double.NaN;

    public Fader(int total) { _v = new double[total]; _held = new double[total]; _on = new bool[total]; }
    public double this[int i] => _v[i];
    public int Length => _v.Length;

    /// <summary>Avanza hasta <paramref name="t"/> (segundos); aparecer o irse del todo tarda <paramref name="seconds"/>.</summary>
    public void Step(double t, double wanted, double seconds)
    {
        bool first = double.IsNaN(_last);
        double dt = first ? 0 : Math.Clamp(t - _last, 0, .5);
        _last = t;
        for (int i = 0; i < _v.Length; i++)
        {
            bool want = i < wanted;
            if (first) { _on[i] = want; _v[i] = want ? 1 : 0; continue; }
            if (want == _on[i]) _held[i] = 0;
            else if ((_held[i] += dt) >= (want ? Arrive : Linger)) { _on[i] = want; _held[i] = 0; }
            _v[i] = Math.Clamp(_v[i] + (_on[i] ? dt : -dt) / seconds, 0, 1);
        }
    }
}
