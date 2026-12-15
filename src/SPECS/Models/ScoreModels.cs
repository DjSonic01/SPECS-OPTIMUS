namespace Specs.Models;

public sealed class ScoreEntry
{
    public string Name { get; init; } = "";
    public double Score { get; init; }            // 0..100
    public string Detail { get; init; } = "";
    public Severity Severity =>
        Score >= 85 ? Severity.Excellent :
        Score >= 65 ? Severity.Good :
        Score >= 40 ? Severity.Warning : Severity.Critical;
}

public sealed class Recommendation
{
    public string Text { get; init; } = "";
    public Severity Severity { get; init; } = Severity.Warning;
}

public sealed class SystemScore
{
    public double Overall { get; init; }
    public List<ScoreEntry> Entries { get; init; } = new();
    public List<Recommendation> Recommendations { get; init; } = new();
}
