using System.IO;
using System.Text;
using System.Text.Json;
using Specs.Models;

namespace Specs.Services;

public sealed class ReportData
{
    public DateTime Generated { get; } = DateTime.Now;
    public string ComputerName { get; init; } = Environment.MachineName;
    public string UserName { get; init; } = Environment.UserName;
    /// <summary>Section name -> groups of key/value facts.</summary>
    public Dictionary<string, List<InfoGroup>> Sections { get; init; } = new();
    public List<StorageDevice> Storage { get; init; } = new();
    public DiskBenchmarkResult? DiskBenchmark { get; init; }
    public CpuBenchmarkResult? CpuBenchmark { get; init; }
    public RamBenchmarkResult? RamBenchmark { get; init; }
    public SystemScore? Score { get; init; }
}

public static class ReportService
{
    public static void Export(ReportData data, string path)
    {
        switch (Path.GetExtension(path).ToLowerInvariant())
        {
            case ".json": ExportJson(data, path); break;
            case ".html": ExportHtml(data, path); break;
            case ".csv": ExportCsv(data, path); break;
            case ".pdf": ExportPdf(data, path); break;
            default: ExportTxt(data, path); break;
        }
    }

    // ---------- TXT ----------
    private static void ExportTxt(ReportData d, string path)
    {
        var sb = new StringBuilder();
        sb.AppendLine("=====================================================");
        sb.AppendLine("  SPECS - Diagnóstico del sistema - Informe");
        sb.AppendLine($"  {d.ComputerName} / {d.UserName}  -  {d.Generated:yyyy-MM-dd HH:mm}");
        sb.AppendLine("=====================================================");
        foreach (var (section, groups) in d.Sections)
        {
            sb.AppendLine();
            sb.AppendLine($"### {section.ToUpperInvariant()} ###");
            foreach (var g in groups)
            {
                sb.AppendLine();
                sb.AppendLine($"[{g.Title}]");
                foreach (var i in g.Items)
                    sb.AppendLine($"  {i.Name,-32} {i.Value}{(i.HasSeverity ? $"  ({i.Severity})" : "")}");
            }
        }
        AppendStorageTxt(d, sb);
        AppendBenchTxt(d, sb);
        AppendScoreTxt(d, sb);
        File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
    }

    private static void AppendStorageTxt(ReportData d, StringBuilder sb)
    {
        if (d.Storage.Count == 0) return;
        sb.AppendLine();
        sb.AppendLine("### SALUD DEL ALMACENAMIENTO ###");
        foreach (var s in d.Storage)
        {
            sb.AppendLine();
            sb.AppendLine($"[{s.Model} ({s.SizeDisplay}, {s.TypeDisplay})]");
            sb.AppendLine($"  Salud: {(s.HealthPercent >= 0 ? $"{s.HealthPercent:0}% ({s.HealthLabel})" : "desconocida")}");
            sb.AppendLine($"  Estado SMART: {s.SmartStatus}");
            if (s.TemperatureC is { } t) sb.AppendLine($"  Temperatura: {t:0} C");
            if (s.PowerOnHours is { } h) sb.AppendLine($"  Horas de encendido: {h:N0}");
            if (s.HostWrittenTb is { } w) sb.AppendLine($"  Escrituras del host: {w:0.##} TB");
            foreach (var n in s.HealthNotes) sb.AppendLine($"  - {n}");
            foreach (var a in s.SmartAttributes)
                sb.AppendLine($"    {a.IdHex}  {a.Name,-36} act {a.Current,3}  peor {a.Worst,3}  bruto {a.RawDisplay}");
        }
    }

