using System.Text.Json.Serialization;

namespace Aml.Editor.Plugin.MtpVerification.Core.Validation;

/// <summary>The response body returned when a container is accepted for validation.</summary>
public sealed class ValidateResponseDto
{
    /// <summary>
    /// The id to poll the report with. Null means the service accepted the request without
    /// naming a report, which the client treats as a failure rather than as something to poll.
    /// </summary>
    [JsonPropertyName("reportID")] public string? ReportId { get; set; }
}
