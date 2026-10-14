using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using Aml.Editor.Plugin.MtpVerification.Core.Editor;
using Aml.Editor.Plugin.MtpVerification.Theming;
using MahApps.Metro.Controls;

namespace Aml.Editor.Plugin.MtpVerification.Views;

/// <summary>
/// The modal-feeling progress window shown while a validation runs. Disables its owner for the
/// duration and owns the <see cref="CancellationTokenSource"/> its Cancel button trips.
/// </summary>
public partial class ValidationProgressWindow : MetroWindow, IProgressSink
{
    private readonly CancellationTokenSource _cts = new();
    private bool _allowClose;

    /// <summary>Creates the window, themed to match the host editor.</summary>
    /// <param name="title">The heading shown above the status line.</param>
    public ValidationProgressWindow(string title)
    {
        InitializeComponent();
        ApplyHostTheme();
        TitleText.Text = title;
        StatusText.Text = "Starting…";
    }

    internal void ApplyHostTheme() => WindowTheming.ApplyHostTheme(this);

    /// <summary>
    /// Shows the window, runs <paramref name="work"/>, and closes again — whatever the
    /// outcome. The owner is disabled for the duration, which gives modal behaviour without
    /// ShowDialog's blocking call, and cancellation is entirely this window's business.
    /// <see cref="_cts"/> is disposed here, once, only after <paramref name="work"/> has
    /// actually unwound — never from a Closing handler, which can fire while the awaited
    /// task is still running (e.g. an external <see cref="ForceClose"/> on deactivation) and
    /// would otherwise dispose a token that in-flight code (such as repeated
    /// <c>Task.Delay(..., ct)</c> calls in a polling backoff) still holds a copy of.
    /// </summary>
    /// <typeparam name="T">What <paramref name="work"/> produces.</typeparam>
    /// <param name="work">The operation to run; it receives this window as its progress sink.</param>
    /// <returns>Whatever <paramref name="work"/> returned.</returns>
    public async Task<T> RunAsync<T>(Func<IProgressSink, CancellationToken, Task<T>> work)
    {
        var owner = Owner;
        var ownerWasEnabled = owner is not null && owner.IsEnabled;
        if (owner is not null) owner.IsEnabled = false;
        Show();
        try
        {
            return await work(this, _cts.Token);
        }
        finally
        {
            // Restore what was there before, not unconditionally true — if the owner was
            // already disabled by something else when this run started, this run should not
            // be the one that re-enables it.
            if (owner is not null) owner.IsEnabled = ownerWasEnabled;
            ForceClose();
            _cts.Dispose();
        }
    }

    /// <summary>
    /// Requests cancellation (same as pressing Cancel) and closes the window past the
    /// Closing guard. Does not dispose <see cref="_cts"/> — that happens only in
    /// <see cref="RunAsync{T}"/>'s <c>finally</c>, after the in-flight work has unwound.
    /// Safe to call more than once: this relies on WPF not re-raising <c>Closing</c> (and
    /// <c>Close()</c> being a no-op) for a window that is already closed.
    /// </summary>
    /// <returns>Nothing; the window is closed and its work cancelled.</returns>
    public void ForceClose()
    {
        _allowClose = true;
        Cancel();
        Close();
    }

    /// <inheritdoc />
    public void Report(string status) => Dispatcher.Invoke(() => StatusText.Text = status);

    private void OnCancelClick(object sender, RoutedEventArgs e) => Cancel();

    /// <summary>
    /// Closing the window is the same gesture as pressing Cancel: it requests cancellation
    /// and waits for the run to unwind, rather than leaving orphaned work behind a closed UI.
    /// When <see cref="_allowClose"/> is set (via <see cref="ForceClose"/>) the close is let
    /// through as-is — cancellation was already requested there, and disposal is left to
    /// <see cref="RunAsync{T}"/>.
    /// </summary>
    private void OnClosing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (_allowClose) return;

        e.Cancel = true;
        Cancel();
    }

    private void Cancel()
    {
        if (!_cts.IsCancellationRequested) _cts.Cancel();
        CancelButton.IsEnabled = false;
        StatusText.Text = "Cancelling…";
    }
}
