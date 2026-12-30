using System.IO;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Specs.Models;

namespace Specs.Core;

/// <summary>Copia de un informe sin datos personales.</summary>
public static class PrivacyReport
{
    public static ReportData Redact(ReportData d, Scrubber s)
    {
        // Primero se juntan los datos que trae el propio informe, para buscarlos también en el resto del texto.
        s.Add(new(d.ComputerName, "nombre del equipo"));
        s.Add(new(d.UserName, "nombre de usuario"));
        foreach (var disk in d.Storage) s.Add(new(disk.Serial, "número de serie"));
        foreach (var g in d.Sections.Values.SelectMany(x => x)) Harvest(g, s);

        return new ReportData
        {
            ComputerName = s.Mask,
            UserName = s.Mask,
            HidePersonal = true,
            Sections = d.Sections.ToDictionary(kv => kv.Key, kv => kv.Value.Select(g => Group(g, s)).ToList()),
            Storage = d.Storage.Select(x => Disk(x, s)).ToList(),
            DiskBenchmark = d.DiskBenchmark is not { } b ? null : new DiskBenchmarkResult
            {
                TargetDrive = s.Text(b.TargetDrive), SeqReadMBps = b.SeqReadMBps, SeqWriteMBps = b.SeqWriteMBps,
                RndReadMBps = b.RndReadMBps, RndWriteMBps = b.RndWriteMBps, RndReadIops = b.RndReadIops, RndWriteIops = b.RndWriteIops,
                AvgReadLatencyUs = b.AvgReadLatencyUs, AvgWriteLatencyUs = b.AvgWriteLatencyUs, Timestamp = b.Timestamp,
            },
            CpuBenchmark = d.CpuBenchmark,
            RamBenchmark = d.RamBenchmark,
            Score = d.Score is not { } sc ? null : new SystemScore
            {
                Overall = sc.Overall,
                Entries = sc.Entries.Select(e => new ScoreEntry { Name = e.Name, Score = e.Score, Detail = s.Text(e.Detail) }).ToList(),
                Recommendations = sc.Recommendations.Select(r => new Recommendation { Text = s.Text(r.Text), Severity = r.Severity }).ToList(),
            },
        };
    }

    /// <summary>El título de un adaptador de red es «nombre — descripción».</summary>
    private static string? AdapterName(InfoGroup g)
    {
        int at = g.Title.IndexOf(" — ", StringComparison.Ordinal);
        return at > 0 && g.Items.Any(i => i.Name == "Dirección MAC") ? g.Title[..at] : null;
    }

    private static void Harvest(InfoGroup g, Scrubber s)
    {
        if (AdapterName(g) is { } adapter && !PrivacyRules.IsStandardAdapterName(adapter)) s.Add(new(adapter, "nombre de la red", WholeWord: true));
        foreach (var i in g.Items)
        {
            if (PrivacyRules.Fields.TryGetValue(i.Name, out var f) && f.Harvest)
                foreach (var v in i.Value.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
                    s.Add(new(v, f.Kind));
            foreach (Match m in Regex.Matches(i.Value, @"\(N/S ([^)]+)\)"))
                s.Add(new(m.Groups[1].Value, "número de serie"));
        }
    }

    private static InfoGroup Group(InfoGroup g, Scrubber s)
    {
        var title = g.Title;
        if (AdapterName(g) is { } adapter && !PrivacyRules.IsStandardAdapterName(adapter)) title = s.Mask + title[adapter.Length..];
        var copy = new InfoGroup(s.Text(title), g.Glyph);
        // el nombre de un campo también puede ser un dato: en USB y audio es el nombre del dispositivo
        foreach (var i in g.Items) copy.Add(s.Text(i.Name), s.Field(i.Name, i.Value), i.Severity);
        return copy;
    }

    private static StorageDevice Disk(StorageDevice x, Scrubber s)
    {
        var copy = new StorageDevice
        {
            Index = x.Index, Model = s.Text(x.Model), Manufacturer = s.Text(x.Manufacturer), Serial = x.Serial.Length > 0 ? s.Mask : "",
            Firmware = s.Text(x.Firmware, versions: true), Interface = x.Interface, MediaType = x.MediaType, IsSsd = x.IsSsd, IsNvme = x.IsNvme,
            SizeBytes = x.SizeBytes, TemperatureC = x.TemperatureC, PowerOnHours = x.PowerOnHours, PowerCycles = x.PowerCycles,
            HostReadsTb = x.HostReadsTb, HostWrittenTb = x.HostWrittenTb, ReallocatedSectors = x.ReallocatedSectors,
            PendingSectors = x.PendingSectors, PercentageUsed = x.PercentageUsed, AvailableSparePercent = x.AvailableSparePercent,
            SmartStatus = x.SmartStatus, HealthPercent = x.HealthPercent, HealthSeverity = x.HealthSeverity, HealthLabel = x.HealthLabel,
        };
        copy.HealthNotes.AddRange(x.HealthNotes.Select(n => s.Text(n)));
        foreach (var a in x.SmartAttributes) copy.SmartAttributes.Add(a);
        return copy;
    }

    /// <summary>Todos los textos del informe, antes de darles formato (un formato puede partir un dato en dos renglones).</summary>
    public static string AllText(ReportData d)
    {
        var sb = new StringBuilder();
        void Add(string? s) => sb.AppendLine(s);
        Add(d.ComputerName); Add(d.UserName);
        foreach (var g in d.Sections.Values.SelectMany(x => x))
        {
            Add(g.Title);
            foreach (var i in g.Items) { Add(i.Name); Add(i.Value); }
        }
        foreach (var x in d.Storage)
        {
            Add(x.Model); Add(x.Serial); Add(x.Firmware);
            foreach (var n in x.HealthNotes) Add(n);
        }
        Add(d.DiskBenchmark?.TargetDrive);
        foreach (var e in d.Score?.Entries ?? new()) Add(e.Detail);
        foreach (var r in d.Score?.Recommendations ?? new()) Add(r.Text);
        return sb.ToString();
    }

    /// <summary>Lo que se lee en el archivo ya armado, sin las marcas ni los escapes de cada formato.</summary>
    public static string ReadableText(string path)
    {
        switch (Path.GetExtension(path).ToLowerInvariant())
        {
            case ".json":
                var sb = new StringBuilder();
                using (var doc = JsonDocument.Parse(File.ReadAllText(path))) Strings(doc.RootElement, sb);
                return sb.ToString();
            case ".html":
                var html = Regex.Replace(File.ReadAllText(path), "<style>.*?</style>", " ", RegexOptions.Singleline);
                return WebUtility.HtmlDecode(Regex.Replace(html, "<[^>]*>", "\n"));
            case ".pdf":
                return string.Join(" ", Regex.Matches(File.ReadAllText(path, Encoding.Latin1), @"\(((?:\\.|[^\\)])*)\) Tj")
                    .Select(m => Regex.Replace(m.Groups[1].Value, @"\\(.)", "$1")));
            case ".csv":
                return File.ReadAllText(path).Replace("\"\"", "\"");
            default:
                return File.ReadAllText(path);
        }
    }

    private static void Strings(JsonElement e, StringBuilder sb)
    {
        switch (e.ValueKind)
        {
            case JsonValueKind.String: sb.AppendLine(e.GetString()); break;
            case JsonValueKind.Array: foreach (var x in e.EnumerateArray()) Strings(x, sb); break;
            case JsonValueKind.Object: foreach (var p in e.EnumerateObject()) Strings(p.Value, sb); break;
        }
    }
}
