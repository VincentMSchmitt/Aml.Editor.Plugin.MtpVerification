using Aml.Editor.Plugin.MtpVerification.Core.Auth;
using Aml.Editor.Plugin.MtpVerification.Core.Containers;
using Aml.Editor.Plugin.MtpVerification.Core.Credentials;

namespace Aml.Editor.Plugin.MtpVerification.Core.Validation;

/// <summary>
/// Drives preflight, sign-in, submit and report polling in order, caching the token for the
/// session so a run of validations signs in once.
/// </summary>
public sealed class ValidationOrchestrator : IValidationOrchestrator
{
    private static readonly int[] ExportBackoffSeconds = { 0, 2, 3, 5, 8, 13 };

    private readonly ILocalPreflightValidator _preflight;
    private readonly ISemodiaAuthClient _authClient;
    private readonly ISemodiaMtpClient _client;
    private readonly ICredentialStore _credentials;
    private readonly Func<int, CancellationToken, Task> _delay;

    private string? _cachedJwt;
    private bool? _cachedIsRedacted;

    /// <summary>Creates the orchestrator over its collaborators.</summary>
    /// <param name="preflight">Runs the local checks that gate every submission.</param>
    /// <param name="authClient">Signs in and reports the account's plan.</param>
    /// <param name="client">Submits containers and fetches reports.</param>
    /// <param name="credentials">Supplies the stored email/password to sign in with.</param>
    /// <param name="delay">
    /// How to wait between poll attempts, as (seconds, token). Defaults to a real delay; tests
    /// pass a no-op so the backoff schedule is exercised without spending its wall-clock time.
    /// </param>
    public ValidationOrchestrator(
        ILocalPreflightValidator preflight,
        ISemodiaAuthClient authClient,
        ISemodiaMtpClient client,
        ICredentialStore credentials,
        Func<int, CancellationToken, Task>? delay = null)
    {
        _preflight = preflight;
        _authClient = authClient;
        _client = client;
        _credentials = credentials;
        _delay = delay ?? ((seconds, ct) => Task.Delay(TimeSpan.FromSeconds(seconds), ct));
    }

    /// <inheritdoc />
    public void ResetSession()
    {
        _cachedJwt = null;
        _cachedIsRedacted = null;
    }

    /// <inheritdoc />
    public async Task<ValidationOutcome> ValidateAsync(string containerPath, CancellationToken ct)
    {
        var preflight = _preflight.Validate(containerPath);
        if (preflight.HasBlockingErrors)
            return new ValidationOutcome(true, preflight.Diagnostics, null, null, false);

        // Fail fast on missing/bad credentials before doing any other work.
        await EnsureTokenAsync(ct).ConfigureAwait(false);

        var isRedacted = await TryIsRedactedAsync(ct).ConfigureAwait(false);
        var reportId = await WithAuthRetryAsync(
            jwt => DoValidateAsync(containerPath, jwt, ct), ct).ConfigureAwait(false);

        byte[]? pdf = null;
        foreach (var delaySeconds in ExportBackoffSeconds)
        {
            if (delaySeconds > 0) await _delay(delaySeconds, ct).ConfigureAwait(false);
            try
            {
                pdf = await WithAuthRetryAsync(
                    jwt => _client.ExportReportAsync(reportId, jwt, ct), ct).ConfigureAwait(false);
                break;
            }
            catch (ReportNotReadyException)
            {
                // not ready yet — keep polling within the backoff schedule
            }
        }

        return new ValidationOutcome(false, preflight.Diagnostics, reportId, pdf, isRedacted);
    }

    private async Task<string> DoValidateAsync(string containerPath, string jwt, CancellationToken ct)
    {
        using var stream = File.OpenRead(containerPath);
        return await _client.ValidateAsync(stream, Path.GetFileName(containerPath), jwt, ct)
                             .ConfigureAwait(false);
    }

    private async Task<bool> TryIsRedactedAsync(CancellationToken ct)
    {
        // Plan/redaction status is a property of the logged-in account, not of a single
        // validation run — fetch it once per JWT session and reuse it thereafter.
        if (_cachedIsRedacted is { } cached) return cached;

        try
        {
            var planName = await WithAuthRetryAsync(
                jwt => _authClient.GetPlanNameAsync(jwt, ct), ct).ConfigureAwait(false);
            var isRedacted = planName.Contains("free", StringComparison.OrdinalIgnoreCase);
            _cachedIsRedacted = isRedacted;
            return isRedacted;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // best-effort — a plan-name lookup failure must not block validation.
            // Deliberately leave _cachedIsRedacted unset so the next ValidateAsync call
            // (within the same JWT session) retries the lookup instead of treating this
            // transient failure as a confirmed "not redacted" for the rest of the session.
            return false;
        }
    }

    private async Task<string> EnsureTokenAsync(CancellationToken ct)
    {
        if (_cachedJwt is not null) return _cachedJwt;

        var creds = _credentials.Get();
        if (creds is null)
            throw new AuthenticationException("No Semodia login configured. Open Settings to sign in.");

        _cachedJwt = await _authClient.LoginAsync(creds.Email, creds.Password, ct).ConfigureAwait(false);
        return _cachedJwt;
    }

    private async Task<T> WithAuthRetryAsync<T>(Func<string, Task<T>> action, CancellationToken ct)
    {
        var jwt = await EnsureTokenAsync(ct).ConfigureAwait(false);
        try
        {
            return await action(jwt).ConfigureAwait(false);
        }
        catch (AuthenticationException)
        {
            _cachedJwt = null;
            _cachedIsRedacted = null; // new session — re-derive plan/redaction status
            var retryJwt = await EnsureTokenAsync(ct).ConfigureAwait(false);
            return await action(retryJwt).ConfigureAwait(false);
        }
    }
}
