using Aml.Editor.Plugin.MtpVerification.Core.Models;

namespace Aml.Editor.Plugin.MtpVerification.Core.Services;

public interface IValidationReportMapper
{
    (IReadOnlyList<ViolationRow> Rows, ValidationSummary Summary) Map(ValidationResultDto dto);
}
