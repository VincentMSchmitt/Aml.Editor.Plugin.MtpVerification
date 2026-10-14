namespace Aml.Editor.Plugin.MtpVerification.Core.Settings;

/// <summary>Loads and saves the plugin's own settings, separately from the credential store.</summary>
public interface IPluginSettingsStore
{
    /// <summary>Never throws — an absent or unreadable file yields default settings.</summary>
    PluginSettings Load();

    /// <summary>May throw on I/O failure; callers report that rather than crashing.</summary>
    void Save(PluginSettings settings);
}
