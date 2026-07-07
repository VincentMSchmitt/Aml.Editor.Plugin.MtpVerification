using Aml.Editor.Plugin.MtpVerification.Core.Models;

namespace Aml.Editor.Plugin.MtpVerification.Core.Services;

public sealed record ValidationOutcome(
    bool PreflightBlocked,
    IReadOnlyList<Diagnostic> Diagnostics,
    IReadOnlyList<ViolationRow> Rows,
    ValidationSummary Summary);

public interface IValidationOrchestrator
{
    Task<ValidationOutcome> ValidateAsync(string containerPath, CancellationToken ct);
}
