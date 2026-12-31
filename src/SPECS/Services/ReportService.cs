using System.IO;
using System.Text;
using System.Text.Json;
using Specs.Core;
using Specs.Models;

namespace Specs.Services;

public static class ReportService
{
    public static void Export(ReportData data, string path)
    {
        if (SafeMode.Active)
        {
            // Primero de todo, en cualquier formato.
            var rest = data.Sections.ToList();
            data.Sections.Clear();
            data.Sections["Modo seguro"] = new() { new InfoGroup("Modo seguro").Add("Aviso",
                "Este informe se generó en modo seguro: pueden faltar datos y lecturas de sensores.", Severity.Warning) };
            foreach (var (name, groups) in rest) data.Sections[name] = groups;
        }
        switch (Path.GetExtension(path).ToLowerInvariant())
        {
            case ".json": ExportJson(data, path); break;
            case ".html": ExportHtml(data, path); break;
            case ".csv": ExportCsv(data, path); break;
            case ".pdf": ExportPdf(data, path); break;
            default: ExportTxt(data, path); break;
        }
    }

    /// <summary>
    /// Exporta sin datos personales. Primero se arma en un archivo aparte y se revisa: si quedó algún dato conocido,
    /// no se guarda nada y se devuelve qué clase de dato era (lista vacía = guardado).
    /// </summary>
    public static List<string> ExportPrivate(ReportData data, string path, IEnumerable<SensitiveValue> known)
    {
        var scrubber = new Scrubber(known, L.T("oculto"));
        var clean = PrivacyReport.Redact(data, scrubber);
        var temp = Path.Combine(Path.GetTempPath(), $"specs-informe-{Guid.NewGuid():N}{Path.GetExtension(path)}");
        try
        {
            Export(clean, temp);
            var leaks = scrubber.Leaks(PrivacyReport.ReadableText(temp) + "\n" + PrivacyReport.AllText(clean));
            if (leaks.Count == 0) File.Copy(temp, path, overwrite: true);
            return leaks;
        }
        finally { try { File.Delete(temp); } catch (Exception ex) { Log.Warn($"Report: quedó un archivo temporal sin borrar: {Log.Cause(ex)}"); } }
    }

    // ---------- TXT ----------
    private static string T(string? s) => L.T(s ?? "");

