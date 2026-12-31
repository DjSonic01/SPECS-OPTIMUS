using System.Collections.ObjectModel;
using Specs.Core;
using Specs.Services;

namespace Specs.ViewModels;

/// <summary>Apariencia: categorías, buscador y favoritas de las skins, y cambio según la hora.</summary>
public sealed partial class SettingsViewModel
{
    private List<SkinCard> _cards = new();
    private string _skinFilter = SkinRules.All, _skinSearch = "";

    private void InitSkins()
    {
        var favorites = AppSettings.Current.FavoriteSkins;
        _cards = ThemeService.Themes.Where(t => t.IsSkin).Select(t => new SkinCard(t, favorites.Contains(t.Name), Marked)).ToList();
        Filters = new[] { SkinRules.All, SkinRules.Favorites }.Concat(SkinRules.Categories).Select(k => new SkinFilter(k, ChooseFilter)).ToArray();
        Filters[0].Chosen = true;
        LabelFilters();
        ShowSkins();
    }

    /// <summary>Las que pasan la ficha y la búsqueda, en el orden de siempre.</summary>
    public ObservableCollection<SkinCard> ShownSkins { get; } = new();
    public SkinFilter[] Filters { get; private set; } = Array.Empty<SkinFilter>();

    public string SkinSearch
    {
        get => _skinSearch;
        set
        {
            if (!Set(ref _skinSearch, value ?? "")) return;
            OnPropertyChanged(nameof(HasSkinSearch));
            ShowSkins();
        }
    }

    public bool HasSkinSearch => SkinSearch.Length > 0;

    public SkinCard? SelectedCard
    {
        get => ShownSkins.FirstOrDefault(c => c.Theme.Name == _theme.Name);
        set { if (value is not null) SelectedTheme = value.Theme; }
    }

    public bool NoSkins => ShownSkins.Count == 0;
    public string NoSkinsText => L.T(_skinFilter == SkinRules.Favorites && !HasSkinSearch && !_cards.Any(c => c.Favorite)
        ? "Todavía no marcaste favoritas: usá la estrella de cada skin."
        : "Ninguna skin coincide.");

    public bool HasSkinInUse => _theme.IsSkin;
    public string SkinInUseText => L.F("En uso: {0}", L.T(_theme.Name));

    public RelayCommand ShowAllSkinsCommand => new(ShowAllSkins);
    public RelayCommand ClearSkinSearchCommand => new(() => SkinSearch = "");

    public void ShowAllSkins()
    {
        SkinSearch = "";
        Filters[0].Chosen = true;
    }

    /// <summary>La tarjeta de la skin en uso, dejándola a la vista si el filtro la escondía.</summary>
    public SkinCard? RevealSkinInUse()
    {
        if (SelectedCard is null) ShowAllSkins();
        return SelectedCard;
    }

    /// <summary>La ficha de filtro elegida.</summary>
    public string ChosenFilter => _skinFilter;

    /// <summary>Las skins, para elegir cuáles medir.</summary>
    public IEnumerable<SkinCandidate> SkinCandidates()
        => _cards.Select(c => new SkinCandidate(c.Theme.Name, c.Theme.Category, c.Favorite, Controls.SkinBackdrop.Animates(c.Theme.Decoration)));

    private void ChooseFilter(string key)
    {
        _skinFilter = key;
        foreach (var f in Filters) if (f.Key != key) f.Chosen = false;
        ShowSkins();
    }

    private void LabelFilters()
    {
        foreach (var f in Filters)
        {
            int n = _cards.Count(c => SkinRules.InFilter(f.Key, c.Theme.Category, c.Favorite));
            f.Label = f.Key == SkinRules.All ? L.T(f.Key) : L.F("{0} ({1})", L.T(f.Key), n);
        }
    }

    private void Marked(SkinCard card)
    {
        AppSettings.Current.FavoriteSkins = _cards.Where(c => c.Favorite).Select(c => c.Theme.Name).ToList();
        AppSettings.Current.Save();
        LabelFilters();
        if (_skinFilter == SkinRules.Favorites) ShowSkins();
    }

    /// <summary>Quita y agrega solo lo que cambió: las tarjetas que siguen no se vuelven a armar.</summary>
    private void ShowSkins()
    {
        var want = _cards.Where(c => SkinRules.InFilter(_skinFilter, c.Theme.Category, c.Favorite)
            && SkinRules.Matches(SkinSearch, L.T(c.Theme.Name), L.T(c.Theme.Description))).ToList();
        for (int i = ShownSkins.Count - 1; i >= 0; i--)
            if (!want.Contains(ShownSkins[i])) ShownSkins.RemoveAt(i);
        for (int i = 0; i < want.Count; i++)
            if (i >= ShownSkins.Count || ShownSkins[i] != want[i]) ShownSkins.Insert(i, want[i]);
        OnPropertyChanged(nameof(NoSkins));
        OnPropertyChanged(nameof(NoSkinsText));
        OnPropertyChanged(nameof(SelectedCard));
    }

    private void SkinInUseChanged()
    {
        OnPropertyChanged(nameof(SelectedCard));
        OnPropertyChanged(nameof(HasSkinInUse));
        OnPropertyChanged(nameof(SkinInUseText));
    }

    // ---------- cambiar según la hora ----------

    public SkinScheduleService? Schedule { get; set; }

    public bool ScheduleOn
    {
        get => AppSettings.Current.SkinSchedule;
        set { AppSettings.Current.SkinSchedule = value; ScheduleChanged(); OnPropertyChanged(); }
    }

    public PickItem[] ScheduleThemes { get; } = PickItem.AllThemes().ToArray();
    public PickItem[] ScheduleTimes { get; } = PickItem.Times(AppSettings.Current.SkinDayAt, AppSettings.Current.SkinNightAt);

    public string DayTheme { get => AppSettings.Current.SkinDay; set { if (value is null) return; AppSettings.Current.SkinDay = value; ScheduleChanged(); OnPropertyChanged(); } }
    public string NightTheme { get => AppSettings.Current.SkinNight; set { if (value is null) return; AppSettings.Current.SkinNight = value; ScheduleChanged(); OnPropertyChanged(); } }
    public string DayAt { get => AppSettings.Current.SkinDayAt; set { if (value is null) return; AppSettings.Current.SkinDayAt = value; ScheduleChanged(); OnPropertyChanged(); } }
    public string NightAt { get => AppSettings.Current.SkinNightAt; set { if (value is null) return; AppSettings.Current.SkinNightAt = value; ScheduleChanged(); OnPropertyChanged(); } }

    private void ScheduleChanged()
    {
        AppSettings.Current.Save();
        Schedule?.Changed();
    }
}
