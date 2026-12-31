using System.Collections.ObjectModel;
using Specs.Core;
using Specs.Services;

namespace Specs.ViewModels;

/// <summary>Un día de la semana en el horario de un perfil.</summary>
public sealed class DayToggle : ObservableObject
{
    private readonly Func<int> _get;
    private readonly Action<int> _set;
    private readonly int _bit;

    public DayToggle(int index, Func<int> get, Action<int> set)
    {
        _bit = 1 << index; _get = get; _set = set;
        var day = (int)(DayOfWeek)((index + 1) % 7);   // el primero es el lunes
        Short = L.Culture.DateTimeFormat.AbbreviatedDayNames[day].TrimEnd('.');
        Name = L.Culture.DateTimeFormat.DayNames[day];
    }

    public string Short { get; }
    public string Name { get; }
    public bool On
    {
        get => (_get() & _bit) != 0;
        set { _set(value ? _get() | _bit : _get() & ~_bit); OnPropertyChanged(); }
    }
}

/// <summary>Los campos de un perfil que se está editando. Cada cambio se guarda en el momento.</summary>
public sealed class ProfileEditor : ObservableObject
{
    private readonly Profile _p;
    private readonly Action<Profile> _save;

    public ProfileEditor(Profile p, Action<Profile> save)
    {
        _p = p; _save = save;
        Days = Enumerable.Range(0, 7).Select(i => new DayToggle(i, () => _p.Days, v => Change(() => _p.Days = v))).ToArray();
        Times = PickItem.Times(p.From, p.To);
    }

    private void Change(Action change) { change(); _save(_p); }

    public bool CanRename => !ProfileRules.IsFactory(_p.Id);
    public bool IsFactory => !CanRename;
    public string Name { get => _p.Name; set { Change(() => _p.Name = value ?? ""); OnPropertyChanged(); } }

    private static PickItem Keep => new("", L.T("No cambiar"));
    public PickItem[] Themes { get; } = PickItem.AllThemes().Prepend(Keep).ToArray();
    public PickItem[] Accents { get; } = ThemeService.Accents.Select(a => new PickItem(a.Name, L.T(a.Name))).Prepend(Keep).ToArray();
    public PickItem[] YesNo { get; } = { Keep, new("true", L.T("Sí")), new("false", L.T("No")) };
    public PickItem[] Powers { get; } =
        new[] { ProfileRules.Saver, ProfileRules.Balanced, ProfileRules.High }.Select(m => new PickItem(m, ProfileService.ModeName(m))).Prepend(Keep).ToArray();
    public PickItem[] Times { get; }

    public string Theme { get => _p.Theme; set { if (value is null) return; Change(() => _p.Theme = value); } }
    public string Accent { get => _p.Accent; set { if (value is null) return; Change(() => _p.Accent = value); } }
    public string Animate { get => Text(_p.Animate); set { if (value is null) return; Change(() => _p.Animate = Flag(value)); } }
    public string Widgets { get => Text(_p.Widgets); set { if (value is null) return; Change(() => _p.Widgets = Flag(value)); } }
    public string Fps { get => Text(_p.Fps); set { if (value is null) return; Change(() => _p.Fps = Flag(value)); } }
    public string Alerts { get => Text(_p.Alerts); set { if (value is null) return; Change(() => _p.Alerts = Flag(value)); } }
    public string Power { get => _p.Power; set { if (value is null) return; Change(() => _p.Power = value); } }

    private static string Text(bool? v) => v is null ? "" : v.Value ? "true" : "false";
    private static bool? Flag(string v) => v.Length == 0 ? null : v == "true";

    public bool OnSchedule { get => _p.OnSchedule; set { Change(() => _p.OnSchedule = value); OnPropertyChanged(); } }
    public DayToggle[] Days { get; }
    public string From { get => _p.From; set { if (value is null) return; Change(() => _p.From = value); } }
    public string To { get => _p.To; set { if (value is null) return; Change(() => _p.To = value); } }
    public bool OnGame { get => _p.OnGame; set { Change(() => _p.OnGame = value); OnPropertyChanged(); } }
}

/// <summary>Un renglón de la lista de perfiles.</summary>
public sealed class ProfileItem : ObservableObject
{
    private string _title = "", _summary = "";
    private bool _active;
    private ProfileEditor? _editor;

    public string Id { get; init; } = "";
    public RelayCommand ToggleCommand { get; set; } = null!;
    public RelayCommand EditCommand { get; set; } = null!;
    public RelayCommand ResetCommand { get; set; } = null!;
    public RelayCommand DeleteCommand { get; set; } = null!;

    public string Title { get => _title; set { Set(ref _title, value); Names(); } }
    public string Summary { get => _summary; set => Set(ref _summary, value); }
    public bool IsActive { get => _active; set { Set(ref _active, value); Names(); } }
    public ProfileEditor? Editor { get => _editor; set { Set(ref _editor, value); OnPropertyChanged(nameof(IsEditing)); Names(); } }
    public bool IsEditing => _editor is not null;

    public string ToggleText => L.T(IsActive ? "Desactivar" : "Activar");
    public string EditText => L.T(IsEditing ? "Cerrar" : "Editar");
    // nombre para el lector de pantalla: dice sobre qué perfil actúa cada botón
    public string ToggleName => $"{ToggleText}: {Title}";
    public string EditName => $"{EditText}: {Title}";

