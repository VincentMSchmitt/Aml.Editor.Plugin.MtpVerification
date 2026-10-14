namespace Aml.Editor.Plugin.MtpVerification.Core.Credentials;

/// <summary>
/// Decides whether a typed email/password pair is worth sending to the Semodia service.
/// Deliberately permissive — the server is the authority on whether an account exists,
/// so this only rejects empty fields and obviously malformed addresses. An email regex
/// would reject valid addresses and lock the user out of their own plugin.
/// </summary>
public static class CredentialInputValidator
{
    /// <summary>Whether this pair is worth a network round trip.</summary>
    /// <param name="email">The typed address; leading and trailing space is ignored.</param>
    /// <param name="password">The typed password. Only emptiness is checked, never strength.</param>
    /// <returns>False for an empty field or an address with no local or domain part.</returns>
    public static bool IsUsable(string? email, string? password)
    {
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
            return false;

        var trimmed = email.Trim();
        var at = trimmed.IndexOf('@');

        // at > 0 requires a local part; at < length - 1 requires a domain part.
        return at > 0 && at < trimmed.Length - 1;
    }
}
