using System.Text.Json.Serialization;

namespace Aml.Editor.Plugin.MtpVerification.Core.Auth;

public sealed class LoginResponseDto
{
    [JsonPropertyName("token")] public string? Token { get; set; }
    [JsonPropertyName("emailConfirmed")] public bool EmailConfirmed { get; set; }
}
