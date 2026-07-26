using Aml.Editor.Plugin.MtpVerification.Core.Models;
using Aml.Editor.Plugin.MtpVerification.Core.Services;

namespace Aml.Editor.Plugin.MtpVerification.Core.Tests.Fakes;

/// <summary>
/// Records what the controller asked the UI to do and replays scripted answers.
/// Every queue is drained in order; an empty queue means "the user cancelled".
/// </summary>
public sealed class FakePluginUi : IPluginUi, IProgressSink
{
    public Queue<string?> ContainerPicks { get; } = new();
    public Queue<string?> SaveTargetPicks { get; } = new();
    public List<string> Errors { get; } = new();
    public List<string> Infos { get; } = new();
    public List<string> ProgressStatuses { get; } = new();
    public List<string> LaunchedFiles { get; } = new();
    public List<string> EditorOpens { get; } = new();

    public int OnboardingOpenCount { get; private set; }
    public int SettingsOpenCount { get; private set; }
    public int CloseTransientCount { get; private set; }
    public int AskOpenSettingsCount { get; private set; }
    public string? LastAskMessage { get; private set; }
    public string? LastProgressTitle { get; private set; }
    public string? LastSaveSuggestion { get; private set; }

    /// <summary>The answer AskOpenSettings gives. False = the user declined.</summary>
    public bool AnswerOpenSettings { get; set; }

    /// <summary>What OpenInEditor returns; defaults to a clean open.</summary>
    public EditorOpenResult EditorResult { get; set; } = EditorOpenResult.Opened;

    /// <summary>When set, RunWithProgress cancels instead of running the work.</summary>
    public bool CancelProgress { get; set; }

    public string? PickContainer() => ContainerPicks.Count > 0 ? ContainerPicks.Dequeue() : null;

    public string? PickSaveTarget(string suggestedFileName)
    {
        LastSaveSuggestion = suggestedFileName;
        return SaveTargetPicks.Count > 0 ? SaveTargetPicks.Dequeue() : null;
    }

    public void ShowError(string message) => Errors.Add(message);

    public void ShowInfo(string message) => Infos.Add(message);

    public bool AskOpenSettings(string message)
    {
        AskOpenSettingsCount++;
        LastAskMessage = message;
        return AnswerOpenSettings;
    }

    public void OpenSettings() => SettingsOpenCount++;

    public void OpenOnboarding() => OnboardingOpenCount++;

    public EditorOpenResult OpenInEditor(string amlPath)
    {
        EditorOpens.Add(amlPath);
        return EditorResult;
    }

    public async Task<T> RunWithProgress<T>(string title, Func<IProgressSink, CancellationToken, Task<T>> work)
    {
        LastProgressTitle = title;
        using var cts = new CancellationTokenSource();
        if (CancelProgress) cts.Cancel();
        return await work(this, cts.Token);
    }

    public void LaunchFile(string path) => LaunchedFiles.Add(path);

    public void CloseTransientWindows() => CloseTransientCount++;

    public void Report(string status) => ProgressStatuses.Add(status);
}
