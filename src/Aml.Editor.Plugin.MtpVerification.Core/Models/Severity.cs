namespace Aml.Editor.Plugin.MtpVerification.Core.Models;

public enum Severity
{
    Information = 0,
    Recommendation = 1,
    Warning = 2,
    Error = 3,
    Critical = 4
}

public static class SeverityParser
{
    public static Severity Parse(string? value)
        => Enum.TryParse<Severity>(value, ignoreCase: true, out var s) ? s : Severity.Information;
}
