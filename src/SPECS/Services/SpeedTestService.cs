using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Specs.Services;

/// <summary>Resultado de una prueba de velocidad (se guarda en el historial).</summary>
public sealed class SpeedTestResult
{
    public DateTime Date { get; set; }
    public double DownMbps { get; set; }
    public double UpMbps { get; set; }
    /// <summary>Latencia en reposo (mediana, ms).</summary>
    public double PingMs { get; set; }
    public double JitterMs { get; set; }
    /// <summary>Latencia mientras se descarga / se sube (mediana, ms).</summary>
    public double DownLoadedMs { get; set; }
    public double UpLoadedMs { get; set; }
    /// <summary>Ciudad y código del centro de datos de Cloudflare («San Pablo · GRU»).</summary>
    public string Server { get; set; } = "";
    /// <summary>Proveedor de internet según Cloudflare (no se guarda la IP).</summary>
    public string Provider { get; set; } = "";
    /// <summary>«Cable», «Wi-Fi 5 GHz · señal 80 %»…</summary>
    public string Connection { get; set; } = "";
    public double DataMb { get; set; }
    public bool Short { get; set; }
    /// <summary>Cloudflare cortó la prueba antes de terminar: el resultado se calculó con lo que alcanzó a medir.</summary>
    public bool Partial { get; set; }

    /// <summary>Cuánto sube la latencia con la línea cargada (lo que se siente como lag al descargar).</summary>
    public double Bloat => Math.Max(0, Math.Max(DownLoadedMs, UpLoadedMs) - PingMs);
}

/// <summary>Avance de la prueba para la pantalla.</summary>
public sealed record SpeedTestProgress(string Phase, double Fraction, double CurrentMbps, double? PingMs, bool Upload);

/// <summary>Datos de la conexión que se usa para salir a internet.</summary>
public sealed record LinkInfo(bool IsWifi, string Name, double LinkMbps, int? WifiSignal, string WifiBand, string Text);

/// <summary>Cloudflare rechazó la prueba (403, 429…): no es un problema de la conexión del usuario.</summary>
public sealed class SpeedTestBlockedException : Exception
{
    public SpeedTestBlockedException(int status, string phase) : base($"HTTP {status} ({phase})") { Status = status; Phase = phase; }
    public int Status { get; }
    public string Phase { get; }
}

