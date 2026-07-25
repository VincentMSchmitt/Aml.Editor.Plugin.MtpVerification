using System.IO.Compression;
using Aml.Editor.Plugin.MtpVerification.Core.Models;

namespace Aml.Editor.Plugin.MtpVerification.Core.Services;

public sealed class LocalPreflightValidator : ILocalPreflightValidator
{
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

        try
        {
            using var zip = ZipFile.OpenRead(containerPath);
            var hasAml = zip.Entries.Any(e =>
                e.FullName.EndsWith(".aml", StringComparison.OrdinalIgnoreCase));
            if (!hasAml)
            {
                diagnostics.Add(new Diagnostic("LOCAL_NO_AML_ENTRY",
                    "No .aml entry found inside the container.", Blocking: false));
            }
        }
        catch (InvalidDataException)
        {
            diagnostics.Add(new Diagnostic("LOCAL_NOT_A_ZIP",
                "File is not a readable ZIP/MTP container.", Blocking: true));
        }

        return new PreflightResult(diagnostics);
    }
}
