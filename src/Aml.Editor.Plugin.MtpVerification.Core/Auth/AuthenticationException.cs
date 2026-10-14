namespace Aml.Editor.Plugin.MtpVerification.Core.Auth;

/// <summary>
/// Thrown when signing in to the Semodia MTP Platform fails — bad credentials, an unconfirmed
/// email address, or a login response carrying no token.
/// </summary>
public class AuthenticationException : Exception
{
    /// <summary>Creates the exception with a message written to be shown to the user directly.</summary>
    /// <param name="message">Why the sign-in did not succeed.</param>
    public AuthenticationException(string message) : base(message) { }
}