    private void Names()
    {
        OnPropertyChanged(nameof(ToggleText));
        OnPropertyChanged(nameof(ToggleName));
        OnPropertyChanged(nameof(EditText));
        OnPropertyChanged(nameof(EditName));
    }
}

/// <summary>Configuración → Perfiles.</summary>
public sealed class ProfilesViewModel : ObservableObject
{
    private readonly ProfileService _service;

    public ProfilesViewModel(ProfileService service)
    {
        _service = service;
        AddCommand = new RelayCommand(Add);
        TurnOffCommand = new RelayCommand(() => _service.TurnOff());
        _service.Changed += Refresh;
        Refresh();
    }

    public ObservableCollection<ProfileItem> Items { get; } = new();
    public RelayCommand AddCommand { get; }
    public RelayCommand TurnOffCommand { get; }

    public bool Unavailable => SafeMode.Active;
    public bool Available => !SafeMode.Active;
    public bool CanAdd => ProfileRules.CanAdd(ProfileService.All);
    public bool HasActive => _service.ActiveId.Length > 0;
    public string Status => _service.Active is { } p ? L.F("Perfil activo: {0}", Title(p)) : L.T("Ningún perfil activo.");
    public string Problem => _service.Problem;
    public bool HasProblem => Problem.Length > 0;

    private static string Title(Profile p) => ProfileRules.IsFactory(p.Id) ? L.T(p.Name) : p.Name;

    private static string Summary(Profile p)
    {
        var parts = new List<string>();
        string YesNo(bool v) => L.T(v ? "Sí" : "No");
        if (p.Theme.Length > 0) parts.Add(L.T(p.Theme));
        if (p.Accent.Length > 0) parts.Add(L.F("acento {0}", L.T(p.Accent)));
        if (p.Animate is { } a) parts.Add(L.F("fondos animados: {0}", YesNo(a)));
        if (p.Widgets is { } w) parts.Add(L.F("widgets: {0}", YesNo(w)));
        if (p.Fps is { } f) parts.Add(L.F("contador de FPS: {0}", YesNo(f)));
        if (p.Alerts is { } al) parts.Add(L.F("alertas: {0}", YesNo(al)));
        if (p.Power.Length > 0) parts.Add(L.F("energía: {0}", ProfileService.ModeName(p.Power)));
        var text = parts.Count > 0 ? string.Join(" · ", parts) : L.T("No cambia nada todavía.");
        if (p.OnSchedule) text += "\n" + L.F("Por horario: de {0} a {1}", p.From, p.To);
        if (p.OnGame) text += "\n" + L.T("Se activa al abrir un juego");
        return text;
    }

    private void Refresh()
    {
        var all = ProfileService.All;
        for (int i = Items.Count - 1; i >= 0; i--)
            if (all.All(p => p.Id != Items[i].Id)) Items.RemoveAt(i);
        foreach (var p in all)
        {
            var item = Items.FirstOrDefault(x => x.Id == p.Id);
            if (item is null) Items.Add(item = Create(p.Id));
            item.Title = Title(p);
            item.Summary = Summary(p);
            item.IsActive = _service.ActiveId == p.Id;
        }
        foreach (var n in new[] { nameof(CanAdd), nameof(HasActive), nameof(Status), nameof(Problem), nameof(HasProblem) }) OnPropertyChanged(n);
    }

    private ProfileItem Create(string id)
    {
        var item = new ProfileItem { Id = id };
        item.ToggleCommand = new RelayCommand(() => { if (item.IsActive) _service.TurnOff(); else _service.Activate(id); });
        item.EditCommand = new RelayCommand(() => Edit(item, !item.IsEditing));
        item.ResetCommand = new RelayCommand(() =>
        {
            var list = ProfileService.All;
            list[list.FindIndex(p => p.Id == id)] = ProfileRules.Factory().First(p => p.Id == id);
            _service.Save(list, id);
            Edit(item, true);   // los campos, con los valores de fábrica
        });
        item.DeleteCommand = new RelayCommand(() => _service.Save(ProfileService.All.Where(p => p.Id != id).ToList()));
        return item;
    }

    private void Edit(ProfileItem item, bool open)
    {
        foreach (var other in Items) other.Editor = null;
        if (!open || ProfileService.All.FirstOrDefault(p => p.Id == item.Id) is not { } profile) return;
        item.Editor = new ProfileEditor(profile, edited =>
        {
            var list = ProfileService.All;
            int i = list.FindIndex(p => p.Id == edited.Id);
            if (i < 0) return;
            list[i] = edited.Copy();
            _service.Save(list, edited.Id);
        });
    }

    private void Add()
    {
        var list = ProfileService.All;
        if (!ProfileRules.CanAdd(list)) return;
        var p = new Profile { Id = ProfileRules.NewId(list), Name = L.F("Perfil {0}", list.Count(x => !ProfileRules.IsFactory(x.Id)) + 1) };
        list.Add(p);
        _service.Save(list);
        Edit(Items.First(x => x.Id == p.Id), true);
    }
}
