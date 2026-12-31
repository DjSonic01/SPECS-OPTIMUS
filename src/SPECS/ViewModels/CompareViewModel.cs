using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using Specs.Core;
using Specs.Models;
using Specs.Services;

namespace Specs.ViewModels;

/// <summary>Una comparación en la lista.</summary>
public sealed class CompareItem
{
    public CompareItem(Comparison data, Action<CompareItem> show, Func<CompareItem, Task> measure, Action<CompareItem> delete, Func<bool> idle)
    {
        Data = data;
        ShowCommand = new RelayCommand(() => show(this), () => Data.After is not null);
        MeasureCommand = new AsyncRelayCommand(() => measure(this), idle);
        DeleteCommand = new RelayCommand(() => delete(this), idle);
    }

    public Comparison Data { get; }
    public string Date => Data.Before!.Date.ToString("g", L.Culture);
    public string Note => Data.Note.Length > 0 ? Data.Note : L.T("Sin nota");
    public string State => Data.After is { } a ? L.F("Después medido el {0}", a.Date.ToString("g", L.Culture)) : L.T("Falta medir el después");
    public bool HasResult => Data.After is not null;
    public string MeasureText => Data.After is null ? L.T("Medir el después") : L.T("Volver a medir el después");
    public string ShowName => L.F("Ver la comparación del {0}: {1}", Date, Note);
    public string MeasureName => L.F("{0}: {1}, {2}", MeasureText, Date, Note);
    public string DeleteName => L.F("Borrar la comparación del {0}: {1}", Date, Note);
    public RelayCommand ShowCommand { get; }
    public AsyncRelayCommand MeasureCommand { get; }
    public RelayCommand DeleteCommand { get; }
}

public sealed class CompareLine
{
    public string Name { get; init; } = "";
    public string Before { get; init; } = "";
    public string After { get; init; } = "";
    public string Change { get; init; } = "";
    public string Verdict { get; init; } = "";
    public string ColorKey { get; init; } = "TextDimBrush";
    public string Spoken => L.F("{0}: antes {1}, después {2}, {3}", Name, Before, After, Verdict);
}

/// <summary>«Antes y después», dentro de Pruebas de rendimiento.</summary>
public sealed class CompareViewModel : ObservableObject
{
    private const int IdleSeconds = 30;

    private readonly BenchmarkViewModel _bench;
    private readonly LiveMonitorViewModel _live;
    private readonly Func<string, string> _diskModel;
    private readonly List<Comparison> _list;
    private readonly object _idleKey = new(), _pausedKey = new();
    private CancellationTokenSource? _cancel;
    private Comparison? _shown;
    private string _note = "", _status = "", _conclusion = "", _resultTitle = "", _missing = "";

    public CompareViewModel(BenchmarkViewModel bench, LiveMonitorViewModel live, Func<string, string> diskModel)
    {
        _bench = bench;
        _live = live;
        _diskModel = diskModel;
        _list = CompareStore.Load();
        MarkCommand = new AsyncRelayCommand(MarkAsync, () => !_bench.IsRunning);
        CancelCommand = new RelayCommand(() => _cancel?.Cancel(), () => IsMeasuring);
        DeleteAllCommand = new RelayCommand(DeleteAll, () => !_bench.IsRunning);
        Rebuild();
        Show(_list.FirstOrDefault(c => c.After is not null));
    }

    public ObservableCollection<CompareItem> Items { get; } = new();
    public ObservableCollection<CompareLine> Lines { get; } = new();
    public ObservableCollection<string> Warnings { get; } = new();
    public AsyncRelayCommand MarkCommand { get; }
    public RelayCommand CancelCommand { get; }
    public RelayCommand DeleteAllCommand { get; }

    /// <summary>La nota de la comparación que se va a marcar.</summary>
    public string Note { get => _note; set => Set(ref _note, value); }
    public string Status { get => _status; private set => Set(ref _status, value); }
    public bool IsMeasuring => _cancel is not null;
    public bool HasItems => Items.Count > 0;
    public bool HasResult => _shown is not null;
    public bool HasWarnings => Warnings.Count > 0;
    public string ResultTitle { get => _resultTitle; private set => Set(ref _resultTitle, value); }
    public string Conclusion { get => _conclusion; private set => Set(ref _conclusion, value); }
    /// <summary>Por qué faltan las temperaturas ("" si están).</summary>
    public string Missing { get => _missing; private set => Set(ref _missing, value); }

    /// <summary>Cambió si hay otra prueba en curso.</summary>
    public void Refresh()
    {
        MarkCommand.RaiseCanExecuteChanged();
        CancelCommand.RaiseCanExecuteChanged();
        DeleteAllCommand.RaiseCanExecuteChanged();
        foreach (var item in Items)
        {
            item.MeasureCommand.RaiseCanExecuteChanged();
            item.DeleteCommand.RaiseCanExecuteChanged();
        }
    }

    // ---------------- medir ----------------

