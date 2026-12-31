namespace Specs.Core;

/// <summary>Cuándo sale la bienvenida y qué ofrece.</summary>
public static class WelcomeRules
{
    public const int Steps = 3;

    /// <summary>Temas y skins para elegir en el segundo paso.</summary>
    public static readonly string[] Looks =
    {
        "Medianoche", "Claro",
        "Buenos Aires de Noche", "Cómic Pop", "Aventura 8-Bit", "DJ Neón", "Frutiger Aero Acuático", "Ciudad Abisal",
    };

    /// <summary>
    /// Solo en una instalación nueva: nunca al actualizar, con el arranque escondido ni en modo seguro.
    /// </summary>
    public static bool ShouldShow(bool isNew, bool done, bool hidden, bool safeMode, bool updated)
        => isNew && !done && !hidden && !safeMode && !updated;

    /// <summary>Los tres interruptores de alertas tal como se ven: sin el general encendido, todos apagados.</summary>
    public sealed record Alerts(bool Enabled, bool Cpu, bool Gpu, bool Disk, bool Space)
    {
        public bool Temperature => Enabled && (Cpu || Gpu);
        public bool DiskHealth => Enabled && Disk;
        public bool LowSpace => Enabled && Space;

        /// <summary>
        /// Al encender la primera con el general apagado, las demás quedan apagadas: se enciende solo lo que se pidió.
        /// </summary>
        private Alerts From(bool on) => on && !Enabled ? new Alerts(true, false, false, false, false) : this;
        public Alerts WithTemperature(bool on) => !on && !Enabled ? this : From(on) with { Cpu = on, Gpu = on };
        public Alerts WithDiskHealth(bool on) => !on && !Enabled ? this : From(on) with { Disk = on };
        public Alerts WithLowSpace(bool on) => !on && !Enabled ? this : From(on) with { Space = on };
    }

    public static int Step(int current, int delta) => Math.Clamp(current + delta, 0, Steps - 1);

    /// <summary>Con «avisar cuando haya versión nueva» encendido se respeta el modo que ya hubiera.</summary>
    public static UpdateMode Notify(UpdateMode current, bool on)
        => !on ? UpdateMode.Off : current == UpdateMode.Off ? UpdateMode.Notify : current;
}
