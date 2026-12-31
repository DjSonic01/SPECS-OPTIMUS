using Microsoft.Diagnostics.Tracing.Parsers;
using Microsoft.Diagnostics.Tracing.Session;
using Specs.Core;

namespace Specs.Services;

/// <summary>
/// Bytes de red por proceso, de los eventos TCP/IP y UDP del núcleo de Windows (ETW). Sólo como administrador, y sólo
/// mientras se está mirando: la sesión es propia y se cierra siempre.
/// </summary>
public sealed class ProgramNetworkService : IDisposable
{
    private const string SessionName = "SPECS-Optimus-Red";

    private readonly object _gate = new();
    private readonly Dictionary<int, long> _bytes = new();
    private TraceEventSession? _session;
    private bool _stopped;

    public static bool IsElevated
    {
        get { try { return TraceEventSession.IsElevated() ?? false; } catch { return false; } }
    }

    /// <summary>false si no se pudo abrir la sesión o se cortó sola.</summary>
    public bool Failed { get; private set; }

    /// <summary>Cierra la sesión que hubiera quedado de un cierre inesperado.</summary>
    public static void CloseOrphanSession()
    {
        try
        {
            if (!IsElevated || !TraceEventSession.GetActiveSessionNames().Contains(SessionName)) return;
            using var session = TraceEventSession.GetActiveSession(SessionName);
            session?.Stop(true);
        }
        catch (Exception ex) { Log.Warn($"Red por programa, sesión anterior: {ex.Message}"); }
    }

    /// <param name="previous">Cierre de la sesión anterior: comparten nombre, así que primero tiene que terminar.</param>
    public void Start(Task? previous = null)
    {
        var thread = new Thread(() => { try { previous?.Wait(3000); } catch { /* si la sesión anterior falló al cerrar, igual se intenta abrir la nueva */ } Run(); }) { IsBackground = true, Name = "SPECS red por programa" };
        thread.Start();
    }

    private void Run()
    {
        TraceEventSession? session = null;
        try
        {
            // si quedó una sesión con este nombre (cierre inesperado), TraceEvent la reemplaza
            session = new TraceEventSession(SessionName) { StopOnDispose = true };
            lock (_gate)
            {
                if (_stopped) { session.Dispose(); return; }
                _session = session;
            }
            session.EnableKernelProvider(KernelTraceEventParser.Keywords.NetworkTCPIP);
            var k = session.Source.Kernel;
            k.TcpIpSend += d => Add(d.ProcessID, d.size);
            k.TcpIpRecv += d => Add(d.ProcessID, d.size);
            k.TcpIpSendIPV6 += d => Add(d.ProcessID, d.size);
            k.TcpIpRecvIPV6 += d => Add(d.ProcessID, d.size);
            k.UdpIpSend += d => Add(d.ProcessID, d.size);
            k.UdpIpRecv += d => Add(d.ProcessID, d.size);
            k.UdpIpSendIPV6 += d => Add(d.ProcessID, d.size);
            k.UdpIpRecvIPV6 += d => Add(d.ProcessID, d.size);
            session.Source.Process();   // hasta que se cierre la sesión
        }
        catch (Exception ex)
        {
            Failed = true;
            Log.Warn($"Red por programa: {ex.Message}");
        }
        finally
        {
            lock (_gate)
            {
                if (!_stopped) Failed = true;
                _session = null;
            }
            try { session?.Dispose(); } catch (Exception ex) { Log.Warn($"Red por programa, cierre: {Log.Cause(ex)}"); }
        }
    }

    private void Add(int pid, int size)
    {
        if (pid <= 0 || size <= 0) return;
        lock (_bytes) _bytes[pid] = _bytes.GetValueOrDefault(pid) + size;
    }

    /// <summary>Bytes por proceso desde la llamada anterior.</summary>
    public Dictionary<int, long> Take()
    {
        lock (_bytes)
        {
            var copy = new Dictionary<int, long>(_bytes);
            _bytes.Clear();
            return copy;
        }
    }

    public void Dispose()
    {
        TraceEventSession? session;
        lock (_gate) { _stopped = true; session = _session; _session = null; }
        try { session?.Dispose(); } catch (Exception ex) { Log.Warn($"Red por programa, al cerrar: {ex.Message}"); }
    }
}
