using System.Text.Json.Serialization;

namespace Aml.Editor.Plugin.MtpVerification.Core.Auth;

/// <summary>The subscription plan attached to the signed-in account, as reported by the platform.</summary>
public sealed class PlanNameDto
{
    /// <summary>The plan's display name, or null when the response carried none.</summary>
    [JsonPropertyName("name")] public string? Name { get; set; }
}
