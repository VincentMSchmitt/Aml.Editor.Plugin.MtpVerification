using System.Text.Json.Serialization;

namespace Aml.Editor.Plugin.MtpVerification.Core.Auth;

public sealed class LoginRequestDto
{
    [JsonPropertyName("userMail")] public string UserMail { get; set; } = "";
    [JsonPropertyName("password")] public string Password { get; set; } = "";
}
