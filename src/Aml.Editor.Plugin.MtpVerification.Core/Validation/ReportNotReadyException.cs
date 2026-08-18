namespace Aml.Editor.Plugin.MtpVerification.Core.Validation;

public class ReportNotReadyException : Exception
{
    public string ReportId { get; }

    public ReportNotReadyException(string reportId) : base($"Report {reportId} is not ready yet.")
        => ReportId = reportId;
}
