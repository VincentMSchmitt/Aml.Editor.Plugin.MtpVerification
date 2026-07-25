using Aml.Editor.Plugin.MtpVerification.Core.Models;
using Aml.Editor.Plugin.MtpVerification.Core.Services;

namespace Aml.Editor.Plugin.MtpVerification.Core.Tests.Fakes;

public sealed class InMemoryCredentialStore : ICredentialStore
{
    private Credentials? _credentials;
    public Credentials? GetCredentials() => _credentials;
    public void SetCredentials(Credentials credentials) => _credentials = credentials;
    public void Clear() => _credentials = null;
}
