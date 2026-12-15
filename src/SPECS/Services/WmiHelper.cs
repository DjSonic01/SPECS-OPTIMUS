using System.Management;
using Specs.Core;

namespace Specs.Services;

/// <summary>Small WMI convenience layer. Every query is fail-safe and returns an empty list on error.</summary>
public static class Wmi
{
    public static List<ManagementBaseObject> Query(string wql, string scope = @"root\cimv2")
    {
        var results = new List<ManagementBaseObject>();
        try
        {
            using var searcher = new ManagementObjectSearcher(scope, wql);
            foreach (var obj in searcher.Get())
                results.Add(obj);
        }
        catch (Exception ex)
        {
            Log.Warn($"WMI query failed ({scope}: {wql.Split(' ').Skip(1).FirstOrDefault()}): {ex.Message}");
        }
        return results;
    }

    public static ManagementBaseObject? First(string wql, string scope = @"root\cimv2")
        => Query(wql, scope).FirstOrDefault();

    public static string Str(ManagementBaseObject o, string prop)
    {
        try { return o[prop]?.ToString()?.Trim() ?? ""; }
        catch { return ""; }
    }

    public static ulong U64(ManagementBaseObject o, string prop)
    {
        try { return Convert.ToUInt64(o[prop] ?? 0); }
        catch { return 0; }
    }

    public static long I64(ManagementBaseObject o, string prop)
    {
        try { return Convert.ToInt64(o[prop] ?? 0); }
        catch { return 0; }
    }

    public static int I32(ManagementBaseObject o, string prop) => (int)I64(o, prop);

    public static bool Bool(ManagementBaseObject o, string prop)
    {
        try { return Convert.ToBoolean(o[prop] ?? false); }
        catch { return false; }
    }

    public static DateTime? Date(ManagementBaseObject o, string prop)
    {
        try
        {
            var s = o[prop]?.ToString();
            if (string.IsNullOrEmpty(s)) return null;
            return ManagementDateTimeConverter.ToDateTime(s);
        }
        catch { return null; }
    }
}