    private Task MarkAsync() => RunAsync(_bench.SelectedDrive, snapshot =>
    {
        var item = new Comparison { Note = CompareRules.CleanNote(Note), Before = snapshot };
        CompareRules.Add(_list, item);
        Note = "";
        Show(null);
        return L.T("Listo el antes. Hacé el cambio y después elegí «Medir el después».");
    });

    private Task MeasureAfterAsync(CompareItem item)
    {
        // en la misma unidad que el antes; si ya no está, en la elegida (y se avisa que no es pareja)
        var drive = _bench.Drives.FirstOrDefault(d => string.Equals(d, item.Data.Before!.Drive, StringComparison.OrdinalIgnoreCase)) ?? _bench.SelectedDrive;
        return RunAsync(drive, snapshot =>
        {
            item.Data.After = snapshot;
            Show(item.Data);
            return L.T("Listo el después.");
        });
    }

    private async Task RunAsync(string drive, Func<Snapshot, string> done)
    {
        if (_bench.IsRunning) return;
        _cancel = new CancellationTokenSource();
        var token = _cancel.Token;
        _bench.IsRunning = true;
        OnPropertyChanged(nameof(IsMeasuring));
        try
        {
            var snapshot = await TakeAsync(drive, token);
            token.ThrowIfCancellationRequested();
            var message = done(snapshot);
            Status = CompareStore.Save(_list) ? message : L.T("No se pudo guardar la comparación.");
            Rebuild();
        }
        catch (Exception ex) when (token.IsCancellationRequested)
        {
            Log.Info($"Antes y después cancelado ({ex.GetType().Name}).");
            Status = L.T("Se canceló. No se guardó nada.");
        }
        catch (Exception ex)
        {
            Log.Error("Antes y después", ex);
            Status = L.F("No se pudo medir: {0}", ex.Message);
        }
        finally
        {
            _cancel.Dispose();
            _cancel = null;
            _bench.IsRunning = false;
            OnPropertyChanged(nameof(IsMeasuring));
            Refresh();
        }
    }

    private async Task<Snapshot> TakeAsync(string drive, CancellationToken ct)
    {
        var s = new Snapshot { Date = DateTime.Now, Drive = drive, DiskModel = _diskModel(drive) };
        try { s.DiskBytes = new DriveInfo(drive).TotalSize; } catch (Exception ex) { Log.Warn($"Antes y después, unidad: {ex.Message}"); }
        try
        {
            var power = System.Windows.Forms.SystemInformation.PowerStatus.PowerLineStatus;
            if (power != System.Windows.Forms.PowerLineStatus.Unknown) s.OnBattery = power == System.Windows.Forms.PowerLineStatus.Offline;
        }
        catch (Exception ex) { Log.Warn($"Antes y después, batería: {ex.Message}"); }

        await IdleAsync(s, ct);

        Status = L.T("Paso 2 de 4: prueba de CPU…");
        var cpu = await CpuBenchmarkService.RunAsync(null, ct);
        (s.CpuSingle, s.CpuMulti) = (cpu.SingleCoreScore, cpu.MultiCoreScore);

        ct.ThrowIfCancellationRequested();
        Status = L.T("Paso 3 de 4: prueba de RAM…");
        var ram = await RamBenchmarkService.RunAsync(null, ct);
        (s.RamRead, s.RamWrite, s.RamCopy, s.RamLatency) = (ram.ReadBandwidthGBps, ram.WriteBandwidthGBps, ram.CopyBandwidthGBps, ram.LatencyNs);

        ct.ThrowIfCancellationRequested();
        Status = L.F("Paso 4 de 4: prueba de almacenamiento en {0}…", drive);
        var disk = await DiskBenchmarkService.RunAsync(drive, null, ct);
        (s.SeqRead, s.SeqWrite, s.RndRead, s.RndWrite) = (disk.SeqReadMBps, disk.SeqWriteMBps, disk.RndReadMBps, disk.RndWriteMBps);
        return s;
    }

    /// <summary>30 segundos sin hacer nada, anotando uso y temperatura del procesador.</summary>
    private async Task IdleAsync(Snapshot s, CancellationToken ct)
    {
        var use = new List<double>();
        var temp = new List<double>();
        int samples = 0;
        void Sample(LiveSample x)
        {
            if (samples++ == 0) return;   // la primera todavía ve el clic en el botón
            use.Add(x.CpuPercent);
            if (x.CpuTempC is { } t) temp.Add(t);
        }
        _live.Sampled += Sample;
        _live.Subscribe(_idleKey);
        _live.Subscribe(_pausedKey, LiveNeed.Background);   // con el monitor en pausa también llegan muestras
        try
        {
            for (int left = IdleSeconds; left > 0; left--)
            {
                Status = L.F("Paso 1 de 4: midiendo en reposo, quedan {0} s. No toques el equipo.", left);
                await Task.Delay(1000, ct);
            }
        }
        finally
        {
            _live.Sampled -= Sample;
            _live.Unsubscribe(_idleKey);
            _live.Unsubscribe(_pausedKey);
        }
        s.IdleCpu = use.Count > 0 ? use.Average() : null;
        s.IdleTemp = temp.Count > 0 ? temp.Average() : null;
    }

