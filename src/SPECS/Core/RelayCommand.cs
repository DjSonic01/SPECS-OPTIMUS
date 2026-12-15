using System.Windows.Input;

namespace Specs.Core;

public sealed class RelayCommand : ICommand
{
    private readonly Action<object?> _execute;
    private readonly Func<object?, bool>? _canExecute;

    public RelayCommand(Action execute, Func<bool>? canExecute = null)
        : this(_ => execute(), canExecute is null ? null : _ => canExecute()) { }

    public RelayCommand(Action<object?> execute, Func<object?, bool>? canExecute = null)
    {
        _execute = execute;
        _canExecute = canExecute;
    }

    public event EventHandler? CanExecuteChanged;
    public bool CanExecute(object? parameter) => _canExecute?.Invoke(parameter) ?? true;
    public void Execute(object? parameter) => _execute(parameter);
    public void RaiseCanExecuteChanged()
        {
        var d = System.Windows.Application.Current?.Dispatcher;
        if (d is null || d.HasShutdownStarted) return;
        if (d.CheckAccess()) CanExecuteChanged?.Invoke(this, EventArgs.Empty);
        else d.BeginInvoke(() => CanExecuteChanged?.Invoke(this, EventArgs.Empty));
    }
}

public sealed class AsyncRelayCommand : ICommand
{
    private readonly Func<Task> _execute;
    private readonly Func<bool>? _canExecute;
    private bool _running;

    public AsyncRelayCommand(Func<Task> execute, Func<bool>? canExecute = null)
    {
        _execute = execute;
        _canExecute = canExecute;
    }

    public event EventHandler? CanExecuteChanged;
    public bool IsRunning => _running;
    public bool CanExecute(object? parameter) => !_running && (_canExecute?.Invoke() ?? true);

    public async void Execute(object? parameter)
    {
        if (_running) return;
        _running = true;
        RaiseCanExecuteChanged();
        try { await _execute(); }
        catch (Exception ex) { Log.Error("Command failed", ex); }
        finally
        {
            _running = false;
            RaiseCanExecuteChanged();
        }
    }

    public void RaiseCanExecuteChanged()
        {
        var d = System.Windows.Application.Current?.Dispatcher;
        if (d is null || d.HasShutdownStarted) return;
        if (d.CheckAccess()) CanExecuteChanged?.Invoke(this, EventArgs.Empty);
        else d.BeginInvoke(() => CanExecuteChanged?.Invoke(this, EventArgs.Empty));
    }
}

public sealed class RelayCommand<T> : ICommand
{
    private readonly Action<T?> _execute;
    public RelayCommand(Action<T?> execute) => _execute = execute;
    public event EventHandler? CanExecuteChanged { add { } remove { } }
    public bool CanExecute(object? parameter) => true;
    public void Execute(object? parameter) => _execute(parameter is T t ? t : default);
}
