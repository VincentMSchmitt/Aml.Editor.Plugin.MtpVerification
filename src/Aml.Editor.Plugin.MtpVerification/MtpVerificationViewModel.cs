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
    public string? ContextLine { get => _contextLine; private set => Set(ref _contextLine, value); }
    public bool IsBusy
    {
        get => _isBusy;
        private set { if (Set(ref _isBusy, value)) { ValidateCommand.RaiseCanExecuteChanged(); CancelCommand.RaiseCanExecuteChanged(); } }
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

            StatusText = editorError is null
                ? "Container loaded. Click Validate."
                : $"Container loaded. Click Validate. (Editor: {editorError})";

            ValidateCommand.RaiseCanExecuteChanged();
        }
        catch (ContainerFormatException ex)
        {
            StatusText = $"Could not read container: {ex.Message}";
        }
    }

    public void SaveCredentials(string email, string password)
    {
        try
        {
            _credentials.SetCredentials(new Credentials(email, password));
        }
        catch (Exception ex) { StatusText = $"Could not save credentials: {ex.Message}"; return; }

        _orchestrator.ResetSession();
        _ = VerifyLoginAsync(email, password);
    }

    public Credentials? GetSavedCredentials() => _credentials.GetCredentials();

    public void ClearCredentials()
    {
        try
        {
            _credentials.Clear();
        }
        catch (Exception ex) { StatusText = $"Could not clear credentials: {ex.Message}"; return; }

        _orchestrator.ResetSession();
        StatusText = "Signed out.";
    }

    private async Task VerifyLoginAsync(string email, string password)
    {
        try
        {
            var jwt = await _authClient.LoginAsync(email, password, CancellationToken.None);
            var plan = await _authClient.GetPlanNameAsync(jwt, CancellationToken.None);
            StatusText = $"Signed in — {plan} plan.";
        }
        catch (Exception ex) { StatusText = $"Sign-in failed: {ex.Message}"; }
    }

    private async Task ValidateAsync()
    {
        if (_containerPath is null) return;
        _cts = new CancellationTokenSource();
        IsBusy = true;
        StatusText = "Running preflight and validating…";
        try
        {
            var outcome = await _orchestrator.ValidateAsync(_containerPath, _cts.Token);
            if (outcome.PreflightBlocked)
            {
                StatusText = "Preflight failed: " + string.Join("; ",
                    outcome.Diagnostics.Where(d => d.Blocking).Select(d => d.Message));
                return;
            }

            if (outcome.PdfBytes is null)
            {
                StatusText = $"Report {outcome.ReportId} submitted but not ready yet — click Validate again shortly.";
                return;
            }

            var path = Path.Combine(Path.GetTempPath(), $"mtp-report-{outcome.ReportId}.pdf");
            await File.WriteAllBytesAsync(path, outcome.PdfBytes, _cts.Token);
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });

            StatusText = outcome.IsRedacted
                ? $"Report saved to: {path} (redacted — free plan)."
                : $"Report saved to: {path}";
        }
        catch (OperationCanceledException) { StatusText = "Validation cancelled."; }
        catch (AuthenticationException ex) { StatusText = ex.Message; }
        catch (ValidationTokenException ex) { StatusText = ex.Message; }
        catch (RemoteValidationException ex) { StatusText = $"Server error: {ex.Message}"; }
        catch (Exception ex) { StatusText = $"Unexpected error: {ex.Message}"; }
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
