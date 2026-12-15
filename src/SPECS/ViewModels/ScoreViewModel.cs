using System.Collections.ObjectModel;
using Specs.Core;
using Specs.Models;

namespace Specs.ViewModels;

public sealed class ScoreViewModel : ObservableObject
{
    private double _overall;
    private bool _isLoading = true;

    public ObservableCollection<ScoreEntry> Entries { get; } = new();
    public ObservableCollection<Recommendation> Recommendations { get; } = new();

    public double Overall { get => _overall; set { Set(ref _overall, value); OnPropertyChanged(nameof(OverallDisplay)); OnPropertyChanged(nameof(OverallSeverity)); OnPropertyChanged(nameof(OverallLabel)); } }
    public string OverallDisplay => $"{Overall:0}";
    public Severity OverallSeverity =>
        Overall >= 85 ? Severity.Excellent : Overall >= 65 ? Severity.Good : Overall >= 40 ? Severity.Warning : Severity.Critical;
    public string OverallLabel => Overall >= 85 ? "Excelente" : Overall >= 65 ? "Bueno" : Overall >= 40 ? "Mejorable" : "Crítico";
    public bool IsLoading { get => _isLoading; set => Set(ref _isLoading, value); }

    public void SetScore(SystemScore score)
    {
        Entries.Clear();
        foreach (var e in score.Entries) Entries.Add(e);
        Recommendations.Clear();
        foreach (var r in score.Recommendations) Recommendations.Add(r);
        if (Recommendations.Count == 0)
            Recommendations.Add(new Recommendation { Text = "No se encontraron problemas — el sistema está bien configurado.", Severity = Severity.Excellent });
        Overall = score.Overall;
        IsLoading = false;
    }
}
