namespace Aml.Editor.Plugin.MtpVerification.Core.Settings;

public interface IPluginSettingsStore
{
    /// <summary>Never throws — an absent or unreadable file yields default settings.</summary>
    PluginSettings Load();

    /// <summary>May throw on I/O failure; callers report that rather than crashing.</summary>
    void Save(PluginSettings settings);
}
