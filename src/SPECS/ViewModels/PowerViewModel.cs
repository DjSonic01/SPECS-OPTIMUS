using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Threading;
using Specs.Core;
using Specs.Services;

namespace Specs.ViewModels;

/// <summary>Opción de una lista: el valor y su texto ya traducido.</summary>
public sealed record Choice<T>(T Value, string Text)
{
    public override string ToString() => Text;
}

/// <summary>Día de la semana para repetir.</summary>
public sealed class DayChip : ObservableObject
{
    private bool _isOn;
    private readonly Action _changed;
    public DayChip(DayOfWeek day, string text, string fullName, Action changed) { Day = day; Text = text; FullName = fullName; _changed = changed; }
    public DayOfWeek Day { get; }
    public string Text { get; }
    public string FullName { get; }
    public bool IsOn { get => _isOn; set { if (Set(ref _isOn, value)) _changed(); } }
}

/// <summary>Una condición que se está armando.</summary>
public sealed class ConditionRow : ObservableObject
{
    private readonly Action _changed;
    private string _value = "", _minutes = "", _process = "";

    public ConditionRow(PowerConditionKind kind, Action changed)
    {
        Kind = kind;
        _changed = changed;
        var (value, minutes) = kind switch
        {
            PowerConditionKind.Idle => (0, 20),
            PowerConditionKind.CpuLow => (10, 10),
            PowerConditionKind.NetLow => (50, 5),
            PowerConditionKind.BatteryLow => (15, 1),
            PowerConditionKind.CpuTempHigh => (90, 3),
            _ => (0, 0),
        };
        _value = value.ToString();
        _minutes = minutes.ToString();
    }

    public PowerConditionKind Kind { get; }
    public string Title => L.T(TitleOf(Kind));
    public static string TitleOf(PowerConditionKind k) => k switch
    {
        PowerConditionKind.Idle => "Sin uso",
        PowerConditionKind.CpuLow => "Procesador tranquilo",
        PowerConditionKind.NetLow => "Red tranquila",
        PowerConditionKind.ProcessExit => "Se cierra un programa",
        PowerConditionKind.BatteryLow => "Batería baja",
        _ => "Temperatura alta",
    };

    public bool HasValue => Kind is not (PowerConditionKind.Idle or PowerConditionKind.ProcessExit);
    public bool HasMinutes => Kind != PowerConditionKind.ProcessExit;
    public bool IsProcess => Kind == PowerConditionKind.ProcessExit;
    public string Before => L.T(Kind switch
    {
        PowerConditionKind.CpuLow or PowerConditionKind.NetLow => "menos de",
        PowerConditionKind.BatteryLow or PowerConditionKind.CpuTempHigh => "a",
        PowerConditionKind.Idle => "durante",
        _ => "programa",
    });
    public string Unit => Kind switch
    {
        PowerConditionKind.CpuLow => "%",
        PowerConditionKind.NetLow => "KB/s",
        PowerConditionKind.BatteryLow => L.T("% o menos"),
        PowerConditionKind.CpuTempHigh => L.T("°C o más"),
        _ => "",
    };
    public string Between => Kind == PowerConditionKind.Idle ? "" : L.T("durante");
    public string Note => Kind == PowerConditionKind.CpuTempHigh
        ? L.T("Necesita que SPECS OPTIMUS pueda leer la temperatura real del procesador (ver Sensores).") : "";
    public bool HasNote => Note.Length > 0;
    public string ValueName => Title + " (" + Unit + ")";
    public string MinutesName => L.F("{0}: minutos", Title);
    public string RemoveName => L.F("Quitar la condición «{0}»", Title);
    public string ProcessHelp => L.F("{0}: nombre del programa", Title);

    public string Value { get => _value; set { if (Set(ref _value, value)) _changed(); } }
    public string Minutes { get => _minutes; set { if (Set(ref _minutes, value)) _changed(); } }
    public string Process { get => _process; set { if (Set(ref _process, value ?? "")) _changed(); } }

