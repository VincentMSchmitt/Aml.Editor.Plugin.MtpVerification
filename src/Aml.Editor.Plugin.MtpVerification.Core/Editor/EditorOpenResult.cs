namespace Aml.Editor.Plugin.MtpVerification.Core.Editor;

public enum EditorOpenStatus
{
    Opened,
    Cancelled,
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
    public static EditorOpenResult Opened { get; } = new(EditorOpenStatus.Opened, null);

    public static EditorOpenResult Cancelled { get; } = new(EditorOpenStatus.Cancelled, "cancelled");

    public static EditorOpenResult Failed(string reason) => new(EditorOpenStatus.Failed, reason);
}
