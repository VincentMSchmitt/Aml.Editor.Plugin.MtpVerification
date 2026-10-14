using System.Text.Json.Serialization;

namespace Aml.Editor.Plugin.MtpVerification.Core.Auth;

/// <summary>
/// The request body of the Semodia MTP Platform's login call. The JSON property names are the
/// wire contract and must not be renamed to match C# casing.
/// </summary>
public sealed class LoginRequestDto
{
    /// <summary>The account's email address, sent as <c>userMail</c>.</summary>
    [JsonPropertyName("userMail")] public string UserMail { get; set; } = "";

    /// <summary>The account's password, sent in the clear inside the TLS request body.</summary>
    [JsonPropertyName("password")] public string Password { get; set; } = "";
}
