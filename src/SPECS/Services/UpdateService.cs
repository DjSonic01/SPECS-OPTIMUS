using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Windows;
using System.Windows.Threading;
using Specs.Core;
using Specs.Views;

namespace Specs.Services;

public enum UpdateState { Idle, Checking, UpToDate, Available, Downloading, Ready, Installing, Failed }

/// <summary>
/// Actualización desde el programa: consulta la última versión publicada en GitHub («Releases»), baja el instalador,
/// comprueba su huella SHA-256 y lo abre. Una sola operación a la vez; usar desde el hilo de la interfaz.
/// </summary>
public sealed class UpdateService : ObservableObject
{
    private const string FolderPrefix = "SPECS-OPTIMUS-actualizacion-";
    private const int Cancelled = 1223;   // ERROR_CANCELLED: el usuario no dio el permiso de administrador

#if PRUEBAS
    /// <summary>Servidor de prueba en esta misma PC (SPECS_ACTUALIZAR_API), o null.</summary>
    private static readonly string? TestBase =
        Uri.TryCreate(Environment.GetEnvironmentVariable("SPECS_ACTUALIZAR_API"), UriKind.Absolute, out var u) && u.Scheme == "http" && u.Host == "127.0.0.1"
            ? u.ToString().TrimEnd('/') : null;
    private static readonly bool DryRun = Environment.GetEnvironmentVariable("SPECS_ACTUALIZAR_PRUEBA") == "1";
    /// <summary>SPECS_ACTUALIZAR_SINADMIN=1: el automático se porta como sin permisos de administrador.</summary>
    private static bool Admin => Environment.GetEnvironmentVariable("SPECS_ACTUALIZAR_SINADMIN") != "1" && CleanupService.IsAdmin();
    private static string ApiUrl => $"{TestBase ?? "https://api.github.com"}/repos/{UpdateRules.Repo}/releases/latest";
    private static UpdateInfo? Read(string json)
        => TestBase is null ? UpdateRules.Parse(json) : UpdateRules.Parse(json, $"{TestBase}/{UpdateRules.Repo}/releases/download/");
#else
    private const bool DryRun = false;
    private static bool Admin => CleanupService.IsAdmin();
    private const string ApiUrl = "https://api.github.com/repos/" + UpdateRules.Repo + "/releases/latest";
    private static UpdateInfo? Read(string json) => UpdateRules.Parse(json);
#endif

    public static UpdateService Instance { get; } = new();
    public static Version Current => System.Reflection.Assembly.GetExecutingAssembly().GetName().Version ?? new Version(0, 0, 0);

    private UpdateState _state = UpdateState.Idle;
    private string _message = "";
    private double _progress;
    private UpdateInfo? _info;
    private Task<bool>? _check;
    private bool _manual, _reacting;
    private CancellationTokenSource? _download;
    /// <summary>El instalador comprobado, abierto sin permitir cambios hasta que arranca.</summary>
    private FileStream? _held;
    private string _heldSha = "";

    /// <summary>Versión cuyo aviso ya salió en esta sesión: la ventana y el globo junto al reloj.</summary>
    private string _noticeShown = "", _ballooned = "";
    private DispatcherTimer? _waiting;
    private bool _started;

    private UpdateService()
    {
        if (AppSettings.Current.UpdateLastCheck != default)
            _message = L.F("Última comprobación: {0:dd/MM/yyyy HH:mm}.", AppSettings.Current.UpdateLastCheck);
    }

    /// <summary>Tarea en curso que no conviene cortar (la informa la ventana principal).</summary>
    public Func<string?>? Work { get; set; }

    // ---------------- estado para las pantallas ----------------

    public UpdateState State => _state;
    public string Message => _message;
    public UpdateInfo? Info => _info;
    public double Progress { get => _progress; private set => Set(ref _progress, value); }
    public bool IsDownloading => _state == UpdateState.Downloading;
    public bool IsBusy => _state is UpdateState.Checking or UpdateState.Downloading or UpdateState.Installing;
    public bool HasInfo => _info is not null;
    public bool CanUpdate => _info is not null && !IsBusy;
    public bool CanInstallHere => _info is { AssetUrl.Length: > 0 };
    public string UpdateButtonText => L.T(_info is null || CanInstallHere ? "Actualizar ahora" : "Abrir la página");
    public string InstalledText => L.F("Versión instalada: {0}.{1}.{2}", Current.Major, Current.Minor, Math.Max(0, Current.Build));

