namespace Aml.Editor.Plugin.MtpVerification.Core.Models;

public sealed record Diagnostic(string Code, string Message, bool Blocking);

public sealed record PreflightResult(IReadOnlyList<Diagnostic> Diagnostics)
{
    public bool HasBlockingErrors => Diagnostics.Any(d => d.Blocking);
}
