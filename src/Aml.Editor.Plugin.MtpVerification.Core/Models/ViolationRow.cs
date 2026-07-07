namespace Aml.Editor.Plugin.MtpVerification.Core.Models;

public sealed record ViolationRow(
    Severity Severity, string Part, string RuleId, string ObjectName, string Message);
