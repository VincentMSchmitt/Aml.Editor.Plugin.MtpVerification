using Aml.Editor.Plugin.MtpVerification.Core.Models;

namespace Aml.Editor.Plugin.MtpVerification.Core.Tests;

public class SeverityTests
{
    [Theory]
    [InlineData("Information", Severity.Information)]
    [InlineData("Recommendation", Severity.Recommendation)]
    [InlineData("Warning", Severity.Warning)]
    [InlineData("Error", Severity.Error)]
    [InlineData("Critical", Severity.Critical)]
    [InlineData("error", Severity.Error)]          // case-insensitive
    public void Parse_KnownSeverity_ReturnsEnum(string input, Severity expected)
        => Assert.Equal(expected, SeverityParser.Parse(input));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Bogus")]
    public void Parse_UnknownOrNull_DefaultsToInformation(string? input)
        => Assert.Equal(Severity.Information, SeverityParser.Parse(input));
}
