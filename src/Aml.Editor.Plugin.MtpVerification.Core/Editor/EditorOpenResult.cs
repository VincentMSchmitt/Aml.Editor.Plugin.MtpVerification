namespace Aml.Editor.Plugin.MtpVerification.Core.Editor;

/// <summary>How an attempt to hand a file to the editor's document view ended.</summary>
public enum EditorOpenStatus
{
    /// <summary>The editor took the file and is showing it.</summary>
    Opened,

    /// <summary>The user declined the host's own prompt. A normal outcome, never an error.</summary>
    Cancelled,

    /// <summary>The editor refused or could not open the file; the reason accompanies this status.</summary>
    Failed
}

/// <summary>
/// The outcome of handing an extracted AML file to the editor's own document view.
/// <see cref="EditorOpenStatus.Cancelled"/> means the user declined the host's own
/// save/open prompt — a normal outcome that must never be reported as an error.
/// <see cref="Reason"/> is the wording shown to the user; it is null only when the
/// file opened.
/// </summary>
public sealed record EditorOpenResult(EditorOpenStatus Status, string? Reason)
{
    /// <summary>The file opened; there is no reason to report.</summary>
    public static EditorOpenResult Opened { get; } = new(EditorOpenStatus.Opened, null);

    /// <summary>The user declined the host's prompt. Callers must treat this as a normal outcome.</summary>
    public static EditorOpenResult Cancelled { get; } = new(EditorOpenStatus.Cancelled, "cancelled");

    /// <summary>The editor could not open the file.</summary>
    /// <param name="reason">Why it failed, worded for display to the user.</param>
    /// <returns>A failed result carrying <paramref name="reason"/>.</returns>
    public static EditorOpenResult Failed(string reason) => new(EditorOpenStatus.Failed, reason);
}