    private Version? Newer
        => _info?.Version ?? (Version.TryParse(AppSettings.Current.UpdateSeen, out var v) && UpdateRules.IsNewer(Current, v) ? v : null);
    /// <summary>Hay una versión nueva que no se pidió omitir.</summary>
    public bool HasNotice => Newer is { } v && UpdateRules.Text(v) != AppSettings.Current.UpdateSkipped;
    public string NoticeText => Newer is { } v ? L.F("Hay una versión nueva: {0}", UpdateRules.Text(v)) : "";
    /// <summary>La versión que se anuncia, aunque solo se la conozca de una consulta anterior; "" si no hay.</summary>
    public string NoticeVersion => HasNotice ? UpdateRules.Text(Newer!) : "";

    public UpdateMode Mode
    {
        get => UpdateRules.ModeFrom(AppSettings.Current.UpdateModeName, AppSettings.Current.UpdateAuto);
        set
        {
            AppSettings.Current.UpdateModeName = value.ToString();
            AppSettings.Current.Save();
            OnPropertyChanged();
        }
    }

    private void Show(UpdateState state, string message)
    {
        _state = state;
        _message = message;
        OnPropertyChanged(string.Empty);   // todo lo que se muestra depende del estado
    }

    // ---------------- consulta ----------------

    /// <summary>manual: la pidió el usuario; siempre consulta y siempre dice qué pasó. true si GitHub contestó.</summary>
    public Task<bool> CheckAsync(bool manual)
    {
        if (_check is not null) { _manual |= manual; return _check; }
        if (IsBusy) return Task.FromResult(false);
        _manual = manual;
        var task = CheckCoreAsync();
        if (!task.IsCompleted) _check = task;
        return task;
    }

