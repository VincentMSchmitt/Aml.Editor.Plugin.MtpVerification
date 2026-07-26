using Aml.Editor.Plugin.MtpVerification.Core.Models;

namespace Aml.Editor.Plugin.MtpVerification.Core.Services;

/// <summary>Lets a long-running operation push a status line into whatever is showing progress.</summary>
public interface IProgressSink
{
    void Report(string status);
}

/// <summary>
/// Everything the controller needs from the user interface. Implemented once, by the WPF
/// shell; faked in tests. Keeping the controller behind this interface is what lets the
/// activation, open and validate flows be tested without a Window — the panel-era code
/// could not be.
/// </summary>
public interface IPluginUi
{
    /// <summary>Shows the open-container file picker. Null when the user cancels.</summary>
    string? PickContainer();

    /// <summary>Shows the save-report file picker. Null when the user cancels.</summary>
    string? PickSaveTarget(string suggestedFileName);

    void ShowError(string message);

    void ShowInfo(string message);

    /// <summary>Asks a yes/no question. True means the user wants the Settings dialog.</summary>
    bool AskOpenSettings(string message);

    void OpenSettings();

    void OpenOnboarding();

    /// <summary>Hands an extracted .aml file to the editor's own document view.</summary>
    EditorOpenResult OpenInEditor(string amlPath);

    /// <summary>
    /// Runs <paramref name="work"/> while showing progress, and supplies the cancellation
    /// token the progress UI's Cancel button trips.
    /// </summary>
    Task<T> RunWithProgress<T>(string title, Func<IProgressSink, CancellationToken, Task<T>> work);

    /// <summary>Opens a file with the operating system's default handler.</summary>
    void LaunchFile(string path);

    /// <summary>Closes the onboarding and progress windows, if open. Called on deactivation.</summary>
    void CloseTransientWindows();
}
