namespace Aml.Editor.Plugin.MtpVerification.Core.Editor;

/// <summary>Lets a long-running operation push a status line into whatever is showing progress.</summary>
public interface IProgressSink
{
    /// <summary>Replaces the status line currently on show.</summary>
    /// <param name="status">The new line, worded for the user.</param>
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
    /// <returns>The chosen container's path, or null if the user cancelled.</returns>
    string? PickContainer();

    /// <summary>Shows the save-report file picker. Null when the user cancels.</summary>
    /// <param name="suggestedFileName">The name to offer by default.</param>
    /// <returns>The chosen path, or null if the user cancelled.</returns>
    string? PickSaveTarget(string suggestedFileName);

    /// <summary>Reports a failure to the user.</summary>
    /// <param name="message">The failure, already worded for display.</param>
    void ShowError(string message);

    /// <summary>Reports a non-failure notice to the user.</summary>
    /// <param name="message">The notice, already worded for display.</param>
    void ShowInfo(string message);

    /// <summary>Asks a yes/no question. True means the user wants the Settings dialog.</summary>
    /// <param name="message">The question, worded for the user.</param>
    /// <returns>True if the user chose to open Settings.</returns>
    bool AskOpenSettings(string message);

    /// <summary>Opens the settings window.</summary>
    void OpenSettings();

    /// <summary>Opens the onboarding window.</summary>
    void OpenOnboarding();

    /// <summary>Hands an extracted .aml file to the editor's own document view.</summary>
    /// <param name="amlPath">Path of the extracted AML file.</param>
    /// <returns>Whether the editor opened it, the user cancelled, or it failed.</returns>
    EditorOpenResult OpenInEditor(string amlPath);

    /// <summary>
    /// Runs <paramref name="work"/> while showing progress, and supplies the cancellation
    /// token the progress UI's Cancel button trips.
    /// </summary>
    /// <typeparam name="T">What <paramref name="work"/> produces.</typeparam>
    /// <param name="title">The progress window's title.</param>
    /// <param name="work">The operation to run; it receives the sink and the cancellation token.</param>
    /// <returns>Whatever <paramref name="work"/> returned.</returns>
    Task<T> RunWithProgress<T>(string title, Func<IProgressSink, CancellationToken, Task<T>> work);

    /// <summary>Opens a file with the operating system's default handler.</summary>
    /// <param name="path">Full path of the file to launch.</param>
    void LaunchFile(string path);

    /// <summary>Closes the onboarding and progress windows, if open. Called on deactivation.</summary>
    void CloseTransientWindows();
}
