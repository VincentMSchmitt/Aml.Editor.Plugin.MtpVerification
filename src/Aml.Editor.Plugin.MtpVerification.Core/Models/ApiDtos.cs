using System.Text.Json.Serialization;

namespace Aml.Editor.Plugin.MtpVerification.Core.Models;

public sealed class ValidationResultDto
{
    [JsonPropertyName("reportID")] public string? ReportId { get; set; }
    public string? ValidatorVersion { get; set; }
    public string? ValidationType { get; set; }
    public StatisticDto? Statistic { get; set; }
    public List<ViolationDto>? DetectedViolations { get; set; }
}

public sealed class ViolationDto
{
    public string? Name { get; set; }
    public string? Message { get; set; }
    [JsonPropertyName("ruleID")] public string? RuleId { get; set; }
    public string? Severity { get; set; }
    public RelatedObjectDto? RelatedObject { get; set; }
}

public sealed class RelatedObjectDto
{
    public string? Name { get; set; }
    public string? Id { get; set; }
    public string? Type { get; set; }
    public string? LibReference { get; set; }
}

public sealed class StatisticDto
{
    public int ViolatedRules { get; set; }
    public int Recommendations { get; set; }
    public int Warnings { get; set; }
    public int Errors { get; set; }
    public int Critical { get; set; }
}
