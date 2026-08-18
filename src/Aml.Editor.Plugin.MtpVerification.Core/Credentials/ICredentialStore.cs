namespace Aml.Editor.Plugin.MtpVerification.Core.Credentials;

/// <summary>
/// Persists one email/password pair outside the plugin's own settings file.
/// Declared in Core so flow logic can be tested with a fake; the only real
/// implementation is Windows-specific and lives in the Wpf package.
/// </summary>
public interface ICredentialStore
{
    /// <summary>Null when nothing is stored. Never throws.</summary>
    StoredCredential? Get();

    void Set(StoredCredential credential);

    /// <summary>Removes the stored credential. Succeeds silently when there is nothing to remove.</summary>
    void Clear();
}
