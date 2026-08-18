using Aml.Editor.Plugin.MtpVerification.Core.Containers;

namespace Aml.Editor.Plugin.MtpVerification.Core.Validation;

public sealed record ValidationOutcome(
    bool PreflightBlocked,
    IReadOnlyList<Diagnostic> Diagnostics,
    string? ReportId,
    byte[]? PdfBytes,
    bool IsRedacted);

public interface IValidationOrchestrator
{
    Task<ValidationOutcome> ValidateAsync(string containerPath, CancellationToken ct);
    void ResetSession();
}
