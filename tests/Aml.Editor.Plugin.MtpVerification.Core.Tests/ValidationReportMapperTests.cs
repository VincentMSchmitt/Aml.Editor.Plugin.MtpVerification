using Aml.Editor.Plugin.MtpVerification.Core.Models;
using Aml.Editor.Plugin.MtpVerification.Core.Services;

namespace Aml.Editor.Plugin.MtpVerification.Core.Tests;

public class ValidationReportMapperTests
{
    private static ValidationResultDto Dto(params ViolationDto[] v)
        => new() { DetectedViolations = v.ToList() };

    [Fact]
    public void Map_SingleViolation_ProducesOneRow()
    {
        var dto = Dto(new ViolationDto
        {
            Severity = "Error", RuleId = "R001", Message = "Missing manifest",
            RelatedObject = new RelatedObjectDto { Name = "Module1" }
        });

        var (rows, summary) = new ValidationReportMapper().Map(dto);

        var row = Assert.Single(rows);
        Assert.Equal(Severity.Error, row.Severity);
        Assert.Equal("R001", row.RuleId);
        Assert.Equal("Missing manifest", row.Message);
        Assert.Equal("Module1", row.ObjectName);
        Assert.Equal(1, summary.Error);
        Assert.Equal(1, summary.Total);
    }

    [Fact]
    public void Map_NullViolations_ReturnsEmpty()
    {
        var (rows, summary) = new ValidationReportMapper().Map(new ValidationResultDto());
        Assert.Empty(rows);
        Assert.Equal(0, summary.Total);
    }

    [Fact]
    public void Map_MixedSeverities_CountsPerSeverity()
    {
        var dto = Dto(
            new ViolationDto { Severity = "Warning", RuleId = "W1", Message = "w" },
            new ViolationDto { Severity = "Warning", RuleId = "W2", Message = "w" },
            new ViolationDto { Severity = "Critical", RuleId = "C1", Message = "c" });

        var (_, summary) = new ValidationReportMapper().Map(dto);

        Assert.Equal(2, summary.Warning);
        Assert.Equal(1, summary.Critical);
        Assert.Equal(3, summary.Total);
    }

    [Fact]
    public void Map_MissingRelatedObject_UsesEmptyObjectName()
    {
        var dto = Dto(new ViolationDto { Severity = "Information", RuleId = "I1", Message = "i" });
        var (rows, _) = new ValidationReportMapper().Map(dto);
        Assert.Equal(string.Empty, Assert.Single(rows).ObjectName);
    }
}
