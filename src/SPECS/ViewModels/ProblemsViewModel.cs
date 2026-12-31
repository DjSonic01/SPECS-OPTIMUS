using System.Collections.ObjectModel;
using System.Windows;
using Specs.Core;
using Specs.Services;

namespace Specs.ViewModels;

/// <summary>Una tarjeta de la pestaña «Problemas».</summary>
public sealed class ProblemCard : ObservableObject
{
    private bool _expanded;
    public ProblemCard(Problem p)
    {
        Problem = p;
        Title = Tr(p.Title);
        Explanation = Tr(p.Explanation);
        Steps = p.Steps.Select(Tr).ToList();
    }

    public static string Tr(Txt t) => L.F(t.Key, t.Args);

    public Problem Problem { get; }
    public string Title { get; }
    public string Explanation { get; }
    public IReadOnlyList<string> Steps { get; }
    public string Detail => Problem.Detail;
    public Models.Severity Severity => Problem.Level switch
    {
        ProblemLevel.Serious => Models.Severity.Critical,
        ProblemLevel.Warning => Models.Severity.Warning,
        _ => Models.Severity.Good,
    };
    public string LevelText => L.T(Problem.Level switch { ProblemLevel.Serious => "Grave", ProblemLevel.Warning => "Atención", _ => "Informativo" });
    public string When => Problem.Count == 1 ? Date(Problem.Last)
        : L.F("{0} veces · entre el {1} y el {2}", Problem.Count, Date(Problem.First), Date(Problem.Last));
    private static string Date(DateTime d) => d.ToString("d MMM, HH:mm", L.Culture);

    public bool IsExpanded { get => _expanded; set { if (Set(ref _expanded, value)) OnPropertyChanged(nameof(Chevron)); } }
    public string Chevron => IsExpanded ? "\uE70E" : "\uE70D";

    public string ToClipboard() => $"{Title}\n{When}\n{Explanation}\n\n{Detail}";
}

/// <summary>Sistema → Windows → Problemas: lo que anotó Windows, explicado. Solo lectura.</summary>
public sealed class ProblemsViewModel : ObservableObject
{
    private const string Month = "30 días", Quarter = "90 días";
    private string _range = Month, _summary = "", _notice = "", _copied = "";
    private bool _loaded, _busy;
    private Models.Severity _summarySeverity;
    private CancellationTokenSource? _cts;
    private Scrubber? _scrubber;

    public ObservableCollection<ProblemCard> Cards { get; } = new();
    public string[] Ranges { get; } = { Month, Quarter };
    public string Range
    {
        get => _range;
        set { if (value is not null && Set(ref _range, value)) _ = LoadAsync(); }
    }
    public int Days => _range == Quarter ? 90 : 30;
    public bool IsBusy { get => _busy; private set => Set(ref _busy, value); }
    public string Summary { get => _summary; private set => Set(ref _summary, value); }
    public Models.Severity SummarySeverity { get => _summarySeverity; private set => Set(ref _summarySeverity, value); }
    public string Notice { get => _notice; private set => Set(ref _notice, value); }
    public string Copied { get => _copied; private set => Set(ref _copied, value); }

    public RelayCommand RefreshCommand { get; }
    public RelayCommand OpenViewerCommand { get; } = new(WindowsProblemsService.OpenViewer);
    public RelayCommand<ProblemCard> ToggleCommand { get; } = new(c => { if (c is not null) c.IsExpanded = !c.IsExpanded; });
    public RelayCommand<ProblemCard> CopyCommand { get; }

    public ProblemsViewModel()
    {
        RefreshCommand = new RelayCommand(() => _ = LoadAsync());
        CopyCommand = new RelayCommand<ProblemCard>(async c =>
        {
            if (c is null) return;
            // el detalle suele terminar en un foro o en manos de un técnico: sale sin nombres, rutas de usuario ni series
            var scrubber = _scrubber ??= await Task.Run(() => new Scrubber(PersonalData.Collect(), L.T("oculto")));
            try { Clipboard.SetText(scrubber.Text(c.ToClipboard())); Copied = L.F("Se copió el detalle de «{0}», sin datos personales.", c.Title); }
            catch (Exception ex) { Copied = L.F("No se pudo copiar: {0}", ex.Message); }
        });
    }

    public void EnsureLoaded() { if (!_loaded) _ = LoadAsync(); }

    private async Task LoadAsync()
    {
        _loaded = true;
        _cts?.Cancel();
        var cts = _cts = new CancellationTokenSource();
        int days = Days;
        IsBusy = true; Cards.Clear(); Notice = ""; Copied = "";
        Summary = L.T("Leyendo el registro de eventos de Windows…"); SummarySeverity = Models.Severity.None;
        try
        {
            var (read, problems) = await Task.Run(() =>
            {
                var r = WindowsProblemsService.Read(days, cts.Token);
                return (r, ProblemRules.Build(r.Events));
            }, cts.Token);
            if (cts != _cts) return;
            foreach (var p in problems) Cards.Add(new ProblemCard(p));

            if (read.Failed >= read.Queries)
            {
                Summary = L.T("No se pudo leer el registro de eventos de Windows.");
                SummarySeverity = Models.Severity.Warning;
            }
            else
            {
                int count = problems.Count(p => p.Level != ProblemLevel.Info);
                Summary = count == 0 ? L.F("Sin problemas graves en los últimos {0} días", days)
                    : count == 1 ? L.F("1 cosa para mirar en los últimos {0} días", days)
                    : L.F("{0} cosas para mirar en los últimos {1} días", count, days);
                SummarySeverity = problems.Any(p => p.Level == ProblemLevel.Serious) ? Models.Severity.Critical
                    : count > 0 ? Models.Severity.Warning : Models.Severity.Excellent;
            }
            Notice = read.Denied ? L.T("No hay permiso para leer parte del registro de eventos: la lista puede estar incompleta. Como administrador se ve todo.")
                : read.Failed > 0 && read.Failed < read.Queries ? L.T("Parte del registro de eventos no se pudo leer: la lista puede estar incompleta.")
                : read.Capped ? L.T("Hay muchísimos eventos: se cuentan solo los más recientes.") : "";
        }
        catch (OperationCanceledException) { /* se pidió otra lectura o se cerró la vista */ }
        catch (Exception ex)
        {
            if (cts != _cts) return;
            Log.Warn($"Problems: {ex.Message}");
            Summary = L.T("No se pudo leer el registro de eventos de Windows."); SummarySeverity = Models.Severity.Warning;
        }
        finally { if (cts == _cts) IsBusy = false; }
    }
}
