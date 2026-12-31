using System.Diagnostics;
using System.Runtime.InteropServices;
using Specs.Core;

namespace Specs.Services;

/// <summary>Estado de la memoria física y de las listas de páginas de Windows.</summary>
public sealed record MemorySnapshot(ulong TotalBytes, ulong AvailableBytes, ulong StandbyBytes, ulong ModifiedBytes, ulong CacheBytes, ulong CommitBytes, ulong CommitLimitBytes)
{
    public ulong UsedBytes => TotalBytes > AvailableBytes ? TotalBytes - AvailableBytes : 0;
    public double UsedPercent => TotalBytes == 0 ? 0 : UsedBytes * 100.0 / TotalBytes;
}

/// <summary>
/// Liberación de memoria al estilo de Mem Reduct / WinMemoryCleaner: vacía los working sets, la caché del sistema,
/// las listas en espera y la lista de páginas modificadas usando la API nativa de Windows.
/// Casi todas las operaciones requieren administrador.
/// </summary>
public static class MemoryOptimizer
{
    // ---------- P/Invoke ----------
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    private class MEMORYSTATUSEX
    {
        public uint dwLength = (uint)Marshal.SizeOf<MEMORYSTATUSEX>();
        public uint dwMemoryLoad;
        public ulong ullTotalPhys, ullAvailPhys, ullTotalPageFile, ullAvailPageFile, ullTotalVirtual, ullAvailVirtual, ullAvailExtendedVirtual;
    }