    private static void ExportTxt(ReportData d, string path)
    {
        var sb = new StringBuilder();
        sb.AppendLine("=====================================================");
        sb.AppendLine("  " + T("SPECS OPTIMUS - Diagnóstico y Optimización del Sistema - Informe"));
        sb.AppendLine($"  {d.ComputerName} / {d.UserName}  -  {d.Generated:yyyy-MM-dd HH:mm}");
        sb.AppendLine("=====================================================");
        foreach (var (section, groups) in d.Sections)
        {
            sb.AppendLine();
            sb.AppendLine($"### {T(section).ToUpperInvariant()} ###");
            foreach (var g in groups)
            {
                sb.AppendLine();
                sb.AppendLine($"[{T(g.Title)}]");
                foreach (var i in g.Items)
                    sb.AppendLine($"  {T(i.Name),-32} {T(i.Value)}{(i.HasSeverity ? $"  ({i.Severity})" : "")}");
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
        sb.AppendLine($"### {T("Salud del almacenamiento").ToUpperInvariant()} ###");
        foreach (var s in d.Storage)
        {
            sb.AppendLine();
            sb.AppendLine($"[{s.Model} ({s.SizeDisplay}, {T(s.TypeDisplay)})]");
            sb.AppendLine($"  {T("Salud")}: {(s.HealthPercent >= 0 ? $"{s.HealthPercent:0}% ({T(s.HealthLabel)})" : T("desconocida"))}");
            sb.AppendLine($"  {T("Estado SMART")}: {T(s.SmartStatus)}");
            if (s.TemperatureC is { } t) sb.AppendLine($"  {T("Temperatura")}: {t:0} C");
            if (s.PowerOnHours is { } h) sb.AppendLine($"  {T("Horas de encendido")}: {h:N0}");
            if (s.HostWrittenTb is { } w) sb.AppendLine($"  {T("Escrituras del host")}: {w:0.##} TB");
            foreach (var n in s.HealthNotes) sb.AppendLine($"  - {T(n)}");
            foreach (var a in s.SmartAttributes)
                sb.AppendLine($"    {a.IdHex}  {T(a.Name),-36} {T("act")} {a.Current,3}  {T("peor")} {a.Worst,3}  {T("bruto")} {a.RawDisplay}");
        }
    }

    private static void AppendBenchTxt(ReportData d, StringBuilder sb)
    {
        if (d.DiskBenchmark is { } db)
        {
            sb.AppendLine();
            sb.AppendLine($"### {T("Prueba de almacenamiento").ToUpperInvariant()} ({db.TargetDrive}) ###");
            sb.AppendLine($"  {T("Lectura secuencial")}: {Format.MbPerSec(db.SeqReadMBps)}");
            sb.AppendLine($"  {T("Escritura secuencial")}: {Format.MbPerSec(db.SeqWriteMBps)}");
            sb.AppendLine($"  {T("Lectura aleatoria 4K")}: {Format.MbPerSec(db.RndReadMBps)} ({db.RndReadIops:N0} IOPS)");
            sb.AppendLine($"  {T("Escritura aleatoria 4K")}: {Format.MbPerSec(db.RndWriteMBps)} ({db.RndWriteIops:N0} IOPS)");
            sb.AppendLine($"  {T("Latencia de lectura")}: {db.AvgReadLatencyUs:0} us");
        }
        if (d.CpuBenchmark is { } cb)
        {
            sb.AppendLine();
            sb.AppendLine($"### {T("Prueba de CPU").ToUpperInvariant()} ###");
            sb.AppendLine($"  {T("Puntaje de un núcleo")}: {cb.SingleCoreScore:0}");
            sb.AppendLine($"  {T("Puntaje multinúcleo")}: {cb.MultiCoreScore:0}");
            sb.AppendLine($"  Throttling: {(cb.ThrottlingDetected ? L.F("Detectado (caída del {0:0}%)", cb.ThrottlePercent) : T("No detectado"))}");
        }
        if (d.RamBenchmark is { } rb)
        {
            sb.AppendLine();
            sb.AppendLine($"### {T("Prueba de RAM").ToUpperInvariant()} ###");
            sb.AppendLine($"  {T("Ancho de banda de copia")}: {rb.CopyBandwidthGBps:0.0} GB/s");
            sb.AppendLine($"  {T("Ancho de banda de lectura")}: {rb.ReadBandwidthGBps:0.0} GB/s");
            sb.AppendLine($"  {T("Ancho de banda de escritura")}: {rb.WriteBandwidthGBps:0.0} GB/s");
            sb.AppendLine($"  {T("Latencia")}: {rb.LatencyNs:0} ns");
        }
    }

    private static void AppendScoreTxt(ReportData d, StringBuilder sb)
    {
        if (d.Score is not { } s) return;
        sb.AppendLine();
        sb.AppendLine($"### {T("Puntaje del sistema").ToUpperInvariant()} ###");
        sb.AppendLine($"  {T("General").ToUpperInvariant()}: {s.Overall:0}/100");
        foreach (var e in s.Entries) sb.AppendLine($"  {T(e.Name),-24} {e.Score,5:0}  {T(e.Detail)}");
        sb.AppendLine($"  {T("Recomendaciones")}:");
        foreach (var r in s.Recommendations) sb.AppendLine($"  - {T(r.Text)}");
    }

    // ---------- CSV ----------
    private static void ExportCsv(ReportData d, string path)
    {
        var sb = new StringBuilder();
        sb.AppendLine(string.Join(",", new[] { "Sección", "Grupo", "Nombre", "Valor", "Severidad" }.Select(T)));
        static string Q(string s) => $"\"{s.Replace("\"", "\"\"")}\"";
        foreach (var (section, groups) in d.Sections)
            foreach (var g in groups)
                foreach (var i in g.Items)
                    sb.AppendLine($"{Q(T(section))},{Q(T(g.Title))},{Q(T(i.Name))},{Q(T(i.Value))},{i.Severity}");
        foreach (var s in d.Storage)
            foreach (var a in s.SmartAttributes)
                sb.AppendLine($"{Q("SMART")},{Q(s.Model)},{Q($"{a.IdHex} {T(a.Name)}")},{Q($"{T("act")}={a.Current};{T("peor")}={a.Worst};{T("bruto")}={a.RawValue}")},{a.Severity}");
        File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
    }

