namespace Aml.Editor.Plugin.MtpVerification.Core.Containers;

public interface IMtpContainerReader
{
    MtpContext Read(string containerPath);

    /// <summary>Copies the container's manifest AML entry to a temp file and returns its path.</summary>
    string ExtractEmbeddedAml(string containerPath);

    /// <summary>True when <paramref name="path"/> is a bare .aml file rather than an MTP/AMLX zip container.</summary>
    bool IsBareAmlFile(string path);
}