    private static void AppendBenchTxt(ReportData d, StringBuilder sb)
    {
        if (d.DiskBenchmark is { } db)
        {
            sb.AppendLine();
            sb.AppendLine($"### PRUEBA DE ALMACENAMIENTO ({db.TargetDrive}) ###");
            sb.AppendLine($"  Lectura secuencial   : {Format.MbPerSec(db.SeqReadMBps)}");
            sb.AppendLine($"  Escritura secuencial : {Format.MbPerSec(db.SeqWriteMBps)}");
            sb.AppendLine($"  Lectura 4K aleatoria : {Format.MbPerSec(db.RndReadMBps)} ({db.RndReadIops:N0} IOPS)");
            sb.AppendLine($"  Escritura 4K aleat. : {Format.MbPerSec(db.RndWriteMBps)} ({db.RndWriteIops:N0} IOPS)");
            sb.AppendLine($"  Latencia de lectura  : {db.AvgReadLatencyUs:0} us");
        }
        if (d.CpuBenchmark is { } cb)
        {
            sb.AppendLine();
            sb.AppendLine("### PRUEBA DE CPU ###");
            sb.AppendLine($"  Puntaje un núcleo : {cb.SingleCoreScore:0}");
            sb.AppendLine($"  Puntaje multinúcleo: {cb.MultiCoreScore:0}");
            sb.AppendLine($"  Throttling: {(cb.ThrottlingDetected ? $"SÍ (caída del {cb.ThrottlePercent:0}%)" : "no detectado")}");
        }
        if (d.RamBenchmark is { } rb)
        {
            sb.AppendLine();
            sb.AppendLine("### PRUEBA DE RAM ###");
            sb.AppendLine($"  Ancho de banda copia    : {rb.CopyBandwidthGBps:0.0} GB/s");
            sb.AppendLine($"  Ancho de banda lectura  : {rb.ReadBandwidthGBps:0.0} GB/s");
            sb.AppendLine($"  Ancho de banda escritura: {rb.WriteBandwidthGBps:0.0} GB/s");
            sb.AppendLine($"  Latencia                : {rb.LatencyNs:0} ns");
        }
    }

    private static void AppendScoreTxt(ReportData d, StringBuilder sb)
    {
        if (d.Score is not { } s) return;
        sb.AppendLine();
        sb.AppendLine("### PUNTAJE DEL SISTEMA ###");
        sb.AppendLine($"  GENERAL: {s.Overall:0}/100");
        foreach (var e in s.Entries) sb.AppendLine($"  {e.Name,-24} {e.Score,5:0}  {e.Detail}");
        sb.AppendLine("  Recomendaciones:");
        foreach (var r in s.Recommendations) sb.AppendLine($"  - {r.Text}");
    }

