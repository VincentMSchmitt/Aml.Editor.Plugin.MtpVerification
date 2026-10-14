using System;
using System.Windows.Input;

namespace Aml.Editor.Plugin.MtpVerification.Commands;

/// <summary>
/// An <see cref="ICommand"/> over a plain delegate pair. Enablement is pull-based: WPF asks
/// <see cref="CanExecute"/>, and <see cref="RaiseCanExecuteChanged"/> is what prompts it to ask
/// again after the controller's state moves.
/// </summary>
public sealed class RelayCommand : ICommand
{
    private readonly Action _execute;
    private readonly Func<bool>? _canExecute;

    /// <summary>Creates a command over its delegates.</summary>
    /// <param name="execute">Runs when the command is invoked.</param>
    /// <param name="canExecute">Decides enablement. Null means always enabled.</param>
    public RelayCommand(Action execute, Func<bool>? canExecute = null)
    {
        _execute = execute;
        _canExecute = canExecute;
    }

    /// <summary>Whether the command is currently enabled.</summary>
    /// <param name="parameter">WPF's command parameter; unused, enablement comes from the delegate.</param>
    /// <returns>True when there is no guard, or the guard allows it.</returns>
    public bool CanExecute(object? parameter) => _canExecute?.Invoke() ?? true;

    /// <summary>Runs the command.</summary>
    /// <param name="parameter">WPF's command parameter; unused.</param>
    public void Execute(object? parameter) => _execute();

    /// <inheritdoc />
    public event EventHandler? CanExecuteChanged;

    /// <summary>Tells WPF to re-query <see cref="CanExecute"/>.</summary>
    public void RaiseCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
}
