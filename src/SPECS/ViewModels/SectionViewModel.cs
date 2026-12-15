using System.Collections.ObjectModel;
using Specs.Core;
using Specs.Models;

namespace Specs.ViewModels;

/// <summary>Sección genérica de tarjetas clave/valor (CPU, RAM, Windows, Red…).</summary>
public class SectionViewModel : ObservableObject
{
    private bool _isLoading = true;

    public SectionViewModel(string title, string glyph, string subtitle = "")
    {
        Title = title;
        Glyph = glyph;
        Subtitle = subtitle;
    }

    public string Title { get; }
    public string Glyph { get; }
    public string Subtitle { get; }
    public ObservableCollection<InfoGroup> Groups { get; } = new();

    public bool IsLoading { get => _isLoading; set => Set(ref _isLoading, value); }

    public string CountText => $"{Groups.Sum(g => g.Items.Count)} datos en {Groups.Count} grupo(s) · doble clic en un valor para copiarlo";

    public void SetGroups(IEnumerable<InfoGroup> groups)
    {
        Groups.Clear();
        foreach (var g in groups) Groups.Add(g);
        IsLoading = false;
        OnPropertyChanged(nameof(CountText));
    }
}
