namespace Aml.Editor.Plugin.MtpVerification.Core.Validation;

public interface ISemodiaMtpClient
{
    Task<string> ValidateAsync(Stream container, string fileName, string jwt, CancellationToken ct);
    Task<byte[]> ExportReportAsync(string reportId, string jwt, CancellationToken ct);
}