    /// <summary>Un campo que no es un número queda fuera de rango y lo marca la validación.</summary>
    public PowerCondition Build() => new()
    {
        Kind = Kind,
        Value = double.TryParse(Value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.CurrentCulture, out var v) ? v : HasValue ? -1 : 0,
        Minutes = int.TryParse(Minutes, out var m) ? m : 0,
        Process = Process.Trim(),
    };
}

/// <summary>Plan activo, tal como se ve en «Programado ahora».</summary>
public sealed class PlanCard : ObservableObject
{
    private string _when = "", _left = "";
    public PlanCard(string id) => Id = id;
    public string Id { get; }
    public PowerPlan Plan { get; set; } = null!;
    public string Title => L.T(PowerText.Name(Plan.Action));
    public string When { get => _when; set { if (Set(ref _when, value)) OnPropertyChanged(nameof(CancelName)); } }
    public string Left { get => _left; set { if (Set(ref _left, value)) OnPropertyChanged(nameof(HasLeft)); } }
    public bool HasLeft => Left.Length > 0;
    public string CancelName => L.F("Cancelar: {0}. {1}", Title, When);
    public ObservableCollection<string> States { get; } = new();
}

public sealed record HistoryRow(string Date, string Action, string Detail);

/// <summary>Pantalla «Apagado programado».</summary>
public sealed class PowerViewModel : ObservableObject
{
    private static PowerScheduleService Schedules => PowerScheduleService.Instance;
    private static KeepAwakeService Awake => KeepAwakeService.Instance;

    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(1) };
    private bool _visible, _moreHistory;

    public bool IsSafeMode => SafeMode.Active;
    public bool IsNormalMode => !SafeMode.Active;

    public PowerViewModel()
    {
        var all = Enum.GetValues<PowerAction>().Where(PowerActionService.Supports).ToList();
        bool IsSafe(PowerAction a) => a is PowerAction.SafeMode or PowerAction.SafeModeNetwork;
        Choice<PowerAction> Of(PowerAction a) => new(a, L.T(PowerText.Name(a)));
        _allActions = all.Where(a => !(IsSafeMode && IsSafe(a))).Select(Of).ToList();
        NowActions = all.Where(a => !IsSafe(a)).Select(Of).ToList();
        _action = _allActions[0];

        Warnings = new[] { 10, 30, 60, 300, 600, 1800 }
            .Select(s => new Choice<int>(s, s < 60 ? L.F("{0} segundos", s) : s == 60 ? L.T("1 minuto") : L.F("{0} minutos", s / 60))).ToList();
        _warning = Warnings[2];

        var next = DateTime.Now.AddHours(1);
        _hour = next.Hour.ToString("00");
        _minute = (next.Minute / 5 * 5).ToString("00");
        RefreshDates();

        var letters = L.Lang switch
        {
            "en" => new[] { "Mo", "Tu", "We", "Th", "Fr", "Sa", "Su" },
            "pt" => new[] { "Seg", "Ter", "Qua", "Qui", "Sex", "Sáb", "Dom" },
            _ => new[] { "L", "M", "X", "J", "V", "S", "D" },
        };
        for (int i = 0; i < 7; i++)
        {
            var d = (DayOfWeek)((i + 1) % 7);
            Days.Add(new DayChip(d, letters[i], L.Culture.DateTimeFormat.GetDayName(d), Update));
        }

        AwakeTimes = new[] { 0, 1, 2, 4, 8 }.Select(h => new Choice<int>(h, h == 0 ? L.T("Hasta que lo desactive") : h == 1 ? L.T("1 hora") : L.F("{0} horas", h))).ToList();
        _awakeTime = AwakeTimes[0];

        QuickCommand = new RelayCommand<string>(m => Minutes = m ?? "60");
        EveryDayCommand = new RelayCommand(() => SetDays(_ => true));
        WeekDaysCommand = new RelayCommand(() => SetDays(d => d is not (DayOfWeek.Saturday or DayOfWeek.Sunday)));
        AddConditionCommand = new RelayCommand<Choice<PowerConditionKind>>(c =>
        {
            if (c is null) return;
            Conditions.Add(new ConditionRow(c.Value, Update));
            RefreshAddable();
        });
        RemoveConditionCommand = new RelayCommand<ConditionRow>(c =>
        {
            if (c is null) return;
            Conditions.Remove(c);
            RefreshAddable();
        });
        // Con contraseña, todo lo que cambia algo pasa por PowerLock.
        AddCommand = new RelayCommand(() => PowerLock.Require(Add), () => CanAdd);
        TestCommand = new RelayCommand(() => Schedules.TestWarning(Action.Value, Math.Min(WarningTime.Value, 60)));
        CancelCommand = new RelayCommand<PlanCard>(c => { if (c is not null) PowerLock.Require(() => Schedules.Cancel(c.Id)); });
        CancelAllCommand = new RelayCommand(() => PowerLock.Require(Schedules.CancelAll));
        NowCommand = new RelayCommand<Choice<PowerAction>>(c => { if (c is not null) PowerLock.Require(() => Schedules.RunNow(c.Value)); });
        SafeRestartCommand = new RelayCommand(SafeRestart);
        AwakeCommand = new RelayCommand(() =>
        {
            bool stop = Awake.Active;
            PowerLock.Require(() =>
            {
                if (stop) Awake.Stop();
                else Awake.Start(AwakeTime.Value == 0 ? null : DateTime.Now.AddHours(AwakeTime.Value), AwakeScreen);
            });
        });
        MoreCommand = new RelayCommand(() => { _moreHistory = true; RefreshHistory(); });
        CopyCommand = new RelayCommand(() =>
        {
            try { Clipboard.SetText(HibernateCommandText); Copied = L.T("Comando copiado: pegalo en la terminal abierta como administrador."); }
            catch (Exception ex) { Log.Warn($"Portapapeles: {ex.Message}"); Copied = L.T("No se pudo copiar: escribilo a mano."); }
        });

        _timer.Tick += (_, _) => Tick();
        Schedules.Changed += Refresh;
        Awake.Changed += RefreshAwake;
        RefreshAddable();
        Refresh();
    }

    // ---------------- visibilidad ----------------

    /// <summary>El tiempo restante solo se actualiza con la página a la vista y planes activos.</summary>
    public void SetVisible(bool visible)
    {
        if (visible == _visible) return;
        _visible = visible;
        if (visible)
        {
            Schedules.Start();   // relee: otro proceso pudo ejecutar o cancelar algo (en modo seguro, solo lee)
            RefreshDates();
            Refresh();
            RefreshAwake();
        }
        _timer.IsEnabled = _visible && Plans.Count > 0;
    }

    private void Tick()
    {
        var now = DateTime.Now;
        RefreshDates();
        foreach (var c in Plans) Times(c, now);
        Update();   // «Hoy a las…» cambia con el reloj
    }

    // ---------------- programado ahora ----------------

    public ObservableCollection<PlanCard> Plans { get; } = new();
    public bool HasPlans => Plans.Count > 0;
    public bool HasNoPlans => Plans.Count == 0;
    public bool CanCancelAll => Plans.Count > 1 || PowerFlow.AnyOpen;

    private static void Times(PlanCard c, DateTime now)
    {
        var p = c.Plan;
        c.When = p.When switch
        {
            PowerWhen.Conditions => L.T(p.Conditions.Count < 2 ? "Cuando se cumpla:" : p.MatchAll ? "Cuando se cumplan todas:" : "Cuando se cumpla cualquiera:"),
            PowerWhen.Weekly => PowerPhrases.Repeat(p.Days, p.Time),
            _ => PowerPhrases.Day(p.At, now),
        };
        c.Left = PowerRules.NextRun(p, now) is { } run ? L.F("faltan {0}", PowerPhrases.Left(run - now)) : "";
    }

    private void Refresh()
    {
        var now = DateTime.Now;
        var plans = Schedules.Plans.OrderBy(p => PowerRules.NextRun(p, now) ?? DateTime.MaxValue).ToList();
        // Se actualiza en el lugar: así no se pierde el foco del teclado.
        foreach (var gone in Plans.Where(c => plans.All(p => p.Id != c.Id)).ToList()) Plans.Remove(gone);
        for (int i = 0; i < plans.Count; i++)
        {
            var card = Plans.FirstOrDefault(c => c.Id == plans[i].Id);
            if (card is null) Plans.Insert(i, card = new PlanCard(plans[i].Id));
            else if (Plans.IndexOf(card) != i) Plans.Move(Plans.IndexOf(card), i);
            card.Plan = plans[i];
            Times(card, now);
            if (plans[i].When != PowerWhen.Conditions) continue;
            var met = Schedules.ConditionsMet(card.Id);
            var states = plans[i].Conditions.Select((c, k) =>
            {
                var text = PowerPhrases.When(c);
                bool ok = k < met.Count && met[k];
                return (ok ? "✓ " : "• ") + text + " · " + L.T(ok ? "Se cumple" : "Esperando");
            }).ToList();
            if (!states.SequenceEqual(card.States))
            {
                card.States.Clear();
                foreach (var s in states) card.States.Add(s);
            }
        }
        OnPropertyChanged(nameof(HasPlans));
        OnPropertyChanged(nameof(HasNoPlans));
        OnPropertyChanged(nameof(CanCancelAll));
        _timer.IsEnabled = _visible && Plans.Count > 0;
        RefreshHistory();
    }

    // ---------------- programar ----------------

    private readonly List<Choice<PowerAction>> _allActions;
    /// <summary>Con «Cuando pase algo» no se ofrecen las que necesitan administrador.</summary>
    public List<Choice<PowerAction>> Actions => IsConditions ? _allActions.Where(a => !PowerRules.NeedsAdmin(a.Value)).ToList() : _allActions;
    public List<Choice<int>> Warnings { get; }
    /// <summary>Los próximos días; DateTime.MinValue es «la próxima vez que den esa hora».</summary>
    public List<Choice<DateTime>> Dates { get; private set; } = new();
    private DateTime _datesFrom;

    private void RefreshDates()
    {
        var today = DateTime.Today;
        if (today == _datesFrom) return;
        _datesFrom = today;
        var chosen = _date?.Value ?? DateTime.MinValue;
        Dates = new[] { new Choice<DateTime>(DateTime.MinValue, L.T("La próxima vez")) }
            .Concat(Enumerable.Range(0, 31).Select(i => today.AddDays(i))
                .Select(d => new Choice<DateTime>(d, d == today ? L.T("Hoy") : d == today.AddDays(1) ? L.T("Mañana") : PowerPhrases.ShortDate(d)))).ToList();
        _date = Dates.FirstOrDefault(c => c.Value == chosen) ?? Dates[0];
        OnPropertyChanged(nameof(Dates));
        OnPropertyChanged(nameof(Date));
    }
    public string[] Hours { get; } = Enumerable.Range(0, 24).Select(h => h.ToString("00")).ToArray();
    public string[] MinuteSteps { get; } = Enumerable.Range(0, 12).Select(m => (m * 5).ToString("00")).ToArray();
    public ObservableCollection<DayChip> Days { get; } = new();
    public ObservableCollection<ConditionRow> Conditions { get; } = new();
    public ObservableCollection<Choice<PowerConditionKind>> Addable { get; } = new();
    public ObservableCollection<string> Processes { get; } = new();

    public RelayCommand<string> QuickCommand { get; }
    public RelayCommand EveryDayCommand { get; }
    public RelayCommand WeekDaysCommand { get; }
    public RelayCommand<Choice<PowerConditionKind>> AddConditionCommand { get; }
    public RelayCommand<ConditionRow> RemoveConditionCommand { get; }
    public RelayCommand AddCommand { get; }
    public RelayCommand TestCommand { get; }
    public RelayCommand<PlanCard> CancelCommand { get; }
    public RelayCommand CancelAllCommand { get; }

    private Choice<PowerAction> _action;
    public Choice<PowerAction> Action { get => _action; set { if (value is not null && Set(ref _action, value)) Update(); } }

    private int _whenIndex;
    public int WhenIndex
    {
        get => _whenIndex;
        set
        {
            if (value < 0 || value == _whenIndex) return;
            _whenIndex = value;
            if (IsConditions && PowerRules.NeedsAdmin(_action.Value)) _action = _allActions[0];
            OnPropertyChanged();
            OnPropertyChanged(nameof(Actions));
            OnPropertyChanged(nameof(Action));
            Update();
        }
    }
    private PowerWhen Mode => (PowerWhen)WhenIndex;
    public bool IsCountdown => Mode == PowerWhen.Countdown;
    public bool IsAt => Mode == PowerWhen.At;
    public bool IsWeekly => Mode == PowerWhen.Weekly;
    public bool IsConditions => Mode == PowerWhen.Conditions;
    public bool HasClock => IsAt || IsWeekly;
    public bool IsTimed => !IsConditions;

    private string _minutes = "60";
    public string Minutes { get => _minutes; set { if (Set(ref _minutes, value ?? "")) Update(); } }
    private string _hour, _minute;
    public string Hour { get => _hour; set { if (Set(ref _hour, value ?? "")) Update(); } }
    public string Minute { get => _minute; set { if (Set(ref _minute, value ?? "")) Update(); } }
    private Choice<DateTime> _date = null!;
    public Choice<DateTime> Date { get => _date; set { if (value is not null && Set(ref _date, value)) Update(); } }

    private bool _matchAll = true;
    public int MatchIndex { get => _matchAll ? 0 : 1; set { if (value < 0) return; _matchAll = value == 0; OnPropertyChanged(); Update(); } }
    public bool HasSeveralConditions => Conditions.Count > 1;
    public bool HasNoConditions => Conditions.Count == 0;

    private Choice<int> _warning;
    public Choice<int> WarningTime { get => _warning; set { if (value is not null && Set(ref _warning, value)) Update(); } }
    private bool _force, _wake;
    public bool Force { get => _force; set => Set(ref _force, value); }
    public bool Wake { get => _wake; set => Set(ref _wake, value); }
    private string _runBefore = "";
    public string RunBefore { get => _runBefore; set { if (Set(ref _runBefore, value ?? "")) Update(); } }
    public bool CanForce => Action.Value is PowerAction.Shutdown or PowerAction.FullShutdown or PowerAction.Restart or PowerAction.LogOff
        or PowerAction.SafeMode or PowerAction.SafeModeNetwork or PowerAction.Recovery or PowerAction.Firmware;
    public bool IsSafeAction => Action.Value is PowerAction.SafeMode or PowerAction.SafeModeNetwork;

    private void SetDays(Func<DayOfWeek, bool> on)
    {
        foreach (var d in Days) d.IsOn = on(d.Day);
    }

    private void RefreshAddable()
    {
        // Solo «se cierra un programa» tiene sentido repetido.
        Addable.Clear();
        foreach (var k in Enum.GetValues<PowerConditionKind>())
            if (k == PowerConditionKind.ProcessExit || Conditions.All(c => c.Kind != k))
                Addable.Add(new(k, L.T(ConditionRow.TitleOf(k))));
        OnPropertyChanged(nameof(HasSeveralConditions));
        OnPropertyChanged(nameof(HasNoConditions));
        Update();
    }

    /// <summary>Programas con ventana abiertos ahora.</summary>
    public void RefreshProcesses()
    {
        var names = new SortedSet<string>(StringComparer.CurrentCultureIgnoreCase);
        try
        {
            using var me = System.Diagnostics.Process.GetCurrentProcess();
            foreach (var p in System.Diagnostics.Process.GetProcesses())
                using (p)
                    try { if (p.Id != me.Id && p.MainWindowHandle != IntPtr.Zero) names.Add(p.ProcessName); }
                    catch { } // procesos que terminan o no se dejan consultar
        }
        catch (Exception ex) { Log.Warn($"Energía, procesos: {ex.Message}"); }
        Processes.Clear();
        foreach (var n in names) Processes.Add(n);
    }

    /// <summary>El plan tal como está el formulario, o el motivo por el que todavía no se puede armar.</summary>
    private (PowerPlan? Plan, string Error) Build(DateTime now)
    {
        var p = new PowerPlan
        {
            Action = Action.Value, When = Mode, WarnSeconds = WarningTime.Value,
            Force = Force && CanForce, WakeToRun = Wake && IsTimed, RunBefore = RunBefore.Trim().Trim('"'),
        };
        if (IsCountdown)
        {
            if (PowerPhrases.ParseMinutes(Minutes) is not { } m) return (null, L.T("Escribí cuántos minutos: por ejemplo 45, o 1:30."));
            p.At = now.AddMinutes(m);
        }
        if (HasClock)
        {
            if (!int.TryParse(Hour, out var h) || h is < 0 or > 23 || !int.TryParse(Minute, out var m) || m is < 0 or > 59)
                return (null, L.T("La hora no es válida."));
            p.Time = new TimeSpan(h, m, 0);
            if (IsAt)
            {
                if (Date.Value != DateTime.MinValue) p.At = Date.Value + p.Time;
                else p.At = now.Date + p.Time > now ? now.Date + p.Time : now.Date.AddDays(1) + p.Time;
            }
        }
        if (IsWeekly) p.Days = Days.Where(d => d.IsOn).Select(d => d.Day).ToList();
        if (IsConditions)
        {
            p.Conditions = Conditions.Select(c => c.Build()).ToList();
            p.MatchAll = _matchAll;
        }
        if (PowerRules.Validate(p, now) is { } invalid) return (null, L.T(invalid));
        return (p, "");
    }

    private string _summary = "", _notice = "";
    private bool _canAdd;
    public string Summary { get => _summary; private set => Set(ref _summary, value); }
    public bool CanAdd { get => _canAdd; private set { if (Set(ref _canAdd, value)) { OnPropertyChanged(nameof(HasError)); AddCommand?.RaiseCanExecuteChanged(); } } }
    public bool HasError => !CanAdd;
    public string Notice { get => _notice; private set { Set(ref _notice, value); OnPropertyChanged(nameof(HasNotice)); } }
    public bool HasNotice => Notice.Length > 0;

    private string _lastForm = "";
    private void Update()
    {
        var now = DateTime.Now;
        var (p, error) = Build(now);
        CanAdd = p is not null;
        Summary = p is null ? "⚠ " + error : PowerPhrases.Summary(p, now);
        // El «listo» de la última vez se borra cuando se cambia algo (no con el paso del reloj).
        var form = $"{Action.Value}{WhenIndex}{Minutes}{Hour}:{Minute}{Date.Value}{string.Concat(Days.Select(d => d.IsOn ? 1 : 0))}{Conditions.Count}";
        if (form != _lastForm) { _lastForm = form; Notice = ""; }
        foreach (var n in new[] { nameof(IsCountdown), nameof(IsAt), nameof(IsWeekly), nameof(IsConditions), nameof(HasClock), nameof(IsTimed), nameof(CanForce), nameof(IsSafeAction) })
            OnPropertyChanged(n);
    }

    private void Add()
    {
        var (p, _) = Build(DateTime.Now);
        if (p is null) { Update(); return; }
        if (IsSafeAction && !ConfirmSafe(p.Action == PowerAction.SafeModeNetwork)) return;
        var (ok, error) = Schedules.Add(p);
        Notice = ok
            ? error.Length == 0 ? "✓ " + L.T("Listo: quedó en «Programado ahora», arriba.") : "⚠ " + L.T(error)
            : "⚠ " + L.T(error);
    }

    // ---------------- ahora mismo y modo seguro ----------------

    public List<Choice<PowerAction>> NowActions { get; }
    public RelayCommand<Choice<PowerAction>> NowCommand { get; }
    public RelayCommand SafeRestartCommand { get; }
    public bool SafeNetwork { get; set; }
    public bool SafeOpenSpecs { get; set; } = true;

    private static bool ConfirmSafe(bool network) => System.Windows.MessageBox.Show(
        L.T(network ? "El equipo se va a reiniciar en modo seguro con red." : "El equipo se va a reiniciar en modo seguro.") + "\n\n"
        + L.T("Antes de seguir: vas a necesitar la contraseña de tu cuenta (el PIN suele no funcionar) y, si el disco tiene BitLocker, la clave de recuperación.") + "\n\n"
        + L.T("Guardá lo que tengas abierto. ¿Seguir?"),
        "SPECS OPTIMUS", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) == MessageBoxResult.Yes;

    private void SafeRestart()
    {
        if (IsSafeMode) return;
        PowerLock.Require(() =>
        {
            if (ConfirmSafe(SafeNetwork)) Schedules.RunNow(SafeNetwork ? PowerAction.SafeModeNetwork : PowerAction.SafeMode, openSpecs: SafeOpenSpecs);
        });
    }

    // ---------------- hibernación ----------------

    public bool NoHibernate { get; } = !PowerActionService.Supports(PowerAction.Hibernate);
    public string HibernateCommandText => "powercfg /h on";
    public RelayCommand CopyCommand { get; }
    private string _copied = "";
    public string Copied { get => _copied; private set { Set(ref _copied, value); OnPropertyChanged(nameof(HasCopied)); } }
    public bool HasCopied => Copied.Length > 0;

    // ---------------- mantener despierto ----------------

    public List<Choice<int>> AwakeTimes { get; }
    private Choice<int> _awakeTime;
    public Choice<int> AwakeTime { get => _awakeTime; set { if (value is not null) Set(ref _awakeTime, value); } }
    public bool AwakeScreen { get; set; }
    public RelayCommand AwakeCommand { get; }
    public bool IsAwake => Awake.Active;
    public bool IsNotAwake => !Awake.Active;
    public string AwakeButton => L.T(Awake.Active ? "Desactivar" : "Activar");
    public string AwakeStatus => !Awake.Active ? L.T("El equipo se suspende como siempre.")
        : (Awake.Until is { } u ? L.F("Activo hasta las {0}.", u.ToString("HH:mm")) : L.T("Activo hasta que lo desactives."))
          + (Awake.KeepScreenOn ? " " + L.T("La pantalla también queda encendida.") : "");

    private void RefreshAwake()
    {
        foreach (var n in new[] { nameof(IsAwake), nameof(IsNotAwake), nameof(AwakeButton), nameof(AwakeStatus) }) OnPropertyChanged(n);
    }

    // ---------------- historial ----------------

    public ObservableCollection<HistoryRow> History { get; } = new();
    public RelayCommand MoreCommand { get; }
    public bool HasNoHistory => History.Count == 0;
    public bool CanShowMore => !_moreHistory && Schedules.History.Count > 10;

    private void RefreshHistory()
    {
        var rows = Schedules.History.Take(_moreHistory ? 30 : 10).Select(h => new HistoryRow(
            h.Date.ToString("ddd dd/MM HH:mm", L.Culture).Replace(".", ""),
            L.T(PowerText.Name(h.Action)),
            (h.Origin.Length > 0 ? L.T(h.Origin) + " · " : "") + L.T(h.Result))).ToList();
        if (!rows.SequenceEqual(History))
        {
            History.Clear();
            foreach (var r in rows) History.Add(r);
        }
        OnPropertyChanged(nameof(HasNoHistory));
        OnPropertyChanged(nameof(CanShowMore));
    }
}
