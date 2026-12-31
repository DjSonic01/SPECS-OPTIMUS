using System.Collections.ObjectModel;
using Specs.Core;
using Specs.Services;

namespace Specs.ViewModels;

/// <summary>Un renglón de la tabla de consumo.</summary>
public sealed class SkinCostRow
{
    public SkinCostRow(SkinCost cost) => Cost = cost;

    public SkinCost Cost { get; }
    public string Name => L.T(Cost.Skin);
    public string Cpu => $"{Cost.Cpu:0.0} %";
    public string Gpu => Cost.Gpu is { } g ? $"{g:0.0} %" : "n/d";
    public string Word => L.T(SkinCostRules.Word(Cost.Level));
    public string UseName => L.F("Usar esta: {0}", Name);
    public override string ToString() => $"{Name}: {Word}";
}

/// <summary>«¿Cuánto gasta cada skin?»: recorre las animadas, las mide y deja puesta la que estaba.</summary>
public sealed class SkinCostViewModel : ObservableObject
{
    private readonly SettingsViewModel _settings;
    private CancellationTokenSource? _cts;
    private PickItem _scope;
    private bool _running;
    private string _status = "", _gpuNote = "";
    private int _done, _total = 1;

    public SkinCostViewModel(SettingsViewModel settings)
    {
        _settings = settings;
        var keys = new[] { SkinRules.All }.Concat(SkinRules.Categories.Where(c => Picked(c).Count > 0)).Append(SkinCostRules.Mine);
        Scopes = keys.Select(k => new PickItem(k, L.F("{0} ({1})", L.T(k), Picked(k).Count))).ToArray();
        // se ofrece lo mismo que se está mirando en Apariencia
        var looking = settings.ChosenFilter == SkinRules.Favorites ? SkinCostRules.Mine : settings.ChosenFilter;
        _scope = Scopes.FirstOrDefault(s => s.Value == looking) ?? Scopes[0];
        StartCommand = new RelayCommand(async () => await RunAsync());
        CancelCommand = new RelayCommand(Cancel);
    }

    public PickItem[] Scopes { get; }
    public PickItem Scope
    {
        get => _scope;
        set { if (value is not null && Set(ref _scope, value)) { OnPropertyChanged(nameof(Estimate)); OnPropertyChanged(nameof(CanStart)); } }
    }

    public string Estimate
    {
        get
        {
            int n = Picked(Scope.Value).Count;
            if (n == 0) return L.T("Ninguna de las que usás tiene animación: marcá favoritas con la estrella.");
            var time = SkinCostRules.Estimate(n);
            return time.TotalSeconds < 60 ? L.F("Tarda unos {0} segundos.", time.TotalSeconds)
                : L.F("Tarda alrededor de {0} min.", Math.Ceiling(time.TotalMinutes));
        }
    }

    public ObservableCollection<SkinCostRow> Rows { get; } = new();
    public bool HasRows => Rows.Count > 0;

    public bool Running
    {
        get => _running;
        private set { if (Set(ref _running, value)) { OnPropertyChanged(nameof(Idle)); OnPropertyChanged(nameof(CanStart)); OnPropertyChanged(nameof(CanUse)); } }
    }
    public bool Idle => !Running;
    public bool CanUse => !Running;
    public bool CanStart => !Running && Picked(Scope.Value).Count > 0;

    public string Status { get => _status; private set => Set(ref _status, value); }
    public string GpuNote { get => _gpuNote; private set { if (Set(ref _gpuNote, value)) OnPropertyChanged(nameof(HasGpuNote)); } }
    public bool HasGpuNote => GpuNote.Length > 0;
    public int Done { get => _done; private set => Set(ref _done, value); }
    public int Total { get => _total; private set => Set(ref _total, value); }

    public RelayCommand StartCommand { get; }
    public RelayCommand CancelCommand { get; }

    /// <summary>¿Se ve la ventana del programa? Sin eso no se dibuja nada y la medida no sirve.</summary>
    public Func<bool> Visible { get; set; } = () => true;

    private List<string> Picked(string scope)
        => SkinCostRules.Pick(scope, _settings.SkinCandidates(), _settings.SelectedTheme.Name);

    public void Cancel() => _cts?.Cancel();

    private async Task RunAsync()
    {
        var skins = Picked(Scope.Value);
        if (Running || SafeMode.Active || skins.Count == 0) return;
        using var cts = _cts = new CancellationTokenSource();
        var costs = new List<SkinCost>();
        Rows.Clear();
        OnPropertyChanged(nameof(HasRows));
        GpuNote = "";
        Done = 0;
        Total = skins.Count;
        Running = true;
        var probe = new SkinCostProbe();
        bool hidden = false;
        void Look()
        {
            if (Visible()) return;
            hidden = true;
            cts.Cancel();
            cts.Token.ThrowIfCancellationRequested();
        }
        try
        {
            foreach (var skin in skins)
            {
                Status = L.F("Midiendo {0} ({1} de {2})…", L.T(skin), Done + 1, Total);
                _settings.Preview(skin);
                await Task.Delay(TimeSpan.FromSeconds(SkinCostRules.SettleSeconds), cts.Token);
                Look();
                await Task.Run(probe.Start, cts.Token);
                var cpu = new List<double>();
                for (int i = 0; i < SkinCostRules.MeasureSeconds; i++)
                {
                    await Task.Delay(TimeSpan.FromSeconds(1), cts.Token);
                    Look();
                    cpu.Add(probe.Cpu());
                }
                var gpu = await Task.Run(probe.Gpu, cts.Token);
                costs.Add(SkinCostRules.Average(skin, cpu, gpu is { } g ? new[] { g } : Array.Empty<double>()));
                Show(costs);
                Done++;
            }
            Status = L.T("Listo. Volvió la apariencia que tenías.");
        }
        catch (OperationCanceledException)
        {
            Status = L.T(hidden ? "Se canceló porque la ventana del programa dejó de verse. Volvió la apariencia que tenías."
                : "Medición cancelada. Volvió la apariencia que tenías.");
        }
        catch (Exception ex)
        {
            Log.Warn($"Skin cost: {Log.Cause(ex)}");
            Status = L.T("No se pudo terminar la medición. Volvió la apariencia que tenías.");
        }
        finally
        {
            _cts = null;
            _settings.EndPreview();
            probe.Dispose();
            Running = false;
        }
    }

    private void Show(List<SkinCost> costs)
    {
        Rows.Clear();
        foreach (var c in SkinCostRules.Sort(costs)) Rows.Add(new SkinCostRow(c));
        OnPropertyChanged(nameof(HasRows));
        if (costs.Any(c => c.Gpu is null))
            GpuNote = L.T("No se pudo leer la placa de video (Windows no dio sus contadores): se compara solo el procesador.");
    }

    public void Use(SkinCostRow row)
    {
        if (Running) return;
        _settings.UseTheme(row.Cost.Skin);
        Status = L.F("En uso: {0}", row.Name);
    }

    /// <summary>La tabla como texto, para copiar.</summary>
    public string AsText()
        => string.Join(Environment.NewLine, new[]
        {
            L.T("¿Cuánto gasta cada skin?"),
            string.Join('\t', L.T("Skin"), L.T("Procesador"), L.T("Placa de video"), L.T("Consumo")),
        }.Concat(Rows.Select(r => string.Join('\t', r.Name, r.Cpu, r.Gpu, r.Word))));
}
