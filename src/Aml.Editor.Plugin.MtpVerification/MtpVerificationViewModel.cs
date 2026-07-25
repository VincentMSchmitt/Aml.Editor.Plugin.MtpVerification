using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Aml.Editor.Plugin.MtpVerification.Core.Exceptions;
using Aml.Editor.Plugin.MtpVerification.Core.Models;
using Aml.Editor.Plugin.MtpVerification.Core.Services;

namespace Aml.Editor.Plugin.MtpVerification;

public enum StatusSeverity
{
    Info,
    Success,
    Error
}

public sealed record CredentialOutcome(bool Success, string Message);

public sealed class MtpVerificationViewModel : INotifyPropertyChanged
{
    private readonly IMtpContainerReader _reader;
    private readonly IValidationOrchestrator _orchestrator;
    private readonly ICredentialStore _credentials;
    private readonly ISemodiaAuthClient _authClient;
    private readonly Func<string?> _pickContainer;
    private readonly Func<string, string?> _openInEditor;

    private string? _containerPath;
    private string _statusText = "Open an MTP container to begin.";
    private StatusSeverity _statusSeverity = StatusSeverity.Info;
    private string? _contextLine;
    private bool _isBusy;
    private CancellationTokenSource? _cts;

    public MtpVerificationViewModel(
        IMtpContainerReader reader,
        IValidationOrchestrator orchestrator,
        ICredentialStore credentials,
        ISemodiaAuthClient authClient,
        Func<string?> pickContainer,
        Func<string, string?> openInEditor)
    {
        _reader = reader;
        _orchestrator = orchestrator;
        _credentials = credentials;
        _authClient = authClient;
        _pickContainer = pickContainer;
        _openInEditor = openInEditor;

        OpenCommand = new RelayCommand(Open);
        ValidateCommand = new AsyncRelayCommand(ValidateAsync, () => HasContainer);
        CancelCommand = new RelayCommand(() => _cts?.Cancel(), () => IsBusy);
    }

    public RelayCommand OpenCommand { get; }
    public AsyncRelayCommand ValidateCommand { get; }
    public RelayCommand CancelCommand { get; }

    public bool HasContainer => _containerPath is not null;

    public string StatusText { get => _statusText; private set => Set(ref _statusText, value); }
    public StatusSeverity StatusSeverity { get => _statusSeverity; private set => Set(ref _statusSeverity, value); }
    public string? ContextLine { get => _contextLine; private set => Set(ref _contextLine, value); }
    public bool IsBusy
    {
        get => _isBusy;
        private set { if (Set(ref _isBusy, value)) { ValidateCommand.RaiseCanExecuteChanged(); CancelCommand.RaiseCanExecuteChanged(); } }
    }

    private void SetStatus(string text, StatusSeverity severity)
    {
        StatusText = text;
        StatusSeverity = severity;
    }

    private void Open()
    {
        var path = _pickContainer();
        if (string.IsNullOrEmpty(path)) return;

        try
        {
            var ctx = _reader.Read(path);
            _containerPath = path;
            ContextLine = $"{ctx.ModuleName ?? "(unknown module)"} · CAEX {ctx.CaexVersion} · {ctx.AspectCount} aspects";

            string? editorError;
            try
            {
                var amlPath = _reader.ExtractEmbeddedAml(path);
                editorError = _openInEditor(amlPath);
            }
            catch (Exception ex)
            {
                editorError = ex.Message;
            }

            SetStatus(
                editorError is null
                    ? "Container loaded. Click Validate."
                    : $"Container loaded. Click Validate. (Editor: {editorError})",
                StatusSeverity.Info);

            ValidateCommand.RaiseCanExecuteChanged();
        }
        catch (ContainerFormatException ex)
        {
            SetStatus($"Could not read container: {ex.Message}", StatusSeverity.Error);
        }
    }

