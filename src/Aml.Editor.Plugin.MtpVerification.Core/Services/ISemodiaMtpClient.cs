namespace Aml.Editor.Plugin.MtpVerification.Core.Services;

public interface ISemodiaMtpClient
{
    Task<string> ValidateAsync(Stream container, string fileName, string jwt, CancellationToken ct);
    Task<byte[]> ExportReportAsync(string reportId, string jwt, CancellationToken ct);
}
