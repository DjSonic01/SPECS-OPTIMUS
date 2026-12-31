using System.Runtime.InteropServices;
using Specs.Core;
using Specs.Services;

namespace Specs.Core
{
    public sealed class AppSettings { public string Language { get; set; } = ""; public long InstallerLanguageStamp { get; set; } public void Save() { } public static bool LoadFailed => false; }
}

static partial class P
{
    static int total, fails;
    static void Check(bool ok, string what) { total++; if (!ok) fails++; Console.WriteLine($"{(ok ? "OK  " : "FAIL")} {what}"); }
    static void Eq<T>(T got, T want, string what) => Check(EqualityComparer<T>.Default.Equals(got, want), $"{what}: {got}" + (EqualityComparer<T>.Default.Equals(got, want) ? "" : $" (esperado {want})"));

    static int Main()
    {
        var root = Path.Combine(Path.GetTempPath(), "specs-borrado-" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(root);
        try
        {
            Discos(); Temporales(); Programas(); Registro(); Energia(); Restos();
            Limpieza(Path.Combine(root, "limpieza"), Path.Combine(root, "afuera"));
            Duplicados(Path.Combine(root, "dup"));
            Papelera(Path.Combine(root, "papelera"));
            CarpetaTemporal();
        }
        finally { try { Directory.Delete(root, true); } catch { } }
        Console.WriteLine($"\n{total - fails}/{total} pruebas OK");
        return fails == 0 ? 0 : 1;
    }

    // ---------------- salud de discos ----------------
    static void Discos()
    {
        var a = DiskHealthRules.Key("S123", "Disco X", "931 GB");
        var b = DiskHealthRules.Key("S456", "Disco X", "931 GB");
        Check(a != b, "dos discos iguales con distinta serie: dos marcas");
        Eq(a.Length, 16, "largo de la clave");
        Check(!a.Contains("s123"), "la clave no lleva la serie");
        Eq(DiskHealthRules.Key("  s123 ", "disco  x", "otro"), a, "clave sin diferencias de mayúsculas ni espacios");
        Eq(DiskHealthRules.Key("", "Disco X", "931 GB"), DiskHealthRules.Key(null, "Disco X", "931 GB"), "sin serie: modelo y tamaño");
        Check(DiskHealthRules.Key("", "Disco X", "931 GB") != DiskHealthRules.Key("", "Disco X", "1,82 TB"), "sin serie, distinto tamaño");

        var (m, al) = DiskHealthRules.Check(null, 96);
        Eq(al, DiskAlert.None, "primera lectura buena");
        var alerts = new List<double>();
        foreach (var h in new double[] { 95, 93, 92, 91, 89, 88, 86, 85, 84 })   // de a poco, nunca 5 entre dos lecturas
        {
            (m, al) = DiskHealthRules.Check(m, h);
            if (al == DiskAlert.Lost) alerts.Add(h);
        }
        Eq(string.Join(",", alerts), "91,86", "caída gradual: avisa cada 5 puntos");
        Eq(m!.Best, 96d, "se recuerda el mejor valor");
        (m, al) = DiskHealthRules.Check(m, 99);
        Eq((al, m!.Best, m.Warned), (DiskAlert.None, 99d, 99d), "si mejora, se actualiza");
        var same = m;
        (m, al) = DiskHealthRules.Check(m, -1);
        Check(ReferenceEquals(m, same) && al == DiskAlert.None, "salud desconocida no cambia nada");
        Eq(DiskHealthRules.Check(null, 40).alert, DiskAlert.Low, "primera vez con menos de 50");
        Eq(DiskHealthRules.Check(null, -1).mark, null, "primera vez desconocida: sin marca");

        var old = new Dictionary<string, double> { ["Disco X|931 GB"] = 90 };
        var mig = DiskHealthRules.FromOld(old, "Disco X|931 GB", 1);
        Eq((mig!.Best, mig.Warned), (90d, 90d), "migración con un solo disco");
        Eq(DiskHealthRules.Check(mig, 84).alert, DiskAlert.Lost, "tras migrar avisa la caída");
        Eq(DiskHealthRules.FromOld(old, "Disco X|931 GB", 2), null, "dos discos iguales: no se migra");
    }

    // ---------------- carpeta temporal ----------------
    static readonly TempKnown Known = new(@"C:\Windows", @"C:\Cuentas\usuario", @"C:\Cuentas\usuario\Desktop", @"D:\Docs\Documents",
        @"C:\Cuentas\usuario\Downloads", @"C:\Program Files", @"C:\Program Files (x86)", @"C:\ProgramData", @"C:\Cuentas\usuario\AppData\Local");

    static void Temporales()
    {
        foreach (var p in new[] { @"C:\", @"D:\", @"C:", @"C:\Cuentas\usuario", @"C:\Cuentas\usuario\", @"C:\Cuentas", @"D:\Docs\Documents", @"D:\Docs", @"C:\Cuentas\usuario\Desktop",
                                  @"C:\Cuentas\usuario\Downloads", @"C:\Windows", @"c:\windows\", @"C:\Program Files", @"C:\ProgramData", @"C:\Windows\System32",
                                  @"C:\Cuentas\usuario\AppData\Local", @"\\servidor\temp", @"\\?\C:\temp", @"temp", @"C:temp", @"\temp", "", @"C:\Fotos",
                                  @"C:\temp\..", @"C:\temp\..\Cuentas\usuario", @"C:\Cuentas\usuario.\", @"C:\temporal", @"C:\mi temp\fotos\2024" })
            Check(CleanRules.TempProblem(p, Known) is not null, $"no se limpia «{p}»");
        foreach (var p in new[] { @"C:\Cuentas\usuario\AppData\Local\Temp", @"c:\cuentas\USUARIO\appdata\local\temp\", @"C:\Cuentas\usuario\AppData\Local\Temp\2", @"C:\Windows\Temp",
                                  @"C:\temp", @"D:\TMP\", @"D:\cosas\Temp", @"C:\Cuentas\USUARI~1\AppData\Local\Temp" })
            Eq(CleanRules.TempProblem(p, Known), null, $"se limpia «{p}»");

        const string cache = @"C:\Cuentas\usuario\AppData\Local\D3DSCache";
        foreach (var real in new[] { @"C:\Windows\System32", @"C:\Windows", @"C:\", @"D:\", @"C:\Program Files\Juego", @"C:\ProgramData\x", @"C:\Cuentas\usuario", @"C:\Cuentas",
                                     @"D:\Docs\Documents\Tesis", @"C:\Cuentas\usuario\Desktop", @"C:\Cuentas\usuario\Pictures", @"C:\Cuentas\usuario\AppData\Roaming\x", @"\\servidor\x", "" })
            Check(CleanRules.LeadsElsewhere(cache, real, Known), $"caché que lleva a «{real}»: no se toca");
        foreach (var real in new[] { cache, cache.ToUpperInvariant(), @"D:\Cachés\D3DSCache", @"C:\Cuentas\usuario\AppData\Local\Otra" })
            Check(!CleanRules.LeadsElsewhere(cache, real, Known), $"caché en «{real}»: se limpia");
        Check(!CleanRules.LeadsElsewhere(@"C:\Windows\Temp", @"c:\windows\temp", Known), "la temporal de Windows es de Windows");
        Check(!CleanRules.LeadsElsewhere(@"\\servidor\perfil\Recent\", @"\\SERVIDOR\perfil\Recent", Known), "una carpeta que ya está en la red se limpia");
        Check(!CleanRules.LeadsElsewhere(@"C:\Cuentas\usuario\AppData\Roaming\Opera", @"C:\Cuentas\usuario\AppData\Roaming\Opera", Known), "caché que vive en Roaming: se limpia");
        Check(CleanRules.LeadsElsewhere(@"C:\Windows\Temp", @"C:\Program Files", Known), "la temporal de Windows llevada a los programas: no se toca");
    }

    // ---------------- carpetas de programas y Papelera ----------------
    static void Programas()
    {
        var roots = new[] { @"C:\Windows", @"D:\Apps\SPECS" };
        foreach (var p in new[] { @"C:\Windows\a.dll", @"C:\Program Files\x\a.dll", @"D:\Program Files (x86)\x\a.dll", @"C:\ProgramData\x\a.bin",
                                  @"C:\Cuentas\otro\AppData\Roaming\x\a.bin", @"D:\Apps\SPECS\a.dll", @"E:\$Recycle.Bin\a", @"\\servidor\x\a.dll" })
            Check(CleanRules.IsSensitive(p, roots), $"carpeta de programas «{p}»");
        foreach (var p in new[] { @"C:\Cuentas\usuario\Pictures\a.jpg", @"D:\fotos\Windows\a.jpg", @"D:\Apps\SPECS2\a.dll", @"C:\Cuentas\usuario\AppData", @"D:\Windows.jpg" })
            Check(!CleanRules.IsSensitive(p, roots), $"carpeta del usuario «{p}»");

        const long Mb = 1024 * 1024;
        Check(CleanRules.FitsRecycleBin(100 * Mb, 100, false), "justo la capacidad entra");
        Check(!CleanRules.FitsRecycleBin(100 * Mb + 1, 100, false), "más grande que la Papelera no entra");
        Check(!CleanRules.FitsRecycleBin(1, null, true), "unidad sin Papelera");
        Check(CleanRules.FitsRecycleBin(long.MaxValue / 2, null, false), "sin dato de capacidad decide Windows");
        Eq(CleanRules.UnknownBinMb(1000L * 1024 * Mb), 30720L, "sin dato de Windows, el 3 % de la unidad");
        Check(!CleanRules.FitsRecycleBin(60L * 1024 * Mb, CleanRules.UnknownBinMb(1000L * 1024 * Mb), false), "60 GB en una unidad de 1 TB sin dato: se pregunta");
        Eq(CleanRules.UnknownBinMb(-1), 0L, "unidad ilegible: nada entra sin preguntar");
    }

    // ---------------- registro ----------------
    static void Registro()
    {
        var today = new DateTime(2026, 12, 30, 15, 0, 0);
        const long Mb = 1024 * 1024;
        var files = new List<(string, long)>
        {
            ("specs-20261201.log", 10), ("specs-20261215.log", 10), ("specs-20261216.log", 10), ("specs-20261230.log", 10),
            ("otro.log", 100 * Mb), ("specs-viejo.log", 10),
        };
        Eq(string.Join(",", LogRules.ToDelete(files, today)), "specs-20261201.log,specs-20261215.log", "más de 14 días");
        files = new() { ("specs-20261228.log", 4 * Mb), ("specs-20261227.log", 4 * Mb), ("specs-20261229.log", 4 * Mb), ("specs-20261230.log", 1 * Mb) };
        Eq(string.Join(",", LogRules.ToDelete(files, today)), "specs-20261227.log", "más de 10 MB: se van los más viejos");
        files = new() { ("specs-20261230.log", 6 * Mb), ("specs-20261230-2.log", 6 * Mb), ("specs-20261229.log", 1 * Mb) };
        Eq(string.Join(",", LogRules.ToDelete(files, today)), "specs-20261229.log", "los de hoy nunca se borran");
        Eq(LogRules.CurrentPart(files, today), 3, "pasados los 5 MB sigue en otro archivo");
        Eq(LogRules.CurrentPart(new[] { ("specs-20261230.log", 10L) }, today), 1, "mismo archivo mientras haya lugar");
        Eq(LogRules.CurrentPart(new[] { ("specs-20261229.log", 6 * Mb) }, today), 1, "día nuevo, parte 1");
        Eq(LogRules.FileName(today, 1), "specs-20261230.log", "nombre");
        Eq(LogRules.FileName(today, 2), "specs-20261230-2.log", "nombre de la segunda parte");
    }

    // ---------------- plan de energía ----------------
    static void Energia()
    {
        var mine = Guid.Parse("11111111-2222-3333-4444-555555555555");
        string list = $"GUID del plan de energía: {PowerPlanRules.Balanced}  (Equilibrado) *\r\nGUID del plan de energía: {mine}  (Mío)";
        Eq(PowerPlanRules.SchemeToRestore("", list), ((Guid?)null, false), "nada guardado");
        Eq(PowerPlanRules.SchemeToRestore(mine.ToString(), list), ((Guid?)mine, false), "el plan existe");
        Eq(PowerPlanRules.SchemeToRestore(Guid.NewGuid().ToString(), list), ((Guid?)PowerPlanRules.Balanced, true), "ya no existe: Equilibrado");
        Eq(PowerPlanRules.SchemeToRestore(mine.ToString(), ""), ((Guid?)null, false), "sin lista no se toca");
        Eq(PowerPlanRules.Remember("", mine), mine.ToString(), "se guarda el actual");
        Eq(PowerPlanRules.Remember(mine.ToString(), PowerPlanRules.Balanced), mine.ToString(), "no se pisa el original pendiente");
    }

    // ---------------- restos de programas ----------------
    static void Restos()
    {
        var roots = new[] { @"C:\Program Files", @"C:\Cuentas\usuario\AppData\Roaming", @"C:\Cuentas\usuario\Documents" };
        bool P(string p) => LeftoverRules.IsProtected(p, roots);
        Check(P(@"C:\"), "raíz");
        Check(P(@"C:\Program Files"), "carpeta del sistema");
        Check(P(@"C:\Cuentas\usuario\AppData"), "contiene una carpeta protegida");
        Check(P(@"C:\Program Files\Common Files"), "carpeta compartida");
        Check(P(@"D:\Juegos\Steam\steamapps"), "compartida en otra unidad");
        Check(!P(@"C:\Program Files\MiPrograma"), "carpeta de un programa");
        Check(P(""), "ruta vacía");
        foreach (var s in new[] { "Microsoft", "Common Files", "NVIDIA Corporation", "Temp", "SPECS OPTIMUS" })
            Check(LeftoverRules.IsShared(s), $"compartida «{s}»");
        Eq(LeftoverRules.Match("Firefox", "Mozilla Firefox", "Mozilla"), Confidence.Alta, "sin el fabricante");
        Eq(LeftoverRules.Match("Discord", "Discord Bot Maker"), null, "nombre parecido: no");
        Eq(LeftoverRules.Match("VideoLAN", "VLC media player", "VideoLAN"), null, "carpeta del fabricante: no");
        Eq(LeftoverRules.Match("Microsoft", "Microsoft Teams", "Microsoft"), null, "compartida: no");
        Eq(LeftoverRules.Match("Sub", "Sublime Text"), null, "nombre corto: no");
    }

    // ---------------- limpieza real ----------------
    static void Write(string path, int size, TimeSpan age)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, Enumerable.Range(0, size).Select(i => (byte)(i % 251)).ToArray());
        File.SetLastWriteTime(path, DateTime.Now - age);
    }

    static bool TryLink(Action create, string what)
    {
        try { create(); return true; }
        catch (Exception ex) { Console.WriteLine($"--   sin {what} en este sistema ({ex.GetType().Name}): no se prueba"); return false; }
    }

    static void Limpieza(string dir, string outside)
    {
        var old = TimeSpan.FromDays(3);
        Write(Path.Combine(outside, "importante.txt"), 10, old);
        Write(Path.Combine(dir, "viejo.tmp"), 100, old);
        Write(Path.Combine(dir, "nuevo.tmp"), 100, TimeSpan.Zero);
        Write(Path.Combine(dir, "lectura.tmp"), 100, old);
        File.SetAttributes(Path.Combine(dir, "lectura.tmp"), FileAttributes.ReadOnly);
        Write(Path.Combine(dir, "sub", "adentro.tmp"), 100, old);
        Directory.CreateDirectory(Path.Combine(dir, "vacia-nueva"));
        Directory.CreateDirectory(Path.Combine(dir, "vacia-vieja"));
        Directory.SetLastWriteTime(Path.Combine(dir, "vacia-vieja"), DateTime.Now - old);
        Directory.SetLastWriteTime(Path.Combine(dir, "sub"), DateTime.Now - old);
        bool dirLink = TryLink(() => Directory.CreateSymbolicLink(Path.Combine(dir, "enlace"), outside), "enlaces a carpetas");
        bool fileLink = TryLink(() => File.CreateSymbolicLink(Path.Combine(dir, "enlace.txt"), Path.Combine(outside, "importante.txt")), "enlaces a archivos");

        var target = new CleanTarget { Name = "Prueba", Locations = () => new[] { (dir, "*", true) } };
        var (_, deleted, skipped) = CleanupService.Clean(target);
        Eq((deleted, skipped), (3, 1), "borrados y salteados");
        Check(!File.Exists(Path.Combine(dir, "viejo.tmp")), "lo viejo se borra");
        Check(File.Exists(Path.Combine(dir, "nuevo.tmp")), "lo de la última hora queda");
        Check(!File.Exists(Path.Combine(dir, "lectura.tmp")), "solo lectura se borra");
        Check(!Directory.Exists(Path.Combine(dir, "sub")), "carpeta vieja que quedó vacía se quita");
        Check(!Directory.Exists(Path.Combine(dir, "vacia-vieja")), "carpeta vacía vieja se quita");
        Check(Directory.Exists(Path.Combine(dir, "vacia-nueva")), "carpeta vacía nueva queda");
        Check(Directory.Exists(dir), "la carpeta principal queda");
        Check(File.Exists(Path.Combine(outside, "importante.txt")), "lo que está afuera no se toca");
        if (dirLink) Check(Directory.Exists(Path.Combine(dir, "enlace")), "el enlace a carpeta no se sigue ni se quita");
        if (fileLink) Check(File.Exists(Path.Combine(dir, "enlace.txt")), "el enlace a archivo queda");

        // la ubicación se comprueba al borrar: un archivo de afuera no se borra aunque la ruta diga otra cosa
        if (OperatingSystem.IsWindows() && dirLink)
        {
            var real = SafeDelete.Real(dir);
            Check(real is not null && Directory.Exists(real), "ubicación verdadera de la carpeta");
            var through = Path.Combine(dir, "enlace", "importante.txt");
            Check(Throws(() => SafeDelete.Delete(through, real)), "no se borra a través de un enlace");
            Check(File.Exists(Path.Combine(outside, "importante.txt")), "el archivo de afuera sigue estando");
        }

        var blocked = new CleanTarget { Name = "Bloqueado", Blocked = "no", IsChecked = true, Locations = () => new[] { (outside, "*", true) } };
        Check(!blocked.IsChecked, "bloqueado no se marca");
        CleanupService.Measure(blocked);
        Eq(blocked.Bytes, -1L, "bloqueado no se mide");
        Eq(CleanupService.Clean(blocked).deleted, 0, "bloqueado no se limpia");
        Check(File.Exists(Path.Combine(outside, "importante.txt")), "sigue estando");
    }

    static bool Throws(Action a) { try { a(); return false; } catch { return true; } }

    // ---------------- duplicados ----------------
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool CreateHardLink(string link, string existing, IntPtr security);
    [DllImport("libc", SetLastError = true)] static extern int link(string existing, string newpath);

    static void HardLink(string newPath, string existing)
    {
        bool ok = OperatingSystem.IsWindows() ? CreateHardLink(newPath, existing, IntPtr.Zero) : link(existing, newPath) == 0;
        if (!ok) throw new IOException("sin enlaces duros");
    }

    static void Duplicados(string dir)
    {
        if (!OperatingSystem.IsWindows())
        {
            // fuera de Windows: identidad con stat, y la regla de carpetas sobre la ruta escrita como en Windows
            FileFinderService.Identity = path =>
            {
                using var p = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("stat", new[] { "-c", "%d %i", path }) { RedirectStandardOutput = true })!;
                var parts = p.StandardOutput.ReadToEnd().Split(' ');
                p.WaitForExit();
                return (ulong.Parse(parts[0]), ulong.Parse(parts[1]));
            };
            FileFinderService.IsProtectedPath = path => CleanRules.IsSensitive("X:" + path.Replace('/', '\\'), new[] { "X:" + Path.Combine(dir, "programa").Replace('/', '\\') });
        }
        else FileFinderService.IsProtectedPath = path => CleanRules.IsSensitive(path, new[] { Path.Combine(dir, "programa") });

        var age = TimeSpan.FromDays(1);
        Write(Path.Combine(dir, "a.bin"), 5000, age);
        Write(Path.Combine(dir, "copias", "a-copia.bin"), 5000, age);
        Write(Path.Combine(dir, "programa", "a-del-programa.bin"), 5000, age);
        Write(Path.Combine(dir, "u.bin"), 7000, age);
        HardLink(Path.Combine(dir, "u-enlace-duro.bin"), Path.Combine(dir, "u.bin"));
        Write(Path.Combine(dir, "v.bin"), 9000, age);
        HardLink(Path.Combine(dir, "v-enlace.bin"), Path.Combine(dir, "v.bin"));
        Write(Path.Combine(dir, "copias", "v-copia-real.bin"), 9000, age);
        bool sym = TryLink(() => File.CreateSymbolicLink(Path.Combine(dir, "a-simbolico.bin"), Path.Combine(dir, "a.bin")), "enlaces simbólicos");

        var list = FileFinderService.Duplicates(dir, 1000, null, default);
        var names = list.Select(f => f.Name).ToList();
        Check(!names.Any(n => n.StartsWith("u")), "dos enlaces duros del mismo archivo no son duplicados");
        Eq(names.Count(n => n.StartsWith("v")), 2, "enlace duro más copia real: dos rutas, no tres");
        if (sym) Check(!names.Contains("a-simbolico.bin"), "el enlace simbólico no se lista");
        var prog = list.Single(f => f.Name == "a-del-programa.bin");
        Check(prog.Protected && !prog.IsChecked && prog.NoteText == "Carpeta de programas", "copia en carpeta de programas: sin marcar y avisada");
        Check(list.Where(f => f.Group == prog.Group && !f.IsFirstOfGroup && !f.Protected).All(f => f.IsChecked), "las otras copias quedan marcadas");
        Check(list.GroupBy(f => f.Group).All(g => g.Any(f => !f.IsChecked)), "en cada grupo se conserva al menos una");
    }

    // ---------------- Papelera ----------------
    static void Papelera(string dir)
    {
        var big = Path.Combine(dir, "grande.bin");
        Write(big, 2 * 1024 * 1024, TimeSpan.FromDays(1));
        var folder = Path.Combine(dir, "carpeta");
        Write(Path.Combine(folder, "a.bin"), 1024 * 1024 + 1, TimeSpan.FromDays(1));
        var real = RecycleService.BinInfo;
        RecycleService.BinInfo = _ => (1, false);                       // Papelera de 1 MB
        var r = RecycleService.Recycle(new[] { big, folder });
        Eq((r.NoFit.Count, r.Moved.Count, r.Failed.Count), (2, 0, 0), "archivo y carpeta que no entran");
        Check(File.Exists(big) && Directory.Exists(folder), "lo que no entra queda donde estaba");
        Eq(r.NoFit[0].Size, 2L * 1024 * 1024, "tamaño informado");
        RecycleService.BinInfo = _ => (null, true);
        r = RecycleService.Recycle(new[] { big });
        Check(r.NoFit.Count == 1 && File.Exists(big), "unidad sin Papelera: no se borra");
        RecycleService.BinInfo = real;

        r = RecycleService.Recycle(new[] { Path.Combine(dir, "no-existe") });
        Eq(r.Failed.Count, 1, "lo que no existe se informa");
        var small = Path.Combine(dir, "chico.bin");
        Write(small, 10, TimeSpan.FromDays(1));
        r = RecycleService.Recycle(new[] { small });
        Console.WriteLine($"--   Papelera de este sistema: movidos {r.Moved.Count}, no entran {r.NoFit.Count}, fallaron {r.Failed.Count}, sin Papelera {r.Unavailable}, archivo presente {File.Exists(small)}");
        Check(r.Moved.Count == 1 ? !File.Exists(small) : File.Exists(small), "si no se informa como movido, el archivo sigue");
        if (!OperatingSystem.IsWindows()) Check(r.Unavailable && File.Exists(small), "sin COM: no se borra y se avisa");

        var (deleted, failed) = RecycleService.DeletePermanently(new[] { big, folder, Path.Combine(dir, "no-existe") });
        Eq((deleted.Count, failed.Count), (2, 1), "borrado definitivo confirmado");
    }

    // ---------------- %TEMP% real del catálogo (solo Windows) ----------------
    static void CarpetaTemporal()
    {
        if (!OperatingSystem.IsWindows()) { Console.WriteLine("--   el catálogo con %TEMP% cambiado se prueba en Windows o Wine"); return; }
        string? tmp = Environment.GetEnvironmentVariable("TMP");
        string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        CleanTarget Temp() => CleanupService.BuildTargets().Single(t => t.Name == "Archivos temporales del usuario");
        var normal = Temp();
        Check(!normal.IsBlocked && normal.IsChecked, $"%TEMP% normal ({Path.GetTempPath()})");
        foreach (var bad in new[] { @"C:\", @"D:\", profile, Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments) })
        {
            Environment.SetEnvironmentVariable("TMP", bad);
            var t = Temp();
            // no se llama a Measure ni a Clean: son carpetas reales del equipo
            Check(t.IsBlocked && !t.IsChecked && !t.Locations().Any(), $"%TEMP% = {bad}: bloqueado y sin carpetas que recorrer");
        }
        Environment.SetEnvironmentVariable("TMP", tmp);
    }
}
