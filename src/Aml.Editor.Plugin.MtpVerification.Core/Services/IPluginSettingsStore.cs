using Aml.Editor.Plugin.MtpVerification.Core.Models;

namespace Aml.Editor.Plugin.MtpVerification.Core.Services;

public interface IPluginSettingsStore
{
    /// <summary>Never throws — an absent or unreadable file yields default settings.</summary>
    PluginSettings Load();

    /// <summary>May throw on I/O failure; callers report that rather than crashing.</summary>
    void Save(PluginSettings settings);
}
