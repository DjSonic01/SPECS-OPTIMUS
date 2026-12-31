// Personajes de las skins: nadie aparece ni desaparece a la vista aunque el uso de la PC oscile.
//   dotnet run --project tests/skins
using Specs.Core;

int ok = 0, total = 0;
void Check(bool good, string what)
{
    total++;
    if (good) ok++; else Console.WriteLine("FALLA " + what);
}

// ---------- multitud que cruza la pantalla (la misma cuenta que hace la escena) ----------
const int W = 480;
int span = W + 60;
double Cross(double x0, double t, double v) => ((x0 - t * v) % span + span) % span - 40;

(int Pops, int Changes, int Final, double Settled) Walk(Func<double, double> cpu, double seconds, int seed)
{
    var r = new Random(seed);
    var x0 = new double[40]; var v = new double[40];
    for (int i = 0; i < 40; i++) { x0[i] = r.Next(0, span); v[i] = (3 + r.NextDouble() * 5) * (r.Next(5) == 0 ? -1 : 1); }
    var crowd = new Crowd(40);
    double next = 0, settled = -1;
    int pops = 0, changes = 0;
    for (double t = 0; t < seconds; t += 1 / 30.0)
    {
        double wanted = 13 + cpu(t) * 27;
        crowd.Start(wanted);
        for (int i = 0; i < 40; i++)
        {
            double x = Cross(x0[i], t, v[i]);
            bool before = crowd[i], seen = x > -40 && x < W;
            if (crowd.Wants(i, wanted) && t >= next)
            {
                x0[i] += (v[i] < 0 ? -39.9 : W + 1) - x;
                x = Cross(x0[i], t, v[i]);
                crowd.Enter(i); next = t + .9;
                if (x > -39 && x < W) pops++;
            }
            else if (x >= W && crowd.ShouldLeave(i, wanted)) { crowd.Leave(i); if (seen) pops++; }
            if (before != crowd[i]) changes++;
        }
        if (Math.Abs(crowd.Count - Math.Ceiling(wanted)) <= Crowd.Margin + 1) { if (settled < 0) settled = t; } else settled = -1;
    }
    return (pops, changes, crowd.Count, settled);
}

var steady = Walk(_ => .3, 600, 1);
Check(steady is { Pops: 0, Changes: 0 }, "uso quieto: no cambia nadie");
foreach (int seed in Enumerable.Range(1, 20))
{
    var wobble = Walk(t => .32 + .02 * Math.Sin(t * 2.7) + .012 * Math.Sin(t * 11), 600, seed);
    Check(wobble.Pops == 0, $"uso que oscila (semilla {seed}): {wobble.Pops} a la vista");
    Check(wobble.Changes <= 3, $"uso que oscila (semilla {seed}): {wobble.Changes} entradas y salidas en 10 minutos");
    var up = Walk(t => t < 5 ? .05 : 1, 300, seed);
    Check(up is { Pops: 0, Final: 40 }, $"uso al máximo (semilla {seed}): terminan los 40");
    Check(up.Settled is > 0 and < 45, $"uso al máximo (semilla {seed}): entran de a uno en {up.Settled:0} s");
    var down = Walk(t => t < 5 ? 1 : .05, 600, seed);
    Check(down.Pops == 0 && down.Final <= 17, $"el uso baja (semilla {seed}): quedan {down.Final}");
}

// ---------- habitantes de un cuarto ----------
foreach (double walk in new[] { 1.0, 17, 60, 143 })
    foreach (int start in new[] { 0, 1, 2, 3 })
    {
        double last = StageRules.Room(start * walk, walk).Pos, jump = 0;
        bool inside = true, waited = false, moved = false;
        for (double u = start * walk; u < walk * 40; u += walk / 200)
        {
            var (pos, _, wait) = StageRules.Room(u, walk);
            jump = Math.Max(jump, Math.Abs(pos - last)); last = pos;
            inside &= pos >= -1e-9 && pos <= walk + 1e-9;
            waited |= wait; moved |= !wait;
        }
        Check(jump <= walk / 200 * 1.01, $"cuarto de {walk}, inicio {start}: sin saltos (máximo {jump:0.###})");
        Check(inside && waited && moved, $"cuarto de {walk}, inicio {start}: no se sale, camina y espera");
    }
for (int cycle = 0; cycle < 4; cycle++)
{
    var end = StageRules.Room(cycle * 400 + 299.99, 100);
    var wait = StageRules.Room(cycle * 400 + 350, 100);
    Check(wait.Wait && Math.Abs(wait.Pos - end.Pos) < .1 && wait.Back == end.Back, $"espera {cycle}: donde terminó y mirando igual");
}