    // ---------- JSON ----------
    private static void ExportJson(ReportData d, string path)
    {
        var obj = new
        {
            generator = Core.AppInfo.Product,
            generated = d.Generated,
            computer = d.ComputerName,
            user = d.UserName,
            sections = d.Sections.ToDictionary(
                kv => T(kv.Key),
                kv => kv.Value.Select(g => new
                {
                    group = T(g.Title),
                    items = g.Items.Select(i => new { Name = T(i.Name), Value = T(i.Value), severity = i.Severity.ToString() })
                })),
            storage = d.Storage.Select(s => new
            {
                s.Model, s.Serial, s.Firmware, s.Interface, s.TypeDisplay,
                sizeBytes = s.SizeBytes,
                healthPercent = s.HealthPercent, HealthLabel = T(s.HealthLabel), SmartStatus = T(s.SmartStatus),
                temperatureC = s.TemperatureC, powerOnHours = s.PowerOnHours,
                powerCycles = s.PowerCycles, hostWrittenTb = s.HostWrittenTb, hostReadsTb = s.HostReadsTb,
                reallocatedSectors = s.ReallocatedSectors, pendingSectors = s.PendingSectors,
                percentageUsed = s.PercentageUsed, availableSpare = s.AvailableSparePercent,
                notes = s.HealthNotes.Select(T),
                smart = s.SmartAttributes.Select(a => new { id = a.IdHex, Name = T(a.Name), a.Current, a.Worst, raw = a.RawValue })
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
<html lang="{{L.Lang}}"><head><meta charset="utf-8"><title>{{H(L.F("Informe SPECS OPTIMUS — {0}", d.ComputerName))}}</title>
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
<div class="logo">SPECS OPTIMUS</div>
<div class="sub">{{H(T("Informe de diagnóstico del sistema"))}} — {{H(d.ComputerName)}} / {{H(d.UserName)}} — {{d.Generated:dd/MM/yyyy HH:mm}}</div>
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
            sb.Append($"<h2>{H("Salud del almacenamiento")}</h2>");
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
                    sb.Append($"<div>{H("Salud")}: <b style=\"color:{color}\">{s.HealthPercent:0}% ({H(s.HealthLabel)})</b></div>");
                    sb.Append($"<div class=\"bar\"><div style=\"width:{s.HealthPercent:0}%;background:{color}\"></div></div>");
                }
                sb.Append("<table>");
                void Row(string k, string? v) { if (!string.IsNullOrEmpty(v) && v != "—") sb.Append($"<tr><td class=\"k\">{H(k)}</td><td>{H(v)}</td></tr>"); }
                Row("Estado SMART", s.SmartStatus);
                Row("Temperatura", s.TemperatureC is { } t ? $"{t:0} °C" : null);
                Row("Horas de encendido", s.PowerOnHours?.ToString("N0"));
                Row("Escrituras del host", s.HostWrittenTb is { } w ? $"{w:0.##} TB" : null);
                Row("Notas", string.Join(" ", s.HealthNotes.Select(T)));
                sb.Append("</table>");
                if (s.SmartAttributes.Count > 0)
                {
                    sb.Append($"<table style=\"margin-top:10px\"><tr><td class=\"k\"><b>{H("Atributo SMART")}</b></td><td><b>{H("Actual / Peor / Bruto")}</b></td></tr>");
                    foreach (var a in s.SmartAttributes)
                        sb.Append($"<tr><td class=\"k\">{a.IdHex} {H(a.Name)}</td><td class=\"sev-{a.Severity}\">{a.Current} / {a.Worst} / {a.RawDisplay}</td></tr>");
                    sb.Append("</table>");
                }
                sb.Append("</div>");
            }
        }

        if (d.DiskBenchmark is { } db)
        {
            sb.Append($"<h2>{H("Prueba de almacenamiento")} ({H(db.TargetDrive)})</h2><div class=\"card\">");
            AppendHtmlBar(sb, "Lectura secuencial", db.SeqReadMBps, 7000, Format.MbPerSec(db.SeqReadMBps));
            AppendHtmlBar(sb, "Escritura secuencial", db.SeqWriteMBps, 7000, Format.MbPerSec(db.SeqWriteMBps));
            AppendHtmlBar(sb, "Lectura aleatoria 4K", db.RndReadMBps, 400, $"{Format.MbPerSec(db.RndReadMBps)} · {db.RndReadIops:N0} IOPS");
            AppendHtmlBar(sb, "Escritura aleatoria 4K", db.RndWriteMBps, 400, $"{Format.MbPerSec(db.RndWriteMBps)} · {db.RndWriteIops:N0} IOPS");
            sb.Append("</div>");
        }
        if (d.CpuBenchmark is { } cb)
            sb.Append($"<h2>{H("Prueba de CPU")}</h2><div class=\"card\"><table>" +
                      $"<tr><td class=\"k\">{H("Puntaje de un núcleo")}</td><td>{cb.SingleCoreScore:0}</td></tr>" +
                      $"<tr><td class=\"k\">{H("Puntaje multinúcleo")}</td><td>{cb.MultiCoreScore:0}</td></tr>" +
                      $"<tr><td class=\"k\">Throttling</td><td>{H(cb.ThrottlingDetected ? L.F("Detectado (caída del {0:0}%)", cb.ThrottlePercent) : "No detectado")}</td></tr></table></div>");
        if (d.RamBenchmark is { } rb)
            sb.Append($"<h2>{H("Prueba de RAM")}</h2><div class=\"card\"><table>" +
                      $"<tr><td class=\"k\">{H("Ancho de banda de copia")}</td><td>{rb.CopyBandwidthGBps:0.0} GB/s</td></tr>" +
                      $"<tr><td class=\"k\">{H("Latencia")}</td><td>{rb.LatencyNs:0} ns</td></tr></table></div>");

        if (d.Score is { } sc)
        {
            sb.Append($"<h2>{H("Puntaje del sistema")} — {sc.Overall:0}/100</h2><div class=\"card\">");
            foreach (var e in sc.Entries)
                AppendHtmlBar(sb, e.Name, e.Score, 100, $"{e.Score:0}/100 — {T(e.Detail)}"); // AppendHtmlBar encodes
            sb.Append($"</div><h2>{H("Recomendaciones")}</h2>");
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

    private static string H(string? s) => System.Net.WebUtility.HtmlEncode(L.T(s ?? ""));

    // ---------- PDF ----------
    private static readonly (double, double, double) Green = (0.13, 0.70, 0.37), Blue = (0.23, 0.51, 0.96), Amber = (0.92, 0.6, 0.1), Red = (0.86, 0.2, 0.2);

    private static (double, double, double) ColorFor(double pctGood) => pctGood >= 85 ? Green : pctGood >= 65 ? Blue : pctGood >= 40 ? Amber : Red;

    /// <summary>Resumen gráfico del PDF: puntaje, uso de memoria y unidades, salud de discos y pruebas de rendimiento.</summary>
    private static void PdfCharts(PdfWriter pdf, ReportData d)
    {
        try
        {
            pdf.Heading("Resumen gráfico");
            if (d.Score is { } sc)
            {
                var bars = new List<(string, double, string, (double, double, double))> { ("Puntaje general", sc.Overall / 100, $"{sc.Overall:0}/100", ColorFor(sc.Overall)) };
                bars.AddRange(sc.Entries.Select(e => (e.Name, e.Score / 100, $"{e.Score:0}/100", ColorFor(e.Score))));
                pdf.BarChart("Puntaje del sistema", bars);
            }
            var mem = MemoryOptimizer.Snapshot();
            if (mem.TotalBytes > 0)
                pdf.BarChart("Memoria RAM en uso", new[] { (L.F("{0} de {1}", Format.Bytes(mem.UsedBytes), Format.Bytes(mem.TotalBytes)), mem.UsedPercent / 100, $"{mem.UsedPercent:0} %", ColorFor(100 - mem.UsedPercent + 10)) });
            var drives = new List<(string, double, string, (double, double, double))>();
            foreach (var dr in DriveInfo.GetDrives())
            {
                try
                {
                    if (dr.DriveType != DriveType.Fixed || !dr.IsReady || dr.TotalSize <= 0) continue;
                    double used = 1 - (double)dr.AvailableFreeSpace / dr.TotalSize;
                    string label = d.HidePersonal ? dr.Name.TrimEnd('\\') : $"{dr.Name.TrimEnd('\\')} {dr.VolumeLabel}".Trim();
                    drives.Add((label, used, L.F("{0:0} % · libre {1}", used * 100, Format.Bytes((ulong)dr.AvailableFreeSpace)), used < 0.75 ? Green : used < 0.9 ? Amber : Red));
                }
                catch (Exception ex) { Log.Once("Report: drive", ex); }
            }
            pdf.BarChart("Espacio usado en las unidades", drives);
            var health = d.Storage.Where(s => s.HealthPercent >= 0).Select(s => (s.Model, s.HealthPercent / 100, $"{s.HealthPercent:0} % ({T(s.HealthLabel)})", ColorFor(s.HealthPercent))).ToList();
            pdf.BarChart("Salud de los discos (SMART)", health);
            if (d.DiskBenchmark is { } db)
            {
                double max = Math.Max(Math.Max(db.SeqReadMBps, db.SeqWriteMBps), 1);
                pdf.BarChart(L.F("Prueba de disco ({0})", db.TargetDrive), new[]
                {
                    ("Lectura secuencial", db.SeqReadMBps / max, $"{db.SeqReadMBps:0} MB/s", Blue),
                    ("Escritura secuencial", db.SeqWriteMBps / max, $"{db.SeqWriteMBps:0} MB/s", Blue),
                    ("Lectura aleatoria 4K", db.RndReadMBps / max, $"{db.RndReadMBps:0.0} MB/s", Green),
                    ("Escritura aleatoria 4K", db.RndWriteMBps / max, $"{db.RndWriteMBps:0.0} MB/s", Green),
                });
            }
            if (d.CpuBenchmark is { } cb)
            {
                double max = Math.Max(cb.MultiCoreScore, 1);
                pdf.BarChart("Prueba de procesador", new[]
                {
                    ("Un núcleo", cb.SingleCoreScore / max, L.F("{0:N0} puntos", cb.SingleCoreScore), Blue),
                    ("Todos los núcleos", cb.MultiCoreScore / max, L.F("{0:N0} puntos", cb.MultiCoreScore), Green),
                });
            }
        }
        catch (Exception ex) { Log.Warn($"PDF charts: {ex.Message}"); }
    }
    private static void ExportPdf(ReportData d, string path)
    {
        var pdf = new PdfWriter();
        pdf.Title("SPECS OPTIMUS  -  Diagnóstico y Optimización del Sistema");
        pdf.Paragraph(L.F("Informe de diagnóstico de {0} (usuario {1}), generado el {2:dd/MM/yyyy HH:mm}.", d.ComputerName, d.UserName, d.Generated));
        PdfCharts(pdf, d);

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
                pdf.KeyValue(s.Model, $"{s.SizeDisplay}, {T(s.TypeDisplay)}");
                if (s.HealthPercent >= 0)
                    pdf.KeyValue("   Salud", $"{s.HealthPercent:0}% ({T(s.HealthLabel)})", DotFor(s.HealthSeverity));
                pdf.KeyValue("   Estado SMART", s.SmartStatus);
                if (s.TemperatureC is { } t) pdf.KeyValue("   Temperatura", $"{t:0} degC");
                if (s.PowerOnHours is { } h) pdf.KeyValue("   Horas de encendido", h.ToString("N0"));
                if (s.HostWrittenTb is { } w) pdf.KeyValue("   Escrituras del host", $"{w:0.##} TB");
                foreach (var n in s.HealthNotes) pdf.KeyValue("   Nota", n);
            }
        }

        if (d.DiskBenchmark is { } db)
        {
            pdf.Heading($"{T("Prueba de almacenamiento")} ({db.TargetDrive})");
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
            pdf.KeyValue("Throttling (limitación térmica)", cb.ThrottlingDetected ? L.F("Detectado (caída del {0:0}%)", cb.ThrottlePercent) : "No detectado");
        }
        if (d.RamBenchmark is { } rb)
        {
            pdf.Heading("Prueba de RAM");
            pdf.KeyValue("Ancho de banda de copia", $"{rb.CopyBandwidthGBps:0.0} GB/s");
            pdf.KeyValue("Latencia", $"{rb.LatencyNs:0} ns");
        }
        if (d.Score is { } sc)
        {
            pdf.Heading(L.F("Puntaje del sistema: {0:0}/100", sc.Overall));
            foreach (var e in sc.Entries)
                pdf.KeyValue(e.Name, $"{e.Score:0}/100 - {T(e.Detail)}", DotFor(e.Severity));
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
