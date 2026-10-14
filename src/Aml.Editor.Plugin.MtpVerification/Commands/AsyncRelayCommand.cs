using System;
using System.Threading.Tasks;
using System.Windows.Input;

namespace Aml.Editor.Plugin.MtpVerification.Commands;

/// <summary>
/// An <see cref="ICommand"/> over an async delegate. Disables itself while the operation is in
/// flight, so a slow validation cannot be started twice from one click.
/// </summary>
public sealed class AsyncRelayCommand : ICommand
{
    private readonly Func<Task> _execute;
    private readonly Func<bool>? _canExecute;
    private bool _running;

    /// <summary>Creates a command over its delegates.</summary>
    /// <param name="execute">The async operation to run when invoked.</param>
    /// <param name="canExecute">Decides enablement. Null means enabled whenever idle.</param>
    public AsyncRelayCommand(Func<Task> execute, Func<bool>? canExecute = null)
    {
        _execute = execute;
        _canExecute = canExecute;
    }

    /// <summary>Whether the command is currently enabled — never while it is already running.</summary>
    /// <param name="parameter">WPF's command parameter; unused, enablement comes from the delegate.</param>
    /// <returns>True when idle and the guard allows it.</returns>
    public bool CanExecute(object? parameter) => !_running && (_canExecute?.Invoke() ?? true);

    /// <summary>
    /// Runs the command, holding it disabled until the operation finishes.
    /// <c>async void</c> is forced by <see cref="ICommand"/>'s signature.
    /// </summary>
    /// <param name="parameter">WPF's command parameter; unused.</param>
    public async void Execute(object? parameter)
    {
        _running = true;
        RaiseCanExecuteChanged();
        try { await _execute(); }
        finally { _running = false; RaiseCanExecuteChanged(); }
    }

    /// <inheritdoc />
    public event EventHandler? CanExecuteChanged;

    /// <summary>Tells WPF to re-query <see cref="CanExecute"/>.</summary>
    public void RaiseCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
}
