using System.Text.Json.Serialization;

namespace Aml.Editor.Plugin.MtpVerification.Core.Auth;

/// <summary>
/// The response body of the Semodia MTP Platform's login call. Both members are nullable or
/// default-valued because a rejected login still returns a well-formed body.
/// </summary>
public sealed class LoginResponseDto
{
    /// <summary>The bearer JWT for subsequent calls, or null when the login was refused.</summary>
    [JsonPropertyName("token")] public string? Token { get; set; }

    /// <summary>
    /// Whether the account's email address has been confirmed. A token issued to an unconfirmed
    /// account is not usable for validation, so this is checked separately from <see cref="Token"/>.
    /// </summary>
    [JsonPropertyName("emailConfirmed")] public bool EmailConfirmed { get; set; }
}
