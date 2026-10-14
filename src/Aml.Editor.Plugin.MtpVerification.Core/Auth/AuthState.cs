namespace Aml.Editor.Plugin.MtpVerification.Core.Auth;

/// <summary>Where the plugin currently stands with the Semodia MTP Platform.</summary>
public enum AuthState
{
    /// <summary>No usable credentials are stored, so the user has yet to sign in.</summary>
    NoAccount,

    /// <summary>Signed in, with a token cached for the session.</summary>
    LoggedIn,

    /// <summary>A sign-in was attempted and failed; the reason is reported alongside this state.</summary>
    Error
}