// ---------- aparición gradual ----------
var fader = new Fader(12);
fader.Step(0, 5.2, 2);
Check(Enumerable.Range(0, 12).All(i => fader[i] == (i < 5.2 ? 1 : 0)), "al empezar están los que corresponden");
double worst = 0; int flips = 0; var previous = Enumerable.Range(0, 12).Select(i => fader[i]).ToArray();
for (int k = 1; k < 30 * 300; k++)
{
    double t = k / 30.0;
    fader.Step(t, 5.2 + .9 * Math.Sin(t * 3), 2);
    for (int i = 0; i < 12; i++)
    {
        double d = Math.Abs(fader[i] - previous[i]);
        worst = Math.Max(worst, d);
        if (fader[i] == 0 && previous[i] > 0) flips++;
        previous[i] = fader[i];
    }
}
Check(worst <= 1 / 30.0 / 2 + 1e-9, $"nunca de golpe (salto máximo {worst:0.####})");
Check(flips == 0, $"con el uso oscilando nadie se va y vuelve ({flips})");
for (double t = 300; t < 400; t += .1) fader.Step(t, 11.5, 2);
Check(Enumerable.Range(0, 12).All(i => fader[i] == 1), "con uso alto sostenido entran todos");
for (double t = 400; t < 500; t += .1) fader.Step(t, 2.5, 2);
Check(Enumerable.Range(0, 12).All(i => fader[i] == (i < 2.5 ? 1 : 0)), "cuando baja de verdad, se van los que sobran");
fader.Step(1000, 12, 2); fader.Step(990, 12, 2);
Check(Enumerable.Range(0, 12).All(i => fader[i] is >= 0 and <= 1), "un salto del reloj, para adelante o para atrás, no rompe nada");

// ---------- medidor de consumo ----------
Check(Math.Abs(SkinCostRules.CpuPercent(TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(1), 4) - 25) < 1e-9, "un núcleo lleno de cuatro es 25 %");
Check(SkinCostRules.CpuPercent(TimeSpan.FromSeconds(1), TimeSpan.Zero, 4) == 0 && SkinCostRules.CpuPercent(TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(1), 0) == 0, "sin tiempo o sin núcleos, 0");
Check(SkinCostRules.CpuPercent(TimeSpan.FromSeconds(9), TimeSpan.FromSeconds(1), 4) == 100 && SkinCostRules.CpuPercent(TimeSpan.FromSeconds(-1), TimeSpan.FromSeconds(1), 4) == 0, "siempre entre 0 y 100");
var average = SkinCostRules.Average("a", new[] { 1.0, 2, 3 }, new[] { 4.0, 8 });
Check(average.Cpu == 2 && average.Gpu == 6, "promedia las lecturas");
var blind = SkinCostRules.Average("a", new[] { 2.0 }, Array.Empty<double>());
Check(blind.Gpu is null && blind.Cpu == 2, "sin placa de video queda sin dato, no en 0");
Check(SkinCostRules.Average("a", Array.Empty<double>(), Array.Empty<double>()).Cpu == 0, "sin lecturas no falla");
foreach (var (cpu, gpu, level) in new (double, double?, SkinCostLevel)[]
{
    (0, null, SkinCostLevel.VeryLow), (1, 3, SkinCostLevel.VeryLow), (1.1, null, SkinCostLevel.Low), (3, 11, SkinCostLevel.Low),
    (3.2, null, SkinCostLevel.Medium), (6.9, 24, SkinCostLevel.Medium), (7, null, SkinCostLevel.High), (0, 25, SkinCostLevel.High),
})
    Check(new SkinCost("a", cpu, gpu).Level == level, $"{cpu} % y {gpu} % de placa es {level}");
var sorted = SkinCostRules.Sort(new[] { new SkinCost("alta", 9, null), new SkinCost("placa", 0.5, 20), new SkinCost("b", 1, null), new SkinCost("a", 1, null) }).ToList();
Check(string.Join(",", sorted.Select(c => c.Skin)) == "a,b,placa,alta", "de menor a mayor, contando la placa; empate por nombre");
Check(sorted.Zip(sorted.Skip(1)).All(p => p.First.Level <= p.Second.Level), "las palabras nunca bajan al bajar la tabla");
Check(new[] { SkinCostLevel.VeryLow, SkinCostLevel.Low, SkinCostLevel.Medium, SkinCostLevel.High }.Select(SkinCostRules.Word).SequenceEqual(new[] { "Muy bajo", "Bajo", "Medio", "Alto" }), "las cuatro palabras");
var skins = new[]
{
    new SkinCandidate("x", "DJ", false, true), new SkinCandidate("y", "DJ", true, true),
    new SkinCandidate("z", "Mar", false, true), new SkinCandidate("quieta", "Mar", true, false),
};
string Picked(string scope, string current) => string.Join(",", SkinCostRules.Pick(scope, skins, current));
Check(Picked(SkinRules.All, "") == "x,y,z", "todas: solo las animadas");
Check(Picked("Mar", "x") == "z", "una categoría");
Check(Picked(SkinCostRules.Mine, "z") == "y,z", "las que uso: favoritas y la puesta");
Check(Picked(SkinCostRules.Mine, "quieta") == "y", "la puesta, si está quieta, no se mide");
Check(Picked("Cómic", "x") == "", "categoría sin animadas");
Check(SkinCostRules.Estimate(3) == TimeSpan.FromSeconds(24), "8 segundos por skin");

Console.WriteLine($"{ok}/{total} pruebas OK");
return ok == total ? 0 : 1;
