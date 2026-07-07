using Aml.Editor.Plugin.MtpVerification.Core.Models;

namespace Aml.Editor.Plugin.MtpVerification.Core.Services;

public sealed class ValidationReportMapper : IValidationReportMapper
{
    public (IReadOnlyList<ViolationRow> Rows, ValidationSummary Summary) Map(ValidationResultDto dto)
    {
        var rows = (dto.DetectedViolations ?? new List<ViolationDto>())
            .Select(v => new ViolationRow(
                SeverityParser.Parse(v.Severity),
                Part: string.Empty,
                RuleId: v.RuleId ?? string.Empty,
                ObjectName: v.RelatedObject?.Name ?? string.Empty,
                Message: v.Message ?? string.Empty))
            .ToList();

        var summary = new ValidationSummary(
            Information: rows.Count(r => r.Severity == Severity.Information),
            Recommendation: rows.Count(r => r.Severity == Severity.Recommendation),
            Warning: rows.Count(r => r.Severity == Severity.Warning),
            Error: rows.Count(r => r.Severity == Severity.Error),
            Critical: rows.Count(r => r.Severity == Severity.Critical));

        return (rows, summary);
    }
}
