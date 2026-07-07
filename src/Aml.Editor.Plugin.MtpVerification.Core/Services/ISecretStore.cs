namespace Aml.Editor.Plugin.MtpVerification.Core.Services;

public interface ISecretStore
{
    string? GetApiKey();
    void SetApiKey(string apiKey);
    void Clear();
}
