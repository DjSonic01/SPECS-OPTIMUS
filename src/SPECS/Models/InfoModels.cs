using System.Collections.ObjectModel;

namespace Specs.Models;

public enum Severity { None, Excellent, Good, Warning, Critical }

/// <summary>One key/value fact shown inside a card. The whole UI is built from these.</summary>
public sealed class InfoItem
{
    public InfoItem(string name, string? value, Severity severity = Severity.None)
    {
        Name = name;
        Value = string.IsNullOrWhiteSpace(value) ? "—" : value!;
        Severity = severity;
    }

    public string Name { get; }
    public string Value { get; }
    public Severity Severity { get; }
    public bool HasSeverity => Severity != Severity.None;
}

/// <summary>A titled card containing a list of facts.</summary>
public sealed class InfoGroup
{
    public InfoGroup(string title, string glyph = "")
    {
        Title = title;
        Glyph = glyph;
    }

    public string Title { get; }
    /// <summary>Segoe MDL2 Assets glyph.</summary>
    public string Glyph { get; }
    public ObservableCollection<InfoItem> Items { get; } = new();

    public InfoGroup Add(string name, string? value, Severity severity = Severity.None)
    {
        Items.Add(new InfoItem(name, value, severity));
        return this;
    }

    public InfoGroup AddIf(bool condition, string name, string? value, Severity severity = Severity.None)
        => condition ? Add(name, value, severity) : this;
}

/// <summary>A hit returned by global search.</summary>
public sealed record SearchHit(string Section, string Group, InfoItem Item);
