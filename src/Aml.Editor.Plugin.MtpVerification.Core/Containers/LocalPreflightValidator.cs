using System.IO.Compression;

namespace Aml.Editor.Plugin.MtpVerification.Core.Containers;

/// <summary>
/// The local checks that run before any upload: the file exists, is non-empty, is a valid ZIP,
/// and holds an <c>.aml</c> entry. Every check is gathered into one
/// <see cref="PreflightResult"/> rather than failing at the first problem.
/// </summary>
public sealed class LocalPreflightValidator : ILocalPreflightValidator
{
    /// <summary>
    /// Non-blocking by design — the orchestrator lets the server rule on a missing .aml
    /// entry rather than refusing locally. Callers that need to disqualify a container for
    /// their own purposes (e.g. <c>OpenContainer</c> refusing to open one) key off this
    /// constant rather than a duplicated string literal.
    /// </summary>
    /// <remarks>
    /// Diverges from the MtpControl copy: that one declares this <c>public</c> because its caller
    /// (<c>PluginView.OpenMtpFile</c>) lives in the WPF shell, a separate assembly from Core. Here
    /// the only caller (<c>MtpPluginController</c>) lives inside Core itself, so <c>internal</c> is
    /// enough. Deliberate — the accessibility follows each plugin's own caller, not a shared rule.
    /// </remarks>
    internal const string NoAmlEntryCode = "LOCAL_NO_AML_ENTRY";

    /// <inheritdoc />
    public PreflightResult Validate(string containerPath)
    {
        var diagnostics = new List<Diagnostic>();

        if (!File.Exists(containerPath))
        {
            diagnostics.Add(new Diagnostic("LOCAL_FILE_NOT_FOUND",
                $"File not found: {containerPath}", Blocking: true));
            return new PreflightResult(diagnostics);
        }

        if (new FileInfo(containerPath).Length == 0)
        {
            diagnostics.Add(new Diagnostic("LOCAL_FILE_EMPTY", "File is empty.", Blocking: true));
            return new PreflightResult(diagnostics);
        }

        // A bare .aml file is not a zip container — there is no entry to look for, and the
        // "is this well-formed AML" check is deferred to IMtpContainerReader.Read, exactly as
        // it is for a container's embedded .aml.
        if (string.Equals(Path.GetExtension(containerPath), ".aml", StringComparison.OrdinalIgnoreCase))
            return new PreflightResult(diagnostics);

        try
        {
            using var zip = ZipFile.OpenRead(containerPath);
            var hasAml = zip.Entries.Any(e =>
                e.FullName.EndsWith(".aml", StringComparison.OrdinalIgnoreCase));
            if (!hasAml)
            {
                diagnostics.Add(new Diagnostic(NoAmlEntryCode,
                    "No .aml entry found inside the container.", Blocking: false));
            }
        }
        catch (InvalidDataException)
        {
            diagnostics.Add(new Diagnostic("LOCAL_NOT_A_ZIP",
                "File is not a readable ZIP/MTP container.", Blocking: true));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Distinct from LOCAL_NOT_A_ZIP: a locked or permission-denied file is a different
            // problem for the user than a corrupt one, even though both reach this catch by
            // failing ZipFile.OpenRead.
            diagnostics.Add(new Diagnostic("LOCAL_FILE_UNREADABLE",
                $"File could not be read: {ex.Message}", Blocking: true));
        }

        return new PreflightResult(diagnostics);
    }
}
