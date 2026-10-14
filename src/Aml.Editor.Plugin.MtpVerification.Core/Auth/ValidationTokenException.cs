namespace Aml.Editor.Plugin.MtpVerification.Core.Auth;

/// <summary>
/// Thrown when the account authenticated successfully but is not entitled to validate — the
/// plan does not cover it, or the account's validation tokens are used up. Separate from
/// <see cref="AuthenticationException"/> because the remedy is a plan change, not a re-login.
/// </summary>
public class ValidationTokenException : Exception
{
    /// <summary>Creates the exception with a message written to be shown to the user directly.</summary>
    /// <param name="message">The entitlement problem, already worded for display.</param>
    public ValidationTokenException(string message) : base(message) { }
}