    // ---------- CSV ----------
    private static void ExportCsv(ReportData d, string path)
    {
        var sb = new StringBuilder();
        sb.AppendLine("Sección,Grupo,Nombre,Valor,Severidad");
        static string Q(string s) => $"\"{s.Replace("\"", "\"\"")}\"";
        foreach (var (section, groups) in d.Sections)
            foreach (var g in groups)
                foreach (var i in g.Items)
                    sb.AppendLine($"{Q(section)},{Q(g.Title)},{Q(i.Name)},{Q(i.Value)},{i.Severity}");
        foreach (var s in d.Storage)
            foreach (var a in s.SmartAttributes)
                sb.AppendLine($"{Q("SMART")},{Q(s.Model)},{Q($"{a.IdHex} {a.Name}")},{Q($"act={a.Current};peor={a.Worst};bruto={a.RawValue}")},{a.Severity}");
        File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
    }

    // ---------- JSON ----------
    private static void ExportJson(ReportData d, string path)
    {
        var obj = new
        {
            generator = "SPECS - Diagnóstico del sistema 2.0",
            generated = d.Generated,
            computer = d.ComputerName,
            user = d.UserName,
            sections = d.Sections.ToDictionary(
                kv => kv.Key,
                kv => kv.Value.Select(g => new
                {
                    group = g.Title,
                    items = g.Items.Select(i => new { i.Name, i.Value, severity = i.Severity.ToString() })
                })),
            storage = d.Storage.Select(s => new
            {
                s.Model, s.Serial, s.Firmware, s.Interface, s.TypeDisplay,
                sizeBytes = s.SizeBytes,
                healthPercent = s.HealthPercent, s.HealthLabel, s.SmartStatus,
                temperatureC = s.TemperatureC, powerOnHours = s.PowerOnHours,
                powerCycles = s.PowerCycles, hostWrittenTb = s.HostWrittenTb, hostReadsTb = s.HostReadsTb,
                reallocatedSectors = s.ReallocatedSectors, pendingSectors = s.PendingSectors,
                percentageUsed = s.PercentageUsed, availableSpare = s.AvailableSparePercent,
                notes = s.HealthNotes,
                smart = s.SmartAttributes.Select(a => new { id = a.IdHex, a.Name, a.Current, a.Worst, raw = a.RawValue })
            }),
            benchmarks = new { disk = d.DiskBenchmark, cpu = d.CpuBenchmark, ram = d.RamBenchmark },
            score = d.Score
        };
        File.WriteAllText(path, JsonSerializer.Serialize(obj, new JsonSerializerOptions { WriteIndented = true }), Encoding.UTF8);
    }

    // ---------- HTML ----------
    private static void ExportHtml(ReportData d, string path)
    {
        var sb = new StringBuilder();
        sb.Append($$"""
<!DOCTYPE html>
<html lang="es"><head><meta charset="utf-8"><title>Informe SPECS — {{d.ComputerName}}</title>
<style>
 body{font-family:'Segoe UI',sans-serif;background:#0f1115;color:#dfe3e8;margin:0;padding:32px;}
 .logo{font-size:34px;font-weight:800;letter-spacing:6px;color:#3b82f6;}
 .sub{color:#8a93a0;margin-bottom:28px;}
 h2{color:#60a5fa;border-bottom:1px solid #263042;padding-bottom:6px;margin-top:36px;}
 .card{background:#171a21;border:1px solid #232a37;border-radius:12px;padding:16px 20px;margin:14px 0;}
 .card h3{margin:0 0 10px;color:#e8ecf1;font-size:15px;}
 table{width:100%;border-collapse:collapse;font-size:13px;}
 td{padding:3px 8px;vertical-align:top;}
 td.k{color:#8a93a0;width:280px;}
 .sev-Excellent{color:#34d399}.sev-Good{color:#60a5fa}.sev-Warning{color:#fbbf24}.sev-Critical{color:#f87171}
 .bar{background:#232a37;border-radius:6px;height:10px;overflow:hidden;margin:4px 0 12px;}
 .bar>div{height:100%;border-radius:6px;}
 .rec{padding:8px 12px;border-left:3px solid #fbbf24;background:#1b1f29;margin:6px 0;border-radius:0 8px 8px 0;}
</style></head><body>
<div class="logo">SPECS</div>
<div class="sub">Informe de diagnóstico del sistema — {{d.ComputerName}} / {{d.UserName}} — {{d.Generated:dd/MM/yyyy HH:mm}}</div>
""");
        foreach (var (section, groups) in d.Sections)
        {
            sb.Append($"<h2>{H(section)}</h2>");
            foreach (var g in groups)
            {
                sb.Append($"<div class=\"card\"><h3>{H(g.Title)}</h3><table>");
                foreach (var i in g.Items)
                    sb.Append($"<tr><td class=\"k\">{H(i.Name)}</td><td class=\"sev-{i.Severity}\">{H(i.Value)}</td></tr>");
                sb.Append("</table></div>");
            }
        }

        if (d.Storage.Count > 0)
        {
            sb.Append("<h2>Salud del almacenamiento</h2>");
            foreach (var s in d.Storage)
            {
                string color = s.HealthSeverity switch
                {
                    Severity.Excellent => "#34d399", Severity.Good => "#60a5fa",
                    Severity.Warning => "#fbbf24", Severity.Critical => "#f87171", _ => "#8a93a0"
                };
                sb.Append($"<div class=\"card\"><h3>{H(s.Model)} — {s.SizeDisplay} ({H(s.TypeDisplay)})</h3>");
                if (s.HealthPercent >= 0)
                {
                    sb.Append($"<div>Salud: <b style=\"color:{color}\">{s.HealthPercent:0}% ({s.HealthLabel})</b></div>");
                    sb.Append($"<div class=\"bar\"><div style=\"width:{s.HealthPercent:0}%;background:{color}\"></div></div>");
                }
                sb.Append("<table>");
                void Row(string k, string? v) { if (!string.IsNullOrEmpty(v) && v != "—") sb.Append($"<tr><td class=\"k\">{H(k)}</td><td>{H(v)}</td></tr>"); }
                Row("Estado SMART", s.SmartStatus);
                Row("Temperatura", s.TemperatureC is { } t ? $"{t:0} °C" : null);
                Row("Horas de encendido", s.PowerOnHours?.ToString("N0"));
                Row("Escrituras del host", s.HostWrittenTb is { } w ? $"{w:0.##} TB" : null);
                Row("Notas", string.Join(" ", s.HealthNotes));
                sb.Append("</table>");
                if (s.SmartAttributes.Count > 0)
                {
                    sb.Append("<table style=\"margin-top:10px\"><tr><td class=\"k\"><b>Atributo SMART</b></td><td><b>Actual / Peor / Bruto</b></td></tr>");
                    foreach (var a in s.SmartAttributes)
                        sb.Append($"<tr><td class=\"k\">{a.IdHex} {H(a.Name)}</td><td class=\"sev-{a.Severity}\">{a.Current} / {a.Worst} / {a.RawDisplay}</td></tr>");
                    sb.Append("</table>");
                }
                sb.Append("</div>");
            }
        }

        if (d.DiskBenchmark is { } db)
        {
            sb.Append($"<h2>Prueba de almacenamiento ({H(db.TargetDrive)})</h2><div class=\"card\">");
            AppendHtmlBar(sb, "Lectura secuencial", db.SeqReadMBps, 7000, Format.MbPerSec(db.SeqReadMBps));
            AppendHtmlBar(sb, "Escritura secuencial", db.SeqWriteMBps, 7000, Format.MbPerSec(db.SeqWriteMBps));
            AppendHtmlBar(sb, "Lectura aleatoria 4K", db.RndReadMBps, 400, $"{Format.MbPerSec(db.RndReadMBps)} · {db.RndReadIops:N0} IOPS");
            AppendHtmlBar(sb, "Escritura aleatoria 4K", db.RndWriteMBps, 400, $"{Format.MbPerSec(db.RndWriteMBps)} · {db.RndWriteIops:N0} IOPS");
            sb.Append("</div>");
        }
        if (d.CpuBenchmark is { } cb)
            sb.Append($"<h2>Prueba de CPU</h2><div class=\"card\"><table>" +
                      $"<tr><td class=\"k\">Puntaje de un núcleo</td><td>{cb.SingleCoreScore:0}</td></tr>" +
                      $"<tr><td class=\"k\">Puntaje multinúcleo</td><td>{cb.MultiCoreScore:0}</td></tr>" +
                      $"<tr><td class=\"k\">Throttling</td><td>{(cb.ThrottlingDetected ? $"Detectado (caída del {cb.ThrottlePercent:0}%)" : "No detectado")}</td></tr></table></div>");
        if (d.RamBenchmark is { } rb)
            sb.Append($"<h2>Prueba de RAM</h2><div class=\"card\"><table>" +
                      $"<tr><td class=\"k\">Ancho de banda de copia</td><td>{rb.CopyBandwidthGBps:0.0} GB/s</td></tr>" +
                      $"<tr><td class=\"k\">Latencia</td><td>{rb.LatencyNs:0} ns</td></tr></table></div>");

        if (d.Score is { } sc)
        {
            sb.Append($"<h2>Puntaje del sistema — {sc.Overall:0}/100</h2><div class=\"card\">");
            foreach (var e in sc.Entries)
                AppendHtmlBar(sb, e.Name, e.Score, 100, $"{e.Score:0}/100 — {e.Detail}"); // AppendHtmlBar encodes
            sb.Append("</div><h2>Recomendaciones</h2>");
            foreach (var r in sc.Recommendations)
                sb.Append($"<div class=\"rec\">{H(r.Text)}</div>");
        }

        sb.Append("</body></html>");
        File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
    }

    private static void AppendHtmlBar(StringBuilder sb, string label, double value, double max, string text)
    {
        double pct = Math.Clamp(value / max * 100, 1, 100);
        sb.Append($"<div>{H(label)}: <b>{H(text)}</b></div><div class=\"bar\"><div style=\"width:{pct:0}%;background:#3b82f6\"></div></div>");
    }

    private static string H(string s) => System.Net.WebUtility.HtmlEncode(s);

    // ---------- PDF ----------
    private static void ExportPdf(ReportData d, string path)
    {
        var pdf = new PdfWriter();
        pdf.Title("SPECS  -  Diagnóstico del sistema");
        pdf.Paragraph($"Informe de diagnóstico de {d.ComputerName} (usuario {d.UserName}), generado el {d.Generated:dd/MM/yyyy HH:mm}.");

        foreach (var (section, groups) in d.Sections)
        {
            pdf.Heading(section);
            foreach (var g in groups)
            {
                pdf.KeyValue(g.Title, "");
                foreach (var i in g.Items)
                    pdf.KeyValue("   " + i.Name, i.Value, DotFor(i.Severity));
            }
        }

        if (d.Storage.Count > 0)
        {
            pdf.Heading("Salud del almacenamiento");
            foreach (var s in d.Storage)
            {
                pdf.KeyValue(s.Model, $"{s.SizeDisplay}, {s.TypeDisplay}");
                if (s.HealthPercent >= 0)
                    pdf.KeyValue("   Salud", $"{s.HealthPercent:0}% ({s.HealthLabel})", DotFor(s.HealthSeverity));
                pdf.KeyValue("   Estado SMART", s.SmartStatus);
                if (s.TemperatureC is { } t) pdf.KeyValue("   Temperatura", $"{t:0} degC");
                if (s.PowerOnHours is { } h) pdf.KeyValue("   Horas de encendido", h.ToString("N0"));
                if (s.HostWrittenTb is { } w) pdf.KeyValue("   Escrituras del host", $"{w:0.##} TB");
                foreach (var n in s.HealthNotes) pdf.KeyValue("   Nota", n);
            }
        }

        if (d.DiskBenchmark is { } db)
        {
            pdf.Heading($"Prueba de almacenamiento ({db.TargetDrive})");
            pdf.KeyValue("Lectura secuencial", Format.MbPerSec(db.SeqReadMBps));
            pdf.KeyValue("Escritura secuencial", Format.MbPerSec(db.SeqWriteMBps));
            pdf.KeyValue("Lectura aleatoria 4K", $"{Format.MbPerSec(db.RndReadMBps)} ({db.RndReadIops:N0} IOPS)");
            pdf.KeyValue("Escritura aleatoria 4K", $"{Format.MbPerSec(db.RndWriteMBps)} ({db.RndWriteIops:N0} IOPS)");
        }
        if (d.CpuBenchmark is { } cb)
        {
            pdf.Heading("Prueba de CPU");
            pdf.KeyValue("Puntaje de un núcleo", cb.SingleCoreScore.ToString("0"));
            pdf.KeyValue("Puntaje multinúcleo", cb.MultiCoreScore.ToString("0"));
            pdf.KeyValue("Throttling (limitación térmica)", cb.ThrottlingDetected ? $"Detectado (caída del {cb.ThrottlePercent:0}%)" : "No detectado");
        }
        if (d.RamBenchmark is { } rb)
        {
            pdf.Heading("Prueba de RAM");
            pdf.KeyValue("Ancho de banda de copia", $"{rb.CopyBandwidthGBps:0.0} GB/s");
            pdf.KeyValue("Latencia", $"{rb.LatencyNs:0} ns");
        }
        if (d.Score is { } sc)
        {
            pdf.Heading($"Puntaje del sistema: {sc.Overall:0}/100");
            foreach (var e in sc.Entries)
                pdf.KeyValue(e.Name, $"{e.Score:0}/100 - {e.Detail}", DotFor(e.Severity));
            foreach (var r in sc.Recommendations)
                pdf.KeyValue("Recomendación", r.Text, DotFor(r.Severity));
        }
        pdf.Save(path);
    }

    private static (double, double, double)? DotFor(Severity s) => s switch
    {
        Severity.Excellent => (0.2, 0.83, 0.6),
        Severity.Good => (0.38, 0.65, 0.98),
        Severity.Warning => (0.98, 0.75, 0.14),
        Severity.Critical => (0.97, 0.44, 0.44),
        _ => null
    };
}
