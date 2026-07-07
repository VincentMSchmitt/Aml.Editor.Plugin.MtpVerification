using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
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
    private readonly ISecretStore _secrets;
    private readonly ISemodiaMtpClient _client;
    private readonly Func<string?> _pickContainer;

    private string? _containerPath;
    private string _statusText = "Open an MTP container to begin.";
    private string? _contextLine;
    private bool _isBusy;
    private CancellationTokenSource? _cts;

    public MtpVerificationViewModel(
        IMtpContainerReader reader,
        IValidationOrchestrator orchestrator,
        ISecretStore secrets,
        ISemodiaMtpClient client,
        Func<string?> pickContainer)
    {
        _reader = reader;
        _orchestrator = orchestrator;
        _secrets = secrets;
        _client = client;
        _pickContainer = pickContainer;

        OpenCommand = new RelayCommand(Open);
        ValidateCommand = new AsyncRelayCommand(ValidateAsync, () => HasContainer);
        CancelCommand = new RelayCommand(() => _cts?.Cancel(), () => IsBusy);
    }

    public ObservableCollection<ViolationRow> Violations { get; } = new();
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
            StatusText = "Container loaded. Click Validate.";
            Violations.Clear();
            ValidateCommand.RaiseCanExecuteChanged();
        }
        catch (ContainerFormatException ex)
        {
            StatusText = $"Could not read container: {ex.Message}";
        }
    }

    public void SaveKey(string apiKey)
    {
        _secrets.SetApiKey(apiKey);
        _ = VerifyKeyAsync(apiKey);
    }

    private async Task VerifyKeyAsync(string apiKey)
    {
        try
        {
            var ok = await _client.VerifyKeyAsync(apiKey, CancellationToken.None);
            StatusText = ok ? "API key verified." : "API key rejected by server.";
        }
        catch (Exception ex) { StatusText = $"Key check failed: {ex.Message}"; }
    }

    private async Task ValidateAsync()
    {
        if (_containerPath is null) return;
        _cts = new CancellationTokenSource();
        IsBusy = true;
        Violations.Clear();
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
            foreach (var row in outcome.Rows) Violations.Add(row);
            var s = outcome.Summary;
            StatusText = s.Total == 0
                ? "Validation passed — no violations."
                : $"{s.Total} findings — {s.Critical} critical, {s.Error} error, {s.Warning} warning.";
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
