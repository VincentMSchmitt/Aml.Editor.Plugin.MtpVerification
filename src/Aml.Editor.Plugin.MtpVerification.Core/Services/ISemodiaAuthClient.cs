namespace Aml.Editor.Plugin.MtpVerification.Core.Services;

public interface ISemodiaAuthClient
{
    Task<string> LoginAsync(string email, string password, CancellationToken ct);
    Task<string> GetPlanNameAsync(string jwt, CancellationToken ct);
}