    [DllImport("kernel32.dll", SetLastError = true)] private static extern bool GlobalMemoryStatusEx([In, Out] MEMORYSTATUSEX buffer);
    [DllImport("psapi.dll", SetLastError = true)] private static extern bool EmptyWorkingSet(IntPtr hProcess);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern bool SetSystemFileCacheSize(IntPtr min, IntPtr max, int flags);
    [DllImport("ntdll.dll")] private static extern int NtSetSystemInformation(int infoClass, IntPtr info, int length);
    [DllImport("advapi32.dll", SetLastError = true)] private static extern bool OpenProcessToken(IntPtr h, uint access, out IntPtr token);
    [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)] private static extern bool LookupPrivilegeValue(string? system, string name, out long luid);
    [DllImport("advapi32.dll", SetLastError = true)] private static extern bool AdjustTokenPrivileges(IntPtr token, bool disableAll, ref TOKEN_PRIVILEGES newState, int len, IntPtr prev, IntPtr retLen);
    [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr h);
    [DllImport("kernel32.dll")] private static extern IntPtr GetCurrentProcess();

    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    private struct TOKEN_PRIVILEGES { public int Count; public long Luid; public int Attributes; }

    [StructLayout(LayoutKind.Sequential)]
    private struct MEMORY_COMBINE_INFORMATION_EX { public IntPtr Handle; public UIntPtr PagesCombined; public ulong Flags; }

    private const int SystemMemoryListInformation = 80;
    private const int SystemCombinePhysicalMemoryInformation = 130;
    private const int MemoryFlushModifiedList = 3, MemoryPurgeStandbyList = 4, MemoryPurgeLowPriorityStandbyList = 5;

    private static bool EnablePrivilege(string name)
    {
        if (!OpenProcessToken(GetCurrentProcess(), 0x0020 | 0x0008, out var token)) return false;   // ADJUST_PRIVILEGES | QUERY
        try
        {
            if (!LookupPrivilegeValue(null, name, out var luid)) return false;
            var tp = new TOKEN_PRIVILEGES { Count = 1, Luid = luid, Attributes = 2 };   // SE_PRIVILEGE_ENABLED
            return AdjustTokenPrivileges(token, false, ref tp, 0, IntPtr.Zero, IntPtr.Zero) && Marshal.GetLastWin32Error() == 0;
        }
        finally { CloseHandle(token); }
    }

    private static bool SetMemoryListCommand(int command)
    {
        var p = Marshal.AllocHGlobal(sizeof(int));
        try { Marshal.WriteInt32(p, command); return NtSetSystemInformation(SystemMemoryListInformation, p, sizeof(int)) == 0; }
        finally { Marshal.FreeHGlobal(p); }
    }

    // ---------- lectura ----------
    private static PerformanceCounter? _standbyCore, _standbyNormal, _standbyReserve, _modified, _cache, _commit, _commitLimit;

    private static ulong Counter(ref PerformanceCounter? c, string name)
    {
        try
        {
            c ??= new PerformanceCounter("Memory", name, true);
            return (ulong)Math.Max(0, c.NextValue());
        }
        catch (Exception ex) { Log.Once("Memory counters", ex); return 0; }
    }

    public static MemorySnapshot Snapshot()
    {
        var ms = new MEMORYSTATUSEX();
        GlobalMemoryStatusEx(ms);
        ulong standby = Counter(ref _standbyCore, "Standby Cache Core Bytes") + Counter(ref _standbyNormal, "Standby Cache Normal Priority Bytes")
                        + Counter(ref _standbyReserve, "Standby Cache Reserve Bytes");
        return new MemorySnapshot(ms.ullTotalPhys, ms.ullAvailPhys, standby, Counter(ref _modified, "Modified Page List Bytes"),
            Counter(ref _cache, "Cache Bytes"), Counter(ref _commit, "Committed Bytes"), Counter(ref _commitLimit, "Commit Limit"));
    }

    // ---------- operaciones ----------
    public sealed record Options(bool WorkingSets, bool SystemCache, bool StandbyLowPriority, bool Standby, bool Modified, bool Combine);

    /// <summary>Ejecuta las operaciones elegidas. Devuelve un resumen por operación.</summary>
    public static List<string> Optimize(Options o)
    {
        var log = new List<string>();
        bool profile = EnablePrivilege("SeProfileSingleProcessPrivilege");
        bool quota = EnablePrivilege("SeIncreaseQuotaPrivilege");
        EnablePrivilege("SeDebugPrivilege");

        if (o.WorkingSets)
        {
            int ok = 0, fail = 0;
            foreach (var p in Process.GetProcesses())
            {
                try { if (EmptyWorkingSet(p.Handle)) ok++; else fail++; }
                catch { fail++; }
                finally { p.Dispose(); }
            }
            log.Add(L.F("Working set de procesos: {0} procesos vaciados", ok) + (fail > 0 ? L.F(" ({0} protegidos)", fail) : ""));
        }
        if (o.SystemCache)
            log.Add(quota && SetSystemFileCacheSize(new IntPtr(-1), new IntPtr(-1), 0)
                ? "Caché de archivos del sistema: liberada" : "Caché de archivos del sistema: requiere administrador");
        if (o.Modified)
            log.Add(profile && SetMemoryListCommand(MemoryFlushModifiedList)
                ? "Lista de páginas modificadas: escrita a disco" : "Lista de páginas modificadas: requiere administrador");
        if (o.StandbyLowPriority && !o.Standby)
            log.Add(profile && SetMemoryListCommand(MemoryPurgeLowPriorityStandbyList)
                ? "Lista en espera (baja prioridad): liberada" : "Lista en espera (baja prioridad): requiere administrador");
        if (o.Standby)
            log.Add(profile && SetMemoryListCommand(MemoryPurgeStandbyList)
                ? "Lista en espera completa: liberada" : "Lista en espera: requiere administrador");
        if (o.Combine)
        {
            bool done = false;
            if (profile && Environment.OSVersion.Version.Major >= 10)
            {
                var info = new MEMORY_COMBINE_INFORMATION_EX();
                int size = Marshal.SizeOf<MEMORY_COMBINE_INFORMATION_EX>();
                var ptr = Marshal.AllocHGlobal(size);
                try { Marshal.StructureToPtr(info, ptr, false); done = NtSetSystemInformation(SystemCombinePhysicalMemoryInformation, ptr, size) == 0; }
                finally { Marshal.FreeHGlobal(ptr); }
            }
            log.Add(L.T(done ? "Combinación de páginas idénticas: realizada" : "Combinación de páginas: no disponible (requiere administrador y Windows 10+)"));
        }
        return log;
    }

    /// <summary>Procesos que más memoria usan (working set privado aproximado).</summary>
    public static List<(int Pid, string Name, ulong Bytes)> TopProcesses(int count)
    {
        var list = new List<(int, string, ulong)>();
        foreach (var p in Process.GetProcesses())
        {
            try { list.Add((p.Id, p.ProcessName, (ulong)p.WorkingSet64)); }
            catch { /* proceso protegido o que ya terminó: no entra en la lista */ }
            finally { p.Dispose(); }
        }
        return list.GroupBy(x => x.Item2).Select(g => (g.First().Item1, g.Key, (ulong)g.Sum(x => (double)x.Item3)))
                   .OrderByDescending(x => x.Item3).Take(count).ToList();
    }
}
