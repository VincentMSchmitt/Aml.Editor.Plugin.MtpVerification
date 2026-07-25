using Aml.Editor.Plugin.MtpVerification.Core.Models;

namespace Aml.Editor.Plugin.MtpVerification.Core.Services;

public interface ICredentialStore
{
    Credentials? GetCredentials();
    void SetCredentials(Credentials credentials);
    void Clear();
}
