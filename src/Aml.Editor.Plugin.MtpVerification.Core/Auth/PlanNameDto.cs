using System.Text.Json.Serialization;

namespace Aml.Editor.Plugin.MtpVerification.Core.Auth;

public sealed class PlanNameDto
{
    [JsonPropertyName("name")] public string? Name { get; set; }
}
