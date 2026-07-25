using Aml.Editor.Plugin.MtpVerification.Core.Models;

namespace Aml.Editor.Plugin.MtpVerification.Core.Services;

public interface IMtpContainerReader
{
    MtpContext Read(string containerPath);
    string ExtractEmbeddedAml(string containerPath);
}