    public async Task<CredentialOutcome> SaveAndVerifyAsync(string email, string password)
    {
        try
        {
            _credentials.SetCredentials(new Credentials(email, password));
        }
        catch (Exception ex)
        {
            // Nothing was stored, so there is nothing to verify.
            return Outcome(false, $"Could not save credentials: {ex.Message}", StatusSeverity.Error);
        }

        _orchestrator.ResetSession();
        return await VerifyLoginAsync(email, password);
    }

    public Credentials? GetSavedCredentials() => _credentials.GetCredentials();

    public CredentialOutcome ClearCredentials()
    {
        try
        {
            _credentials.Clear();
        }
        catch (Exception ex)
        {
            return Outcome(false, $"Could not clear credentials: {ex.Message}", StatusSeverity.Error);
        }

        _orchestrator.ResetSession();
        return Outcome(true, "Signed out.", StatusSeverity.Info);
    }

    private async Task<CredentialOutcome> VerifyLoginAsync(string email, string password)
    {
        try
        {
            var jwt = await _authClient.LoginAsync(email, password, CancellationToken.None);
            var plan = await _authClient.GetPlanNameAsync(jwt, CancellationToken.None);
            return Outcome(true, $"Signed in — {plan} plan.", StatusSeverity.Success);
        }
        catch (AuthenticationException) { return Outcome(false, "Sign-in failed: invalid email or password.", StatusSeverity.Error); }
        catch (RemoteValidationException) { return Outcome(false, "Sign-in failed: could not reach the Semodia service. Please try again later.", StatusSeverity.Error); }
        catch (Exception) { return Outcome(false, "Sign-in failed: unexpected error.", StatusSeverity.Error); }
    }

    /// <summary>
    /// Sets the panel's status line and returns the same message to the caller, so the
    /// dialog and the panel behind it can never show different wording.
    /// </summary>
    private CredentialOutcome Outcome(bool success, string message, StatusSeverity severity)
    {
        SetStatus(message, severity);
        return new CredentialOutcome(success, message);
    }

    private async Task ValidateAsync()
    {
        if (_containerPath is null) return;
        _cts = new CancellationTokenSource();
        IsBusy = true;
        SetStatus("Running preflight and validating…", StatusSeverity.Info);
        try
        {
            var outcome = await _orchestrator.ValidateAsync(_containerPath, _cts.Token);
            if (outcome.PreflightBlocked)
            {
                SetStatus(
                    "Preflight failed: " + string.Join("; ",
                        outcome.Diagnostics.Where(d => d.Blocking).Select(d => d.Message)),
                    StatusSeverity.Error);
                return;
            }

            if (outcome.PdfBytes is null)
            {
                SetStatus($"Report {outcome.ReportId} submitted but not ready yet — click Validate again shortly.", StatusSeverity.Info);
                return;
            }

            var path = Path.Combine(Path.GetTempPath(), $"mtp-report-{outcome.ReportId}.pdf");
            await File.WriteAllBytesAsync(path, outcome.PdfBytes, _cts.Token);
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });

            SetStatus(
                outcome.IsRedacted
                    ? $"Report saved to: {path} (redacted — free plan)."
                    : $"Report saved to: {path}",
                StatusSeverity.Info);
        }
        catch (OperationCanceledException) { SetStatus("Validation cancelled.", StatusSeverity.Info); }
        catch (AuthenticationException ex) { SetStatus(ex.Message, StatusSeverity.Error); }
        catch (ValidationTokenException ex) { SetStatus(ex.Message, StatusSeverity.Error); }
        catch (RemoteValidationException ex) { SetStatus($"Server error: {ex.Message}", StatusSeverity.Error); }
        catch (Exception ex) { SetStatus($"Unexpected error: {ex.Message}", StatusSeverity.Error); }
        finally { IsBusy = false; _cts?.Dispose(); _cts = null; }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private bool Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (Equals(field, value)) return false;
        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        return true;
    }
}
