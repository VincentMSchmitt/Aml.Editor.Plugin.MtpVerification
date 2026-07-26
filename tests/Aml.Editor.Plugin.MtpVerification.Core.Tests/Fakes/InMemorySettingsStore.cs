using Aml.Editor.Plugin.MtpVerification.Core.Models;
using Aml.Editor.Plugin.MtpVerification.Core.Services;

namespace Aml.Editor.Plugin.MtpVerification.Core.Tests.Fakes;

public sealed class InMemorySettingsStore : IPluginSettingsStore
{
    public PluginSettings Current { get; set; } = new();
    public int SaveCount { get; private set; }
    public Exception? SaveThrows { get; set; }

    // A copy, not Current itself — otherwise Current aliases whatever the controller does with
    // the instance it got back from Load(), and assertions against Current would pass even if
    // Save() were never called.
    public PluginSettings Load() => new()
    {
        DontShowOnboardingAgain = Current.DontShowOnboardingAgain,
        OpenAmlInEditor = Current.OpenAmlInEditor,
        OpenPdfAfterSave = Current.OpenPdfAfterSave
    };

    public void Save(PluginSettings settings)
    {
        if (SaveThrows is not null) throw SaveThrows;
        SaveCount++;
        Current = settings;
    }
}
