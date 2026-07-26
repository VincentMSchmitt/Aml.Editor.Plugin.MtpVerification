using System.IO.Compression;
using Aml.Editor.Plugin.MtpVerification.Core.Exceptions;
using Aml.Editor.Plugin.MtpVerification.Core.Models;
using Aml.Engine.CAEX;

namespace Aml.Editor.Plugin.MtpVerification.Core.Services;

public sealed class MtpContainerReader : IMtpContainerReader
{
    public bool IsBareAmlFile(string path) =>
        string.Equals(Path.GetExtension(path), ".aml", StringComparison.OrdinalIgnoreCase);

    public MtpContext Read(string containerPath)
    {
        if (IsBareAmlFile(containerPath))
        {
            try
            {
                using var fileStream = File.OpenRead(containerPath);
                return ParseAml(containerPath, fileStream);
            }
            catch (Exception ex) when (ex is not ContainerFormatException)
            {
                throw new ContainerFormatException($"Failed to parse AML file: {ex.Message}");
            }
        }

        using var zip = OpenZip(containerPath);
        var amlEntry = FindAmlEntry(zip);

        try
        {
            using var entryStream = amlEntry.Open();
            using var buffer = new MemoryStream();
            entryStream.CopyTo(buffer);
            buffer.Position = 0;
            return ParseAml(containerPath, buffer);
        }
        catch (Exception ex) when (ex is not ContainerFormatException)
        {
            throw new ContainerFormatException($"Failed to parse embedded AML: {ex.Message}");
        }
    }

    private static MtpContext ParseAml(string containerPath, Stream amlStream)
    {
        var doc = CAEXDocument.LoadFromStream(amlStream);

        var firstHierarchy = doc.CAEXFile?.InstanceHierarchy?.FirstOrDefault();
        var moduleName = firstHierarchy?.Name;
        // InternalElement.Count is an int property, not a LINQ Count() extension method
        var aspectCount = firstHierarchy?.InternalElement?.Count ?? 0;
        // SchemaVersion lives on CAEXFileType; SchemaVersionString is the equivalent on CAEXDocument
        var caexVersion = doc.CAEXFile?.SchemaVersion ?? doc.SchemaVersionString;

        return new MtpContext(
            ContainerPath: containerPath,
            ModuleName: moduleName,
            MtpVersion: null,
            CaexVersion: caexVersion,
            AspectCount: aspectCount);
    }

    public string ExtractEmbeddedAml(string containerPath)
    {
        using var zip = OpenZip(containerPath);
        var amlEntry = FindAmlEntry(zip);

        var tempPath = Path.Combine(Path.GetTempPath(), $"mtp-aml-{Guid.NewGuid():N}.aml");
        using var entryStream = amlEntry.Open();
        using var fileStream = File.Create(tempPath);
        entryStream.CopyTo(fileStream);

        return tempPath;
    }

    private static ZipArchive OpenZip(string containerPath)
    {
        try
        {
            return ZipFile.OpenRead(containerPath);
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException)
        {
            throw new ContainerFormatException("The file is not a valid MTP/zip container.");
        }
    }

    private static ZipArchiveEntry FindAmlEntry(ZipArchive zip)
    {
        return zip.Entries
            .Where(e => e.FullName.EndsWith(".aml", StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(e => e.Name.Contains("manifest", StringComparison.OrdinalIgnoreCase))
            .FirstOrDefault()
            ?? throw new ContainerFormatException("No .aml entry found in the MTP container.");
    }
}
