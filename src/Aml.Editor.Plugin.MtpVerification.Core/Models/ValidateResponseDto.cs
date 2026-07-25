using System.Text.Json.Serialization;

namespace Aml.Editor.Plugin.MtpVerification.Core.Models;

public sealed class ValidateResponseDto
{
    [JsonPropertyName("reportID")] public string? ReportId { get; set; }
}
