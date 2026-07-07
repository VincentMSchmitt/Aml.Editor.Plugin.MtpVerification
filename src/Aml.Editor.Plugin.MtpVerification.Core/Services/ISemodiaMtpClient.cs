using Aml.Editor.Plugin.MtpVerification.Core.Models;

namespace Aml.Editor.Plugin.MtpVerification.Core.Services;

public interface ISemodiaMtpClient
{
    Task<ValidationResultDto> ValidateAsync(Stream container, string fileName, string apiKey, CancellationToken ct);
    Task<bool> VerifyKeyAsync(string apiKey, CancellationToken ct);
}
