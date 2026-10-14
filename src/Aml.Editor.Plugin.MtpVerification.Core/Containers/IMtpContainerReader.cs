namespace Aml.Editor.Plugin.MtpVerification.Core.Containers;

/// <summary>Reads an MTP/AMLX container's metadata and unpacks the AML document inside it.</summary>
public interface IMtpContainerReader
{
    /// <summary>Reads the container's summary metadata without unpacking it.</summary>
    /// <param name="containerPath">Full path to the container, or to a bare <c>.aml</c> file.</param>
    /// <returns>The metadata gathered from the document.</returns>
    /// <exception cref="ContainerFormatException">The file could not be read as a container.</exception>
    MtpContext Read(string containerPath);

    /// <summary>Copies the container's manifest AML entry to a temp file and returns its path.</summary>
    /// <param name="containerPath">Full path to the container to unpack.</param>
    /// <returns>Path of the extracted <c>.aml</c> file in this session's temp workspace.</returns>
    /// <exception cref="ContainerFormatException">The container holds no readable AML entry.</exception>
    string ExtractEmbeddedAml(string containerPath);

    /// <summary>True when <paramref name="path"/> is a bare .aml file rather than an MTP/AMLX zip container.</summary>
    /// <param name="path">The file to classify.</param>
    /// <returns>True for a bare AML document, false for a ZIP-based container.</returns>
    bool IsBareAmlFile(string path);
}
