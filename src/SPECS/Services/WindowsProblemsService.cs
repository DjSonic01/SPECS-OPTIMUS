using System.Diagnostics.Eventing.Reader;
using Specs.Core;

namespace Specs.Services;

/// <summary>Lo que se pudo leer del registro de eventos.</summary>
public sealed record EventRead(List<RawEvent> Events, int Queries, int Failed, bool Denied, bool Capped);

/// <summary>Lee (sin modificar nada) los eventos que usa la pestaña «Problemas».</summary>
public static class WindowsProblemsService
{
    private const int PerQuery = 500, Total = 2000;

    public static EventRead Read(int days, CancellationToken ct)
    {
#if PRUEBAS
        if (DiagSample.Active) return new(DiagSample.Events(), 1, 0, false, false);
#endif
        var events = new List<RawEvent>();
        var queries = ProblemRules.Queries(days);
        int failed = 0;
        bool denied = false, capped = false;
        foreach (var q in queries)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                using var reader = new EventLogReader(new EventLogQuery(q.Log, PathType.LogName, q.XPath) { ReverseDirection = true });
                for (int n = 0; ; n++)
                {
                    ct.ThrowIfCancellationRequested();
                    using var record = reader.ReadEvent(TimeSpan.FromSeconds(5));
                    if (record is null) break;
                    if (n >= PerQuery) { capped = true; break; }
                    var e = ProblemRules.ParseXml(record.ToXml());
                    if (e is not null) events.Add(e);
                }
            }
            catch (OperationCanceledException) { throw; }
            catch (UnauthorizedAccessException) { failed++; denied = true; }
            catch (Exception ex) { failed++; Log.Warn($"Event log {q.Log}: {ex.Message}"); }
        }
        if (events.Count > Total)
        {
            events = events.OrderByDescending(e => e.Time).Take(Total).ToList();
            capped = true;
        }
        return new(events, queries.Count, failed, denied, capped);
    }

    public static void OpenViewer()
    {
        try
        {
            var path = System.IO.Path.Combine(Environment.SystemDirectory, "eventvwr.msc");
            using var _ = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path) { UseShellExecute = true });
        }
        catch (Exception ex) { Msg.Show(L.F("No se pudo abrir el Visor de eventos: {0}", ex.Message)); }
    }
}
