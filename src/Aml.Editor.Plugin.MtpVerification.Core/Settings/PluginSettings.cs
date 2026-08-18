namespace Aml.Editor.Plugin.MtpVerification.Core.Settings;

/// <summary>
/// The plugin's own persisted state, separate from the credential store. A mutable class
/// rather than a record: the settings window flips one property at a time and saves.
/// </summary>
public sealed class PluginSettings
{
    /// <summary>Set from the onboarding window's own checkbox. The window otherwise opens on every activation.</summary>
    public bool DontShowOnboardingAgain { get; set; }

    /// <summary>Launch the saved PDF report in the default viewer.</summary>
    public bool OpenPdfAfterSave { get; set; } = true;
}