    // ---------------- lista y resultado ----------------

    private void Rebuild()
    {
        Items.Clear();
        foreach (var c in _list) Items.Add(new CompareItem(c, i => Show(i.Data), MeasureAfterAsync, Delete, () => !_bench.IsRunning));
        OnPropertyChanged(nameof(HasItems));
    }

    private void Delete(CompareItem item)
    {
        if (System.Windows.MessageBox.Show(L.F("¿Borrar la comparación del {0}: {1}?", item.Date, item.Note), "SPECS OPTIMUS",
                MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
        _list.Remove(item.Data);
        CompareStore.Save(_list);
        if (ReferenceEquals(_shown, item.Data)) Show(null);
        Rebuild();
    }

    private void DeleteAll()
    {
        if (System.Windows.MessageBox.Show(L.T("¿Borrar todas las comparaciones? No se puede deshacer."), "SPECS OPTIMUS",
                MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
        _list.Clear();
        CompareStore.Save(_list);
        Show(null);
        Rebuild();
        Status = "";
    }

    private void Show(Comparison? c)
    {
        _shown = c?.After is null ? null : c;
        Lines.Clear();
        Warnings.Clear();
        Missing = "";
        if (_shown is { Before: { } before, After: { } after } shown)
        {
            var differences = CompareRules.Differences(before, after);
            foreach (var d in differences) Lines.Add(Line(d));
            foreach (var u in CompareRules.Conditions(before, after)) Warnings.Add(Warning(u));
            ResultTitle = shown.Note.Length > 0 ? shown.Note : L.F("Comparación del {0}", before.Date.ToString("g", L.Culture));
            var (outcome, better, worse, total) = CompareRules.Conclude(differences);
            Conclusion = outcome switch
            {
                Outcome.Same => L.T("No se ve un cambio apreciable."),
                Outcome.Better => L.F("Después salió mejor: {0} de {1} medidas mejoraron y ninguna empeoró.", better, total),
                Outcome.Worse => L.F("Después salió peor: {0} de {1} medidas empeoraron y ninguna mejoró.", worse, total),
                Outcome.Mixed => L.F("Hay de todo: {0} medidas mejoraron y {1} empeoraron, de {2}.", better, worse, total),
                _ => L.T("No hay medidas para comparar."),
            };
            if (before.IdleTemp is null || after.IdleTemp is null)
                Missing = SafeMode.Active ? L.T("En modo seguro no se miden las temperaturas.") : L.T("No se pudo leer la temperatura del procesador: se compara sin ella.");
        }
        OnPropertyChanged(nameof(HasResult));
        OnPropertyChanged(nameof(HasWarnings));
    }

    private static string Warning(Uneven u) => u switch
    {
        Uneven.OtherDisk => L.T("La prueba de almacenamiento no se hizo en el mismo disco."),
        Uneven.PowerSource => L.T("Una vez se midió con batería y la otra con el cargador."),
        Uneven.BusyBefore => L.T("El equipo no estaba en reposo: había más de 15 % de uso antes de las pruebas."),
        _ => L.T("La temperatura de partida fue muy distinta."),
    };

    private static CompareLine Line(Difference d)
    {
        string Value(double v) => d.Measure switch
        {
            Measure.CpuSingle or Measure.CpuMulti => L.F("{0:N0} puntos", v),
            Measure.RamRead or Measure.RamWrite or Measure.RamCopy => L.F("{0:0.0} GB/s", v),
            Measure.RamLatency => L.F("{0:0} ns", v),
            Measure.IdleTemp => L.F("{0:0} °C", v),
            Measure.IdleCpu => L.F("{0:0} %", v),
            _ => Format.MbPerSec(v),
        };
        return new CompareLine
        {
            Name = L.T(d.Measure switch
            {
                Measure.CpuSingle => "CPU, un núcleo", Measure.CpuMulti => "CPU, multinúcleo",
                Measure.RamRead => "RAM, lectura", Measure.RamWrite => "RAM, escritura", Measure.RamCopy => "RAM, copia", Measure.RamLatency => "RAM, latencia",
                Measure.SeqRead => "Lectura secuencial", Measure.SeqWrite => "Escritura secuencial",
                Measure.RndRead => "Lectura aleatoria 4K", Measure.RndWrite => "Escritura aleatoria 4K",
                Measure.IdleTemp => "Temperatura en reposo", _ => "Uso en reposo",
            }),
            Before = Value(d.Before),
            After = Value(d.After),
            Change = d.Measure switch
            {
                Measure.IdleTemp => L.F("{0:+0;-0;0} °C", d.Change),
                Measure.IdleCpu => L.F("{0:+0;-0;0} puntos", d.Change),
                _ => L.F("{0:+0;-0;0} %", d.Change),
            },
            Verdict = L.T(d.Verdict switch { Verdict.Better => "Mejoró", Verdict.Worse => "Empeoró", _ => "Sin cambio apreciable" }),
            ColorKey = d.Verdict switch { Verdict.Better => "SevExcellentBrush", Verdict.Worse => "SevWarningBrush", _ => "TextDimBrush" },
        };
    }
}
