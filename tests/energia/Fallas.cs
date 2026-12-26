using Specs.Core;
using Specs.Services;

// Fallas encontradas al probar la 3.1, ya corregidas: quedan como prueba para que no vuelvan.
static partial class P
{
    static void Fallas()
    {
        var dir = Directory.CreateTempSubdirectory("specs-falla-").FullName;
        var file = Path.Combine(dir, "energia.json");
        var store = new PowerStore(file);

        // 1. Una lectura que falla no se confunde con «el plan no existe» (se borraba la tarea de un plan válido).
        store.Update(d => d.Plans.Add(new PowerPlan { Id = "0a1b2c3d", Enabled = true, When = PowerWhen.At, At = D(2027, 1, 1) }));
        using (var tomado = new ManualResetEventSlim())
        using (var soltar = new ManualResetEventSlim())
        {
            var otro = new Thread(() =>
            {
                using var m = new Mutex(false, "SPECS-Energia-Datos");
                m.WaitOne(); tomado.Set(); soltar.Wait(); m.ReleaseMutex();
            });
            otro.Start(); tomado.Wait();
            bool leido = store.TryFind("0a1b2c3d", out _);
            soltar.Set(); otro.Join();
            Check(!leido, "con los datos ocupados, TryFind avisa que no pudo leer");
            Check(store.TryFind("0a1b2c3d", out var p) && p is not null, "y cuando se liberan, el plan sigue ahí");
        }

        // 2. Un plan dañado con JSON válido se descarta y no deja sin atender a los demás.
        static PowerPlan Cond(PowerConditionKind k, int minutes) => new() { Enabled = true, When = PowerWhen.Conditions, Conditions = { new() { Kind = k, Value = 10, Minutes = minutes } } };
        var malos = new (string, PowerPlan)[]
        {
            ("At = 0001", At(DateTime.MinValue)), ("At = 9999", At(new DateTime(9999, 12, 31, 23, 59, 59))),
            ("Time enorme", Weekly(TimeSpan.MaxValue, DayOfWeek.Monday)), ("Time negativo", Weekly(TimeSpan.FromHours(-1), DayOfWeek.Monday)),
            ("Minutes = -1", Cond(PowerConditionKind.CpuLow, -1)), ("Minutes = 0 sin uso", Cond(PowerConditionKind.Idle, 0)),
            ("Minutes enorme", Cond(PowerConditionKind.Idle, 40_000_000)),
            ("aviso = 0", new PowerPlan { When = PowerWhen.At, At = D(2027, 1, 1), WarnSeconds = 0 }),
            ("Id con comillas", new PowerPlan { Id = "x\" /S \"y", When = PowerWhen.At, At = D(2027, 1, 1) }),
        };
        foreach (var (what, malo) in malos)
        {
            malo.Enabled = true;
            File.Delete(file);
            store.Update(d => { d.Plans.Add(malo); d.Plans.Add(new PowerPlan { Id = "0a1b2c3d", Enabled = true, When = PowerWhen.At, At = D(2027, 1, 1) }); });
            var ids = store.Load()?.Plans.Select(p => p.Id).ToArray() ?? Array.Empty<string>();
            Check(ids is ["0a1b2c3d"], $"plan dañado ({what}) descartado, el otro sigue");
        }
        Directory.Delete(dir, true);
    }
}
