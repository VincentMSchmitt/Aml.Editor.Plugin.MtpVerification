using Aml.Editor.Plugin.MtpVerification.Core.Credentials;

namespace Aml.Editor.Plugin.MtpVerification.Core.Tests.Fakes;

public sealed class InMemoryCredentialStore : ICredentialStore
{
    private StoredCredential? _credentials;
    public StoredCredential? Get() => _credentials;
    public void Set(StoredCredential credential) => _credentials = credential;
    public void Clear() => _credentials = null;
}
