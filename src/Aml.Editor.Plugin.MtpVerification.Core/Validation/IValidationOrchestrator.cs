using Aml.Editor.Plugin.MtpVerification.Core.Containers;

namespace Aml.Editor.Plugin.MtpVerification.Core.Validation;

/// <summary>
/// The result of one validation run, whether it reached the platform or was stopped locally.
/// </summary>
/// <param name="PreflightBlocked">
/// True when local preflight refused the container and nothing was submitted. The remaining
/// members then describe only what preflight found.
/// </param>
/// <param name="Diagnostics">Every preflight finding, blocking or not.</param>
/// <param name="ReportId">The platform's report id, or null when nothing was submitted.</param>
/// <param name="PdfBytes">The report PDF, or null when none was produced or polling gave up.</param>
/// <param name="IsRedacted">
/// True when the plan the account is on limits the report's detail, so the PDF is partial rather
/// than a full result. Worth telling the user, since the omissions are not the container's fault.
/// </param>
public sealed record ValidationOutcome(
    bool PreflightBlocked,
    IReadOnlyList<Diagnostic> Diagnostics,
    string? ReportId,
    byte[]? PdfBytes,
    bool IsRedacted);

/// <summary>
/// Runs the whole validation pipeline: preflight, sign-in, submit, then poll for the report on a
/// fixed backoff schedule. Kept behind an interface so the controller's flow can be tested with
/// no network.
/// </summary>
public interface IValidationOrchestrator
{
    /// <summary>Validates one container end to end.</summary>
    /// <param name="containerPath">Full path to the container to submit.</param>
    /// <param name="ct">Cancels preflight, the upload, and the polling loop.</param>
    /// <returns>What the run produced; check <see cref="ValidationOutcome.PreflightBlocked"/> first.</returns>
    Task<ValidationOutcome> ValidateAsync(string containerPath, CancellationToken ct);

    /// <summary>
    /// Drops the cached token so the next run signs in again. Called when credentials change,
    /// so a stale token is never sent after the user edits their sign-in.
    /// </summary>
    void ResetSession();
}