/// <summary>
/// Prueba de velocidad contra la red de Cloudflare (speed.cloudflare.com), con el método de su prueba de código abierto
/// (licencia MIT): latencia y jitter en reposo, bajada y subida, y latencia con la línea cargada medida por otra conexión.
/// Cloudflare rechaza los pedidos muy grandes de programas que no son su sitio web (403 a partir de unos 10 MB, según
/// reportes de otros proyectos), así que se usan bloques de hasta 8 MB por dos conexiones y la velocidad se calcula con
/// todo lo transferido después del primer segundo. Se revisa la respuesta de cada pedido: si Cloudflare corta la prueba
/// a mitad de camino se conserva lo medido (resultado parcial) y si la rechaza de entrada se avisa con claridad.
/// Sólo se conecta cuando el usuario inicia la prueba y no se identifica como otro programa.
/// </summary>
public sealed class SpeedTestService
{
    private const string Base = "https://speed.cloudflare.com";
    private const int MaxChunk = 8_000_000;
    private static readonly Regex ServerTimingRx = new(@"(?:cfReqDur|cfRequestDuration);\s*dur=([\d.]+)", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private long _bytes;   // datos totales de la prueba

    private static HttpClient NewClient()
    {
        var c = new HttpClient(new SocketsHttpHandler
        {
            AutomaticDecompression = DecompressionMethods.None,
            PooledConnectionLifetime = TimeSpan.FromMinutes(5),
            MaxConnectionsPerServer = 1,
            UseCookies = false,
        })
        { Timeout = TimeSpan.FromSeconds(30) };
        c.DefaultRequestHeaders.UserAgent.ParseAdd("SPECS-OPTIMUS/" + Core.AppInfo.ShortVersion);
        c.DefaultRequestHeaders.Accept.ParseAdd("*/*");
        return c;
    }

    private static double ServerMs(HttpResponseMessage r)
    {
        if (r.Headers.TryGetValues("Server-Timing", out var values))
            foreach (var v in values)
                if (ServerTimingRx.Match(v) is { Success: true } m && double.TryParse(m.Groups[1].Value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var d))
                    return d;
        return 0;
    }

    private static string Id() => Random.Shared.NextInt64(1_000_000_000_000_000, 9_999_999_999_999_999).ToString();

    /// <summary>Latencia de ida y vuelta: pedido vacío, sin contar el tiempo que tarda el servidor en atender.</summary>
    private async Task<double> PingAsync(HttpClient c, string phase, CancellationToken ct)
    {
        var sw = Stopwatch.StartNew();
        using var r = await c.GetAsync($"{Base}/__down?bytes=0&measId={Id()}", HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
        await r.Content.ReadAsByteArrayAsync(ct).ConfigureAwait(false);
        sw.Stop();
        Interlocked.Add(ref _bytes, 600);
        if (!r.IsSuccessStatusCode)
        {
            Specs.Core.Log.Warn($"Speed test: latencia → HTTP {(int)r.StatusCode}");
            throw new SpeedTestBlockedException((int)r.StatusCode, phase);
        }
        return Math.Max(0.1, sw.Elapsed.TotalMilliseconds - ServerMs(r));
    }

    private static double Median(IReadOnlyList<double> v)
    {
        if (v.Count == 0) return 0;
        var s = v.OrderBy(x => x).ToArray();
        return s.Length % 2 == 1 ? s[s.Length / 2] : (s[s.Length / 2 - 1] + s[s.Length / 2]) / 2;
    }

    public async Task<SpeedTestResult> RunAsync(bool shortTest, IProgress<SpeedTestProgress> progress, CancellationToken ct)
    {
        _bytes = 0;
        using var a = NewClient();
        using var b = NewClient();
        using var probe = NewClient();   // otra conexión para medir la latencia mientras las otras dos están cargadas
        var result = new SpeedTestResult { Date = DateTime.Now, Short = shortTest };

        // --- servidor y proveedor (si no se pueden leer, la prueba sigue igual)
        progress.Report(new("Conectando con Cloudflare…", 0.01, 0, null, false));
        try
        {
            using var meta = await a.GetAsync(Base + "/meta", ct).ConfigureAwait(false);
            if (meta.IsSuccessStatusCode)
            {
                using var doc = JsonDocument.Parse(await meta.Content.ReadAsStringAsync(ct).ConfigureAwait(false));
                string Get(string k) => doc.RootElement.TryGetProperty(k, out var e) && e.ValueKind == JsonValueKind.String ? e.GetString() ?? "" : "";
                result.Server = string.Join(" · ", new[] { Get("city"), Get("colo") }.Where(x => x.Length > 0));
                result.Provider = Get("asOrganization");
            }
            if (result.Server.Length == 0)
            {
                using var tr = await a.GetAsync(Base + "/cdn-cgi/trace", ct).ConfigureAwait(false);
                if (tr.IsSuccessStatusCode && Regex.Match(await tr.Content.ReadAsStringAsync(ct).ConfigureAwait(false), @"^colo=(\w+)", RegexOptions.Multiline) is { Success: true } colo)
                    result.Server = colo.Groups[1].Value;
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception ex) { Specs.Core.Log.Warn($"Speed test servidor: {ex.Message}"); }

        // --- latencia y jitter en reposo
        await PingAsync(a, "latencia", ct).ConfigureAwait(false);       // abre las conexiones (TLS) antes de medir
        await PingAsync(b, "latencia", ct).ConfigureAwait(false);
        await PingAsync(probe, "latencia", ct).ConfigureAwait(false);
        var idle = new List<double>();
        int pings = shortTest ? 8 : 12;
        for (int i = 0; i < pings; i++)
        {
            idle.Add(await PingAsync(a, "latencia", ct).ConfigureAwait(false));
            progress.Report(new("Midiendo la latencia…", 0.02 + 0.08 * (i + 1) / pings, 0, Median(idle), false));
            await Task.Delay(60, ct).ConfigureAwait(false);
        }
        result.PingMs = Median(idle);
        result.JitterMs = idle.Count > 1 ? idle.Zip(idle.Skip(1), (x, y) => Math.Abs(x - y)).Average() : 0;

        // --- bajada y subida: dos conexiones, bloques de hasta 8 MB, tiempo y datos con tope
        double seconds = shortTest ? 5 : 9;
        var loadedDown = new List<double>();
        var (down, downCut) = await MeasureAsync(new[] { a, b }, probe, upload: false, seconds, shortTest ? 100_000_000 : 450_000_000,
            0.10, 0.45, loadedDown, progress, ct).ConfigureAwait(false);
        result.DownMbps = down;
        result.DownLoadedMs = Median(loadedDown);

        var loadedUp = new List<double>();
        var (up, upCut) = await MeasureAsync(new[] { a, b }, probe, upload: true, seconds, shortTest ? 50_000_000 : 220_000_000,
            0.55, 0.44, loadedUp, progress, ct).ConfigureAwait(false);
        result.UpMbps = up;
        result.UpLoadedMs = Median(loadedUp);
        result.Partial = downCut || upCut;
        result.DataMb = Interlocked.Read(ref _bytes) / 1e6;
        progress.Report(new("Listo", 1, 0, result.PingMs, false));
        return result;
    }

    /// <summary>
    /// Mide bajada o subida con dos conexiones durante unos segundos. Devuelve los Mbps (todo lo transferido después
    /// del primer segundo, cuando la conexión ya tomó velocidad) y si Cloudflare cortó la prueba antes de tiempo.
    /// </summary>
    private async Task<(double Mbps, bool Cut)> MeasureAsync(HttpClient[] clients, HttpClient probe, bool upload, double seconds, long maxBytes,
        double from, double span, List<double> loaded, IProgress<SpeedTestProgress> progress, CancellationToken ct)
    {
        string phaseText = upload ? "Midiendo la subida…" : "Midiendo la bajada…";
        string phaseName = upload ? "subida" : "bajada";
        long total = 0;
        int refused = 0;
        var sw = Stopwatch.StartNew();
        using var phaseCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var token = phaseCts.Token;

        async Task Worker(HttpClient c)
        {
            int chunk = 1_000_000;
            var buf = new byte[81920];
            try
            {
                while (!token.IsCancellationRequested)
                {
                    var t0 = sw.Elapsed;
                    HttpResponseMessage r;
                    if (upload)
                    {
                        var content = new UploadContent(chunk, n => { Interlocked.Add(ref total, n); Interlocked.Add(ref _bytes, n); });
                        r = await c.PostAsync($"{Base}/__up?bytes={chunk}&measId={Id()}", content, token).ConfigureAwait(false);
                    }
                    else r = await c.GetAsync($"{Base}/__down?bytes={chunk}&measId={Id()}", HttpCompletionOption.ResponseHeadersRead, token).ConfigureAwait(false);
                    using (r)
                    {
                        if (!r.IsSuccessStatusCode)
                        {
                            Specs.Core.Log.Warn($"Speed test: {phaseName} de {chunk} bytes → HTTP {(int)r.StatusCode}");
                            Interlocked.CompareExchange(ref refused, (int)r.StatusCode, 0);
                            phaseCts.Cancel();
                            return;
                        }
                        if (upload) await r.Content.ReadAsByteArrayAsync(token).ConfigureAwait(false);
                        else
                        {
                            await using var s = await r.Content.ReadAsStreamAsync(token).ConfigureAwait(false);
                            int n;
                            while ((n = await s.ReadAsync(buf, token).ConfigureAwait(false)) > 0)
                            { Interlocked.Add(ref total, n); Interlocked.Add(ref _bytes, n); }
                        }
                    }
                    // bloques más grandes si la conexión es rápida (hasta 8 MB: más grande, Cloudflare lo rechaza)
                    if ((sw.Elapsed - t0).TotalSeconds < 0.5) chunk = Math.Min(MaxChunk, chunk * 2);
                }
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested) { /* terminó el tiempo de la fase */ }
            catch (Exception) when (!ct.IsCancellationRequested && token.IsCancellationRequested) { /* conexión cortada al terminar la fase */ }
        }

        var workers = clients.Select(Worker).ToList();
        var loadTask = LoadedLatencyLoop(probe, loaded, token);
        long lastBytes = 0, rampBytes = -1;
        double lastT = 0, rampT = -1;
        try
        {
            while (workers.Any(w => !w.IsCompleted))
            {
                await Task.WhenAny(Task.WhenAll(workers), Task.Delay(200, ct)).ConfigureAwait(false);
                ct.ThrowIfCancellationRequested();
                double t = sw.Elapsed.TotalSeconds;
                long bytes = Interlocked.Read(ref total);
                if (t - lastT > 0.05)
                {
                    double mbps = (bytes - lastBytes) * 8 / (t - lastT) / 1e6;
                    progress.Report(new(phaseText, from + span * Math.Min(1, t / seconds), mbps, null, upload));
                    lastBytes = bytes; lastT = t;
                }
                if (rampT < 0 && t >= 1) { rampT = t; rampBytes = bytes; }
                if (t >= seconds || bytes >= maxBytes) phaseCts.Cancel();
            }
            await Task.WhenAll(workers).ConfigureAwait(false);
        }
        finally
        {
            // siempre se corta la fase (también si hubo un error), así la latencia con carga deja de medir
            phaseCts.Cancel();
            try { await loadTask.ConfigureAwait(false); } catch { /* si falló la fase, ese error es el que importa */ }
        }
        ct.ThrowIfCancellationRequested();

        double end = sw.Elapsed.TotalSeconds;
        long done = Interlocked.Read(ref total);
        bool cut = refused != 0;
        // Cloudflare la rechazó antes de poder medir algo útil
        if (cut && (end < 1 || done < 200_000)) throw new SpeedTestBlockedException(refused, phaseName);
        double result = rampT > 0 && end - rampT >= 0.5
            ? (done - rampBytes) * 8 / (end - rampT) / 1e6
            : done * 8 / Math.Max(0.001, end) / 1e6;
        return (result, cut);
    }

    /// <summary>Latencia por la tercera conexión cada 400 ms mientras las otras descargan o suben.</summary>
    private async Task LoadedLatencyLoop(HttpClient probe, List<double> into, CancellationToken ct)
    {
        try
        {
            await Task.Delay(300, ct).ConfigureAwait(false);
            while (!ct.IsCancellationRequested)
            {
                try { double ms = await PingAsync(probe, "latencia con carga", ct).ConfigureAwait(false); lock (into) into.Add(ms); }
                catch (OperationCanceledException) { break; }
                catch (ObjectDisposedException) { break; }
                catch { /* un pedido perdido o rechazado no invalida la prueba */ }
                await Task.Delay(400, ct).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) { /* terminó la fase */ }
    }

    /// <summary>Cuerpo de subida que se genera de a pedazos (no ocupa memoria) e informa cada pedazo enviado.</summary>
    private sealed class UploadContent : HttpContent
    {
        private static readonly byte[] Block = MakeBlock();
        private readonly int _size;
        private readonly Action<long> _sent;
        public UploadContent(int size, Action<long> sent)
        {
            _size = size; _sent = sent;
            Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/octet-stream");
        }
        private static byte[] MakeBlock() { var b = new byte[65536]; new Random(42).NextBytes(b); return b; }

        protected override async Task SerializeToStreamAsync(Stream stream, TransportContext? context, CancellationToken ct)
        {
            long sent = 0;
            while (sent < _size)
            {
                int n = (int)Math.Min(Block.Length, _size - sent);
                await stream.WriteAsync(Block.AsMemory(0, n), ct).ConfigureAwait(false);
                sent += n;
                _sent(n);
            }
        }
        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context) => SerializeToStreamAsync(stream, context, CancellationToken.None);
        protected override bool TryComputeLength(out long length) { length = _size; return true; }
    }

    // ------------------------------------------------------------ conexión que se usa (Wi-Fi o cable)

    /// <summary>La placa de red que sale a internet (la que tiene puerta de enlace y más tráfico), con datos de Wi-Fi.</summary>
    public static LinkInfo? CurrentLink()
    {
        try
        {
            var nic = NetworkInterface.GetAllNetworkInterfaces()
                .Where(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback &&
                            n.GetIPProperties().GatewayAddresses.Any(g => g.Address.ToString() is not "0.0.0.0" and not "::"))
                .OrderByDescending(n => { try { var s = n.GetIPv4Statistics(); return s.BytesReceived + s.BytesSent; } catch { return 0; } })
                .FirstOrDefault();
            if (nic is null) return null;
            bool wifi = nic.NetworkInterfaceType == NetworkInterfaceType.Wireless80211;
            double link = nic.Speed > 0 ? nic.Speed / 1e6 : 0;
            if (!wifi) return new LinkInfo(false, nic.Description, link, null, "", link > 0 ? Specs.Core.L.F("Cable · enlace de {0:N0} Mbps", link) : Specs.Core.L.T("Cable"));
            var (signal, band) = WifiDetails();
            var parts = new List<string> { band.Length > 0 ? $"Wi-Fi {band}" : "Wi-Fi" };
            if (signal is { } sg) parts.Add(Specs.Core.L.F("señal {0} %", sg));
            if (link > 0) parts.Add(Specs.Core.L.F("enlace de {0:N0} Mbps", link));
            return new LinkInfo(true, nic.Description, link, signal, band, string.Join(" · ", parts));
        }
        catch (Exception ex) { Specs.Core.Log.Warn($"Speed test link: {ex.Message}"); return null; }
    }

    private static (int? Signal, string Band) WifiDetails()
    {
        try
        {
            using var p = new Process
            {
                StartInfo = new ProcessStartInfo(System.IO.Path.Combine(Environment.SystemDirectory, "netsh.exe"), "wlan show interfaces")
                { RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true },
            };
            p.Start();
            string text = p.StandardOutput.ReadToEnd();
            p.WaitForExit(3000);
            int? signal = Regex.Match(text, @"(?:Signal|Señal|Sinal)\s*:\s*(\d+)\s*%") is { Success: true } m ? int.Parse(m.Groups[1].Value) : null;
            string band = "";
            if (Regex.Match(text, @"(?:Band|Banda)\s*:\s*([\d.,]+\s*GHz)", RegexOptions.IgnoreCase) is { Success: true } b) band = b.Groups[1].Value.Replace(',', '.');
            else if (Regex.Match(text, @"(?:Channel|Canal)\s*:\s*(\d+)") is { Success: true } ch && int.TryParse(ch.Groups[1].Value, out var c))
                band = c <= 14 ? "2.4 GHz" : "5 GHz";
            return (signal, band);
        }
        catch (Exception ex) { Log.Once("Speed test: Wi-Fi details", ex); return (null, ""); }
    }

    // ------------------------------------------------------------ conexión de uso medido (datos del celular, etc.)
    [ComImport, Guid("DCB00008-570F-4A9B-8D69-199FDBA5723B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface INetworkCostManager
    {
        void GetCost(out uint cost, IntPtr destIPAddr);
    }

    [ComImport, Guid("DCB00C01-570F-4A9B-8D69-199FDBA5723B")]
    private class NetworkListManager { }

    /// <summary>true si Windows marca la conexión como de uso medido o con límite de datos (null = no se pudo saber).</summary>
    public static bool? IsMetered()
    {
        try
        {
            var mgr = (INetworkCostManager)new NetworkListManager();
            mgr.GetCost(out uint cost, IntPtr.Zero);
            Marshal.ReleaseComObject(mgr);
            const uint Fixed = 0x2, Variable = 0x4, OverLimit = 0x10000, Roaming = 0x40000, Approaching = 0x80000;
            return (cost & (Fixed | Variable | OverLimit | Roaming | Approaching)) != 0;
        }
        catch { return null; }
    }
}

/// <summary>Historial de pruebas de velocidad (%APPDATA%\SPECS\speedtest.json, últimas 200).</summary>
public static class SpeedTestHistory
{
    private static readonly string FilePath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SPECS", "speedtest.json");
    private static List<SpeedTestResult>? _items;

    public static List<SpeedTestResult> Items
    {
        get
        {
            if (_items is not null) return _items;
            try { _items = File.Exists(FilePath) ? JsonSerializer.Deserialize<List<SpeedTestResult>>(File.ReadAllText(FilePath)) ?? new() : new(); }
            catch (Exception ex) { Specs.Core.Log.Warn($"Speed history load: {ex.Message}"); _items = new(); }
            return _items;
        }
    }

    public static void Add(SpeedTestResult r)
    {
        Items.Add(r);
        if (Items.Count > 200) Items.RemoveRange(0, Items.Count - 200);
        Save();
    }

    public static void Clear() { Items.Clear(); Save(); }

    private static void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(Items, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception ex) { Specs.Core.Log.Warn($"Speed history save: {ex.Message}"); }
    }
}