    private async Task<bool> CheckCoreAsync()
    {
        var (before, text) = (_state, _message);
        Show(UpdateState.Checking, L.T("Buscando…"));
        try
        {
            using var http = Client(TimeSpan.FromSeconds(15));
            http.MaxResponseContentBufferSize = 2 << 20;
            http.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
            using var response = await http.GetAsync(ApiUrl);
            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                Checked();
                Forget();
                Show(UpdateState.Idle, _manual ? L.T("Todavía no hay versiones publicadas.") : "");
                return true;
            }
            response.EnsureSuccessStatusCode();
            var info = Read(await response.Content.ReadAsStringAsync());
            Checked();
            if (info is null || !UpdateRules.IsNewer(Current, info.Version))
            {
                Forget();
                Show(UpdateState.UpToDate, L.F("Tenés la última versión. Comprobado el {0:dd/MM/yyyy HH:mm}.", DateTime.Now));
                return true;
            }
            bool ready = _held is not null && _heldSha == info.Sha256;
            if (!ready) Release();
            _info = info;
            AppSettings.Current.UpdateSeen = UpdateRules.Text(info.Version);
            AppSettings.Current.Save();
            var found = L.F("Hay una versión nueva: {0}", UpdateRules.Text(info.Version));
            if (info.AssetUrl.Length == 0) found += ". " + L.T("Esta versión no se puede instalar desde el programa: abrí la página de descargas.");
            Show(ready ? UpdateState.Ready : UpdateState.Available, found);
            Log.Info($"Update check: {info.Tag}.");
            return true;
        }
        catch (Exception ex)
        {
            Log.Warn($"Update check: {ex.Message}");
            if (!_manual) Show(before, text);
            else Show(UpdateState.Failed, ex switch
            {
                HttpRequestException { StatusCode: HttpStatusCode.Forbidden or HttpStatusCode.TooManyRequests }
                    => L.T("GitHub no atiende más consultas por ahora. Probá de nuevo más tarde."),
                HttpRequestException { StatusCode: { } code } => L.F("No se pudo comprobar: GitHub respondió con el error {0}.", (int)code),
                HttpRequestException or OperationCanceledException => L.T("No se pudo comprobar: revisá la conexión a internet."),
                FormatException => L.T("No se pudo comprobar: la respuesta de GitHub no se entendió."),
                _ => L.F("No se pudo comprobar: {0}", ex.Message),
            });
            return false;
        }
        finally { _check = null; }
    }

    private static HttpClient Client(TimeSpan timeout)
    {
        var http = new HttpClient { Timeout = timeout };
        http.DefaultRequestHeaders.UserAgent.ParseAdd($"SPECS-OPTIMUS/{AppInfo.Version}");
        return http;
    }

    private static void Checked()
    {
        AppSettings.Current.UpdateLastCheck = DateTime.Now;
        AppSettings.Current.Save();
    }

    private void Forget()
    {
        Release();
        _info = null;
        AppSettings.Current.UpdateSeen = "";
        AppSettings.Current.Save();
    }

    // ---------------- descarga ----------------

    public void Cancel()
    {
        if (Mode == UpdateMode.Auto) Wait(TimeSpan.FromDays(1));   // que no la vuelva a bajar sola en una hora
        _download?.Cancel();
    }

    public async Task DownloadAsync()
    {
        if (IsBusy || _info is not { AssetUrl.Length: > 0 } info) return;
        if (_held is not null && _heldSha == info.Sha256) { Show(UpdateState.Ready, Ready); return; }
        Release();
        using var cancel = _download = new CancellationTokenSource();
        using var stall = CancellationTokenSource.CreateLinkedTokenSource(cancel.Token);
        string path = "";
        Progress = 0;
        Show(UpdateState.Downloading, L.T("Descargando…"));
        try
        {
            CleanDownloads();
            var folder = NewFolder();
            path = Path.Combine(folder, info.AssetUrl[(info.AssetUrl.LastIndexOf('/') + 1)..]);
            using var http = Client(Timeout.InfiniteTimeSpan);
            stall.CancelAfter(TimeSpan.FromSeconds(60));   // sin datos durante un minuto, se corta
            using var response = await http.GetAsync(info.AssetUrl, HttpCompletionOption.ResponseHeadersRead, stall.Token);
            response.EnsureSuccessStatusCode();
            using (var source = await response.Content.ReadAsStreamAsync(stall.Token))
            using (var target = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                var buffer = new byte[1 << 17];
                long total = 0;
                int read;
                while ((read = await source.ReadAsync(buffer, stall.Token)) > 0)
                {
                    stall.CancelAfter(TimeSpan.FromSeconds(60));
                    if ((total += read) > info.Size) throw new InvalidDataException("size");
                    await target.WriteAsync(buffer.AsMemory(0, read), stall.Token);
                    Progress = total * 100.0 / info.Size;
                }
            }
            stall.CancelAfter(Timeout.InfiniteTimeSpan);
            // Se abre sin permitir cambios y se calcula la huella sobre ese mismo identificador, que queda abierto.
            var held = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            _held = held;
            var hash = await Task.Run(() => Convert.ToHexString(SHA256.HashData(held)).ToLowerInvariant());
            cancel.Token.ThrowIfCancellationRequested();
            if (hash != info.Sha256) throw new InvalidDataException("sha256");
            _heldSha = hash;
            Log.Info($"Update downloaded and verified: {info.Tag}.");
            Show(UpdateState.Ready, Ready);
        }
        catch (Exception ex)
        {
            Release();
            Delete(path);
            if (cancel.IsCancellationRequested) Show(UpdateState.Available, L.T("Se canceló la descarga."));
            else
            {
                Log.Warn($"Update download: {ex.Message}");
                Show(UpdateState.Failed, ex switch
                {
                    InvalidDataException => L.T("El archivo descargado no coincide con el publicado. Se borró."),
                    HttpRequestException or OperationCanceledException => L.T("No se pudo descargar la versión nueva: revisá la conexión y probá de nuevo."),
                    _ => L.F("No se pudo descargar la versión nueva: {0}", ex.Message),
                });
            }
        }
        finally { _download = null; }
    }

    private static string Ready => L.T("La descarga terminó y se comprobó: lista para instalar.");

    private static string LocalRoot
        => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SPECS", "actualizaciones");

    /// <summary>Carpeta nueva con nombre al azar; si el programa es administrador, solo un administrador puede escribirla.</summary>
    private static string NewFolder()
        => CleanupService.IsAdmin() ? SharedSync.NewAdminFolder(FolderPrefix)
            : Directory.CreateDirectory(Path.Combine(LocalRoot, Guid.NewGuid().ToString("N"))).FullName;

    /// <summary>
    /// Borra los restos de descargas anteriores: como administrador, los de su carpeta compartida; si no, los de la del
    /// usuario. Solo instaladores y carpetas vacías, sin seguir enlaces.
    /// </summary>
    private static void CleanDownloads()
    {
        static bool IsLink(string path) => File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint);
        try
        {
            string[] folders;
            if (CleanupService.IsAdmin())
                folders = Directory.GetDirectories(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), FolderPrefix + "*");
            else
            {
                if (!Directory.Exists(LocalRoot) || IsLink(LocalRoot) || IsLink(Path.GetDirectoryName(LocalRoot)!)) return;
                folders = Directory.GetDirectories(LocalRoot);
            }
            foreach (var folder in folders)
            {
                try
                {
                    if (IsLink(folder)) continue;
                    foreach (var file in Directory.GetFiles(folder))
                        if (UpdateRules.IsAssetName(Path.GetFileName(file))) File.Delete(file);
                    Directory.Delete(folder);
                }
                catch (Exception ex) { Log.Info($"Update cleanup: {ex.Message}"); }   // todavía en uso: la próxima vez
            }
        }
        catch (Exception ex) { Log.Info($"Update cleanup: {ex.Message}"); }
    }

    private static void Delete(string path)
    {
        if (path.Length == 0) return;
        try { File.Delete(path); Directory.Delete(Path.GetDirectoryName(path)!); }
        catch (Exception ex) { Log.Info($"Update delete: {ex.Message}"); }
    }

    private void Release()
    {
        _held?.Dispose();
        _held = null;
        _heldSha = "";
    }

    // ---------------- instalación ----------------

    /// <summary>Botón «Actualizar ahora»: baja si hace falta e instala.</summary>
    public async Task UpdateNowAsync()
    {
        if (_check is not null) await _check;
        if (_info is null) await CheckAsync(manual: true);
        if (_info is null) return;
        if (!CanInstallHere) { OpenPage(); return; }
        if (_state != UpdateState.Ready) await DownloadAsync();
        if (_state == UpdateState.Ready) Install(auto: false);
    }

    private void Install(bool auto)
    {
        if (_state != UpdateState.Ready || _held is null || _info is null) return;
        var reason = UpdateRules.Gate(ReadGate(), auto);
        if (reason is not null)
        {
            Log.Info($"Update postponed: {reason}");
            if (!auto) Show(UpdateState.Ready, L.T(reason));
            return;
        }
        // La ruta con la que se abrió pudo pasar por un enlace que después se cambia: se usa la del archivo retenido.
        if (RealPath(_held) is not { } path || Path.GetDirectoryName(path) is not { } folder)
        {
            Release();
            Show(UpdateState.Failed, L.T("No se pudo comprobar dónde quedó la descarga. No se instaló."));
            Log.Warn($"Update: GetFinalPathNameByHandle {Marshal.GetLastWin32Error()}");
            return;
        }
        bool admin = CleanupService.IsAdmin();
        var arguments = "/S /ACTUALIZAR" + (admin ? " /ELEVADO" : "");
        try
        {
            // Nada más en la carpeta: un archivo dejado al lado podría cargarse junto con el instalador.
            if (Directory.GetFileSystemEntries(folder).Length != 1)
            {
                Release();
                Show(UpdateState.Failed, L.T("Hay archivos extraños junto a la descarga. No se instaló."));
                Log.Warn("Update: unexpected files next to the installer.");
                return;
            }
            if (DryRun)
            {
                Log.Info($"PRUEBA: actualizar: \"{path}\" {arguments}");
                Show(UpdateState.Ready, "PRUEBA: se registró el comando, no se abrió el instalador.");
                return;
            }
            Show(UpdateState.Installing, L.T("Abriendo el instalador…"));
            var start = new ProcessStartInfo(path, arguments) { UseShellExecute = true, WorkingDirectory = Environment.SystemDirectory };
            if (!admin) start.Verb = "runas";
            using var process = Process.Start(start) ?? throw new InvalidOperationException("Process.Start");
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == Cancelled)
        {
            if (auto) Wait(TimeSpan.FromDays(1));
            Show(UpdateState.Ready, L.F("Se canceló. Seguís con la versión {0}.", AppInfo.Version));
            return;
        }
        catch (Exception ex)
        {
            Log.Error("Update install", ex);
            AppSettings.Current.UpdateFailed = UpdateRules.Text(_info.Version);
            AppSettings.Current.Save();
            // El mensaje de Process.Start trae rutas largas: alcanza con lo que dice Windows.
            Show(UpdateState.Ready, L.F("No se pudo abrir el instalador: {0}", ex is Win32Exception w ? new Win32Exception(w.NativeErrorCode).Message : ex.Message));
            return;
        }
        // Desde acá el instalador ya está en marcha: recién ahora se cierra el programa.
        Log.Info($"Update: installer started for {_info.Tag}.");
        AppSettings.Current.UpdatePending = UpdateRules.Text(_info.Version);
        AppSettings.Current.UpdateReopenHidden = Application.Current.MainWindow is not { IsVisible: true, WindowState: not WindowState.Minimized };
        AppSettings.Current.SaveNow();
        Exit();
    }

    private static string? RealPath(FileStream file)
    {
        var name = new char[2048];
        int length = GetFinalPathNameByHandle(file.SafeFileHandle, name, name.Length, 0 /* ruta normalizada con letra de unidad */);
        return length > 0 && length < name.Length ? UpdateRules.PlainPath(new string(name, 0, length)) : null;
    }

    private static void Wait(TimeSpan time)
    {
        AppSettings.Current.UpdateAutoWaitUntil = DateTime.Now + time;
        AppSettings.Current.Save();
    }

    /// <summary>true cuando el programa se cierra para que el instalador lo reemplace.</summary>
    public static bool Closing { get; private set; }

    private static void Exit()
    {
        Closing = true;
        new Thread(() =>
        {
            Thread.Sleep(10000);
            Log.Warn("Update: el cierre tardó demasiado; se fuerza.");
            try { Process.GetCurrentProcess().Kill(); } catch { /* ya se está cerrando */ }
        }) { IsBackground = true }.Start();
        if (App.Tray is { } tray) tray.Exit(); else Application.Current.Shutdown();
    }

    private GateState ReadGate()
    {
        var now = DateTime.Now;
        var plans = PowerStore.Default.Load()?.Plans.Where(p => p.Enabled).ToList() ?? new();
        // Cuenta cuándo se abre el aviso, no cuándo se apaga.
        var next = plans.Select(p => PowerRules.LaunchTime(p, now)).Where(at => at is not null).Min();
        var input = new LastInput { Size = (uint)Marshal.SizeOf<LastInput>() };
        return new GateState
        {
            SafeMode = SafeMode.Active,
            WarningOpen = PowerFlow.AnyOpen,
            NextPlan = next - now,
            ConditionalPlan = plans.Any(p => p.When == PowerWhen.Conditions),
            OtherProcess = OtherCopyRunning(),
            Busy = Work?.Invoke(),
            KeepAwake = KeepAwakeService.Instance.Active,
            Idle = GetLastInputInfo(ref input) ? TimeSpan.FromMilliseconds(unchecked((uint)Environment.TickCount - input.Time)) : TimeSpan.Zero,
        };
    }

    /// <summary>Otro proceso del mismo ejecutable (un aviso de apagado, otra sesión). Si no se puede saber, se cuenta.</summary>
    private static bool OtherCopyRunning()
    {
        using var me = Process.GetCurrentProcess();
        bool found = false;
        foreach (var p in Process.GetProcessesByName(me.ProcessName))
        {
            using (p)
            {
                if (p.Id == me.Id) continue;
                // Sirve también para un proceso elevado visto desde uno que no lo es.
                var handle = OpenProcess(0x1000 /* consulta limitada */, false, p.Id);
                if (handle == IntPtr.Zero) { found = true; continue; }
                var name = new char[1024];
                int length = name.Length;
                found |= !QueryFullProcessImageName(handle, 0, name, ref length)
                         || string.Equals(new string(name, 0, length), Environment.ProcessPath, StringComparison.OrdinalIgnoreCase);
                CloseHandle(handle);
            }
        }
        return found;
    }

    // ---------------- avisos ----------------

    public void Later()
    {
        AppSettings.Current.UpdateRemindFrom = DateTime.Now.AddDays(1);
        AppSettings.Current.Save();
        _noticeShown = _ballooned = "";   // pasado el día se vuelve a avisar, aunque el programa siga abierto
        UpdateNoticeWindow.Dismiss();
    }

    /// <summary>Ya se está viendo la versión nueva: en esta sesión no hace falta el aviso.</summary>
    public void Seen()
    {
        _noticeShown = _ballooned = NoticeVersion;
        UpdateNoticeWindow.Dismiss();
    }

    public void Skip()
    {
        if (Newer is not { } v) return;
        AppSettings.Current.UpdateSkipped = UpdateRules.Text(v);
        AppSettings.Current.Save();
        OnPropertyChanged(string.Empty);
    }

    public void OpenPage() => Links.Open(_info?.PageUrl ?? UpdateRules.ReleasesUrl);

    /// <summary>Consulta al abrir; después mira cada media hora si toca.</summary>
    public void Start()
    {
        Task.Run(CleanDownloads);
        var timer = new DispatcherTimer { Interval = UpdateRules.FirstCheck };
        bool opening = true;
        timer.Tick += async (_, _) =>
        {
            timer.Interval = UpdateRules.LookEvery;
            bool first = opening;
            opening = false;
            try { await TickAsync(first); }
            catch (Exception ex) { Log.Error("Updates", ex); }
        };
        timer.Start();
        // Con la ventana escondida el aviso espera a que se la vuelva a abrir.
        if (Application.Current.MainWindow is { } window)
        {
            window.IsVisibleChanged += (_, _) => NoticeSoon();
            window.StateChanged += (_, _) => NoticeSoon();
        }
    }

    private void NoticeSoon() => Application.Current?.Dispatcher.BeginInvoke(Notice, DispatcherPriority.Background);

    private async Task TickAsync(bool opening)
    {
        var mode = Mode;
        if (mode == UpdateMode.Off || _reacting) return;
        _reacting = true;
        try
        {
            bool fresh = UpdateRules.ShouldCheck(mode, AppSettings.Current.UpdateLastCheck, DateTime.Now, opening) && await CheckAsync(manual: false);
            if (_info is { } info)
            {
                // El automático que instala reintenta en cada vuelta; el que descarga, solo cuando consulta.
                var how = UpdateRules.Effective(mode, Admin, info.Version, AppSettings.Current.UpdateFailed);
                if (fresh || how == UpdateMode.Auto) await ReactAsync(mode, how);
            }
        }
        finally
        {
            _reacting = false;
            _started = true;
        }
        Notice();
    }

    private async Task ReactAsync(UpdateMode chosen, UpdateMode mode)
    {
        if (_info is not { } info || _state is not (UpdateState.Available or UpdateState.Ready)) return;
        var s = AppSettings.Current;
        if (!UpdateRules.ShouldOffer(info, s.UpdateSkipped, s.UpdateRemindFrom, DateTime.Now)) return;
        if (mode == UpdateMode.Notify || !CanInstallHere) return;   // alcanza con el aviso
        if (mode == UpdateMode.Auto && s.UpdateAutoWaitUntil > DateTime.Now && s.UpdateAutoWaitUntil - DateTime.Now <= TimeSpan.FromDays(1)) return;
        await DownloadAsync();
        if (_state != UpdateState.Ready) return;   // si falló, se vuelve a intentar recién con la próxima consulta
        if (Mode != chosen) return;   // se cambió de modo mientras bajaba
        if (mode == UpdateMode.Auto) Install(auto: true);
    }

    /// <summary>Muestra, posterga o descarta el aviso de versión nueva según <see cref="UpdateRules.NoticeAction"/>.</summary>
    private void Notice()
    {
        if (!_started || _reacting || Closing) return;
        _waiting?.Stop();
        if (Newer is not { } version) return;
        var s = AppSettings.Current;
        bool hidden = Application.Current.MainWindow is not { IsVisible: true, WindowState: not WindowState.Minimized };
        var step = UpdateRules.NoticeAction(new NoticeState
        {
            Mode = UpdateRules.Effective(Mode, Admin, version, s.UpdateFailed),
            CanInstall = _info is null || CanInstallHere,
            Version = version,
            Skipped = s.UpdateSkipped,
            RemindFrom = s.UpdateRemindFrom,
            Now = DateTime.Now,
            Shown = _noticeShown,
            WindowHidden = hidden,
            // La bienvenida también se deja terminar.
            FullScreen = NoticeWindow.GameInFullScreen() || WelcomeWindow.IsShowing,
        });
        var text = UpdateRules.Text(version);
        switch (step)
        {
            case NoticeStep.Wait:
                _waiting ??= NewWaitTimer();
                _waiting.Start();
                break;
            case NoticeStep.Tray:
                if (_ballooned == text) return;
                _ballooned = text;
                if (!Bell(text, quiet: false)) NoticeService.Instance.Toast(BellTitle, BellText(text), NoticeKind.Update, UpdateWindow.Open);
                break;
            case NoticeStep.Window:
                Bell(text, quiet: true);
                _noticeShown = _ballooned = text;
                UpdateNoticeWindow.Present();
                break;
        }
    }

    private DispatcherTimer NewWaitTimer()
    {
        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(15) };
        timer.Tick += (_, _) => Notice();
        return timer;
    }

    private const string BellTitle = "Hay una versión nueva de SPECS OPTIMUS";
    private string BellText(string version)
        => _state == UpdateState.Ready ? L.F("{0} está descargada y lista para instalar. Hacé clic acá.", version)
            : L.F("{0} está disponible. Hacé clic acá para ver las novedades.", version);

    /// <summary>Anota la versión en la campana, una sola vez. false si ya estaba anotada.</summary>
    private bool Bell(string version, bool quiet)
    {
        if (AppSettings.Current.UpdateBellVersion == version) return false;
        AppSettings.Current.UpdateBellVersion = version;
        AppSettings.Current.Save();
        NoticeService.Instance.Post(BellTitle, BellText(version), NoticeKind.Update, UpdateWindow.Open, quiet);
        return true;
    }

    /// <summary>Al arrancar: si se había mandado a instalar una versión, se informa cómo terminó.</summary>
    public void ResolveAfterUpdate(int code, bool hidden)
    {
        var pending = AppSettings.Current.UpdatePending;
        if (pending.Length == 0) return;
        AppSettings.Current.UpdatePending = "";
        AppSettings.Current.UpdateReopenHidden = false;
        AppSettings.Current.Save();
        if (!Version.TryParse(pending, out var wanted)) return;
        string title, detail = "";
        if (!UpdateRules.IsNewer(Current, wanted))
        {
            AppSettings.Current.UpdateSeen = AppSettings.Current.UpdateFailed = "";
            AppSettings.Current.Save();
            title = L.F("SPECS OPTIMUS se actualizó a la {0}", AppInfo.Version);
            Show(UpdateState.UpToDate, title);
        }
        else
        {
            AppSettings.Current.UpdateFailed = UpdateRules.Text(wanted);   // que el automático no la repita
            AppSettings.Current.Save();
            title = L.F("No se pudo instalar la {0}; seguís con la {1}", UpdateRules.Text(wanted), AppInfo.Version);
            detail = code switch
            {
                2 => L.T("No se pudieron copiar los archivos."),
                3 => L.T("Había archivos en uso."),
                _ => "",
            };
            Show(UpdateState.Failed, detail.Length > 0 ? title + ". " + detail : title);
        }
        Log.Info($"Update result (code {code}): {title}");
        var page = UpdateRules.IsNewer(Current, wanted) ? UpdateRules.ReleasesUrl : UpdateRules.TagPage(wanted);
        void Result() => UpdateWindow.ShowResult(title, detail, page);
        if (!hidden) Application.Current.Dispatcher.BeginInvoke(Result, DispatcherPriority.Background);
        else if (App.Tray is { HasIcon: true } tray) tray.Notify(title, detail.Length > 0 ? detail : "Hacé clic para ver las novedades.", Result);
        else if (Application.Current.MainWindow is { } window)
        {
            // Sin bandeja quedó minimizado: el resultado se muestra cuando se lo abra.
            void Shown(object? sender, EventArgs e)
            {
                if (window.WindowState == WindowState.Minimized) return;
                window.StateChanged -= Shown;
                Result();
            }
            window.StateChanged += Shown;
        }
    }

    [StructLayout(LayoutKind.Sequential)] private struct LastInput { public uint Size, Time; }
    [DllImport("user32.dll")] private static extern bool GetLastInputInfo(ref LastInput info);
    [DllImport("kernel32.dll")] private static extern IntPtr OpenProcess(int access, bool inherit, int pid);
    [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr handle);
    [DllImport("kernel32.dll", EntryPoint = "GetFinalPathNameByHandleW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern int GetFinalPathNameByHandle(Microsoft.Win32.SafeHandles.SafeFileHandle file, [Out] char[] path, int size, int flags);
    [DllImport("kernel32.dll", EntryPoint = "QueryFullProcessImageNameW", CharSet = CharSet.Unicode)]
    private static extern bool QueryFullProcessImageName(IntPtr process, int flags, [Out] char[] name, ref int size);
}
