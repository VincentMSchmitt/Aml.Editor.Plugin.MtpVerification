namespace Aml.Editor.Plugin.MtpVerification.Core.Containers;

/// <summary>One finding from local preflight.</summary>
/// <param name="Code">A stable identifier such as <c>LOCAL_NOT_A_ZIP</c>, safe to branch on.</param>
/// <param name="Message">The finding worded for display to the user.</param>
/// <param name="Blocking">Whether this finding alone stops the container being submitted.</param>
public sealed record Diagnostic(string Code, string Message, bool Blocking);

/// <summary>
/// Everything local preflight found, gathered in one pass so the user sees every problem at once
/// rather than fixing them one failed run at a time.
/// </summary>
/// <param name="Diagnostics">The findings, blocking and non-blocking alike, in the order found.</param>
public sealed record PreflightResult(IReadOnlyList<Diagnostic> Diagnostics)
{
    /// <summary>Whether any finding is blocking, and so whether submitting must be refused.</summary>
    public bool HasBlockingErrors => Diagnostics.Any(d => d.Blocking);
}
