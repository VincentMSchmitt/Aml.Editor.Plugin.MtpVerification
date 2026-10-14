namespace Aml.Editor.Plugin.MtpVerification.Core.Validation;

/// <summary>The Semodia MTP Platform's validation endpoints: submit a container, fetch its report.</summary>
public interface ISemodiaMtpClient
{
    /// <summary>Submits a container for validation.</summary>
    /// <param name="container">The container's bytes. The caller owns and disposes the stream.</param>
    /// <param name="fileName">File name to send with the upload; shown in the platform's own UI.</param>
    /// <param name="jwt">Bearer token from <see cref="Auth.ISemodiaAuthClient.LoginAsync"/>.</param>
    /// <param name="ct">Cancels the request.</param>
    /// <returns>The report id to poll with <see cref="ExportReportAsync"/>.</returns>
    /// <exception cref="RemoteValidationException">The service refused the container or named no report.</exception>
    Task<string> ValidateAsync(Stream container, string fileName, string jwt, CancellationToken ct);

    /// <summary>Fetches a finished report as a PDF.</summary>
    /// <param name="reportId">The id returned by <see cref="ValidateAsync"/>.</param>
    /// <param name="jwt">Bearer token for the same account that submitted the container.</param>
    /// <param name="ct">Cancels the request.</param>
    /// <returns>The report's PDF bytes.</returns>
    /// <exception cref="ReportNotReadyException">Still being generated — retry on a backoff schedule.</exception>
    /// <exception cref="RemoteValidationException">The service failed the request outright.</exception>
    Task<byte[]> ExportReportAsync(string reportId, string jwt, CancellationToken ct);
}
