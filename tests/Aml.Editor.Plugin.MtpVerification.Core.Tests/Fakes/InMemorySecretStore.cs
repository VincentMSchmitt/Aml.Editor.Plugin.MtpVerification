using Aml.Editor.Plugin.MtpVerification.Core.Services;

namespace Aml.Editor.Plugin.MtpVerification.Core.Tests.Fakes;

public sealed class InMemorySecretStore : ISecretStore
{
    private string? _key;
    public string? GetApiKey() => _key;
    public void SetApiKey(string apiKey) => _key = apiKey;
    public void Clear() => _key = null;
}
