namespace Aml.Editor.Plugin.MtpVerification.Core.Auth;

/// <summary>Signs in to the Semodia MTP Platform and reports what the account is entitled to.</summary>
public interface ISemodiaAuthClient
{
    /// <summary>Exchanges an email and password for a bearer token.</summary>
    /// <param name="email">The account's email address.</param>
    /// <param name="password">The account's password.</param>
    /// <param name="ct">Cancels the request.</param>
    /// <returns>A JWT to send with subsequent calls.</returns>
    /// <exception cref="AuthenticationException">Refused, or the address is unconfirmed.</exception>
    Task<string> LoginAsync(string email, string password, CancellationToken ct);

    /// <summary>Reads the signed-in account's subscription plan.</summary>
    /// <param name="jwt">Bearer token from <see cref="LoginAsync"/>.</param>
    /// <param name="ct">Cancels the request.</param>
    /// <returns>The plan's display name.</returns>
    Task<string> GetPlanNameAsync(string jwt, CancellationToken ct);
}
