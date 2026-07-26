using Aml.Editor.Plugin.MtpVerification.Core.Models;

namespace Aml.Editor.Plugin.MtpVerification.Core.Services;

public interface IMtpContainerReader
{
    MtpContext Read(string containerPath);
    string ExtractEmbeddedAml(string containerPath);

    /// <summary>True when <paramref name="path"/> is a bare .aml file rather than an MTP/AMLX zip container.</summary>
    bool IsBareAmlFile(string path);
}
