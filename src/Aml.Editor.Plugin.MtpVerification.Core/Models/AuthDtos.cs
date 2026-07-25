using System.Text.Json.Serialization;

namespace Aml.Editor.Plugin.MtpVerification.Core.Models;

public sealed class LoginRequestDto
{
    [JsonPropertyName("userMail")] public string UserMail { get; set; } = "";
    [JsonPropertyName("password")] public string Password { get; set; } = "";
}

public sealed class PlanNameDto
{
    [JsonPropertyName("name")] public string? Name { get; set; }
}

public sealed class LoginResponseDto
{
    [JsonPropertyName("token")] public string? Token { get; set; }
    [JsonPropertyName("emailConfirmed")] public bool EmailConfirmed { get; set; }
}
