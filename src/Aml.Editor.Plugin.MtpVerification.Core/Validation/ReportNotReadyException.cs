namespace Aml.Editor.Plugin.MtpVerification.Core.Validation;

/// <summary>
/// Thrown when a report has been accepted but is still being generated. This is an expected
/// step of the polling loop rather than a failure: the orchestrator catches it and retries on
/// its backoff schedule, and it only reaches the user if the schedule is exhausted.
/// </summary>
public class ReportNotReadyException : Exception
{
    /// <summary>The report being polled for, so a retry can ask about the same one.</summary>
    public string ReportId { get; }

    /// <summary>Creates the exception for a report the service has accepted but not yet finished.</summary>
    /// <param name="reportId">The id returned when the container was submitted.</param>
    public ReportNotReadyException(string reportId) : base($"Report {reportId} is not ready yet.")
        => ReportId = reportId;
}
