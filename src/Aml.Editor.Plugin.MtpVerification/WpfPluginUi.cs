using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using Aml.Editor.Plugin.Contracts.Commanding;
using Aml.Editor.Plugin.MtpVerification.Core.Editor;
using Aml.Editor.Plugin.MtpVerification.Core.Validation;
using Aml.Editor.Plugin.MtpVerification.Views;
using Microsoft.Win32;

namespace Aml.Editor.Plugin.MtpVerification;

/// <summary>
/// The one place WPF meets the controller. Owns the plugin's windows and knows how to find
/// an owner for them — the plugin has no control in the visual tree any more, so every
/// dialog has to be parented to the editor's main window explicitly or it drifts behind it.
/// </summary>
internal sealed class WpfPluginUi : IPluginUi
{
    private const string DialogTitle = "MTP Verification";

    private readonly IEditorCommanding _commanding;

    private OnboardingWindow? _onboarding;

    /// <summary>
    /// Nulled by any progress window's Closed handler with no identity check — a later window
    /// could otherwise null out a newer one's field. That's safe only because
    /// AsyncRelayCommand._running prevents a second Validate run (and so a second
    /// RunWithProgress) from starting while one is already in flight; if that guard ever goes
    /// away, this needs an identity check.
    /// </summary>
    private ValidationProgressWindow? _progress;
    private SettingsWindow? _settings;

    internal WpfPluginUi(IEditorCommanding commanding) => _commanding = commanding;

    /// <summary>Set once, straight after the controller is constructed.</summary>
    internal MtpPluginController Controller { get; set; } = null!;

    public string? PickContainer()
    {
        var dlg = new OpenFileDialog
        {
            Filter = "MTP or AML file (*.mtp;*.amlx;*.aml;*.zip)|*.mtp;*.amlx;*.aml;*.zip|All files (*.*)|*.*",
            Title = "Open MTP container or AML file"
        };
        var owner = OwnerWindow();
        var picked = owner is null ? dlg.ShowDialog() : dlg.ShowDialog(owner);
        return picked == true ? dlg.FileName : null;
    }

    public string? PickSaveTarget(string suggestedFileName)
    {
        var dlg = new SaveFileDialog
        {
            Filter = "PDF report (*.pdf)|*.pdf|All files (*.*)|*.*",
            Title = "Save validation report",
            FileName = suggestedFileName,
            DefaultExt = ".pdf",
            AddExtension = true
        };
        var owner = OwnerWindow();
        var picked = owner is null ? dlg.ShowDialog() : dlg.ShowDialog(owner);
        return picked == true ? dlg.FileName : null;
    }

    public void ShowError(string message) => Show(message, MessageBoxImage.Error);

    public void ShowInfo(string message) => Show(message, MessageBoxImage.Information);

    public bool AskOpenSettings(string message)
    {
        var owner = OwnerWindow();
        var result = owner is null
            ? MessageBox.Show(message, DialogTitle, MessageBoxButton.YesNo, MessageBoxImage.Warning)
            : MessageBox.Show(owner, message, DialogTitle, MessageBoxButton.YesNo, MessageBoxImage.Warning);
        return result == MessageBoxResult.Yes;
    }

    public void OpenSettings()
    {
        if (_settings is not null) { _settings.Activate(); return; }

        _settings = new SettingsWindow(Controller) { Owner = OwnerWindow() };
        _settings.Closed += (_, _) => _settings = null;
        _settings.ShowDialog();
    }

    public void OpenOnboarding()
    {
        if (_onboarding is not null) { _onboarding.Activate(); return; }

        // Settings is unavailable while the plugin is deactivated, same as the Settings menu
        // command's own enablement rule — the onboarding window has no state-change
        // notification, so this is evaluated fresh on construction and again on each click.
        _onboarding = new OnboardingWindow(OpenSettings, () => Controller.CanOpen,
            Controller.DontShowOnboardingAgain, v => Controller.DontShowOnboardingAgain = v)
        { Owner = OwnerWindow() };
        _onboarding.Closed += (_, _) => _onboarding = null;
        _onboarding.Show();
    }

    internal void OpenAbout() => new AboutWindow { Owner = OwnerWindow() }.ShowDialog();

    public EditorOpenResult OpenInEditor(string amlPath)
    {
        try
        {
            if (_commanding.OpenCAEXFile(amlPath, out var args))
                return EditorOpenResult.Opened;

            return args.Cancelled
                ? EditorOpenResult.Cancelled
                : EditorOpenResult.Failed("editor could not open the file");
        }
        catch (Exception ex)
        {
            return EditorOpenResult.Failed($"unavailable ({ex.Message})");
        }
    }

    public Task<T> RunWithProgress<T>(string title, Func<IProgressSink, CancellationToken, Task<T>> work)
    {
        var window = new ValidationProgressWindow(title) { Owner = OwnerWindow() };
        _progress = window;
        window.Closed += (_, _) => _progress = null;
        return window.RunAsync(work);
    }

    public void LaunchFile(string path)
    {
        try
        {
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            ShowError($"Could not open {path}: {ex.Message}");
        }
    }

    public void CloseTransientWindows()
    {
        _onboarding?.Close();
        _progress?.ForceClose();
    }

    /// <summary>Re-applies the host theme to every window this plugin currently has open.</summary>
    internal void ApplyThemeToOpenWindows()
    {
        _onboarding?.ApplyHostTheme();
        _progress?.ApplyHostTheme();
        _settings?.ApplyHostTheme();
    }

    private void Show(string message, MessageBoxImage image)
    {
        var owner = OwnerWindow();
        if (owner is null)
            MessageBox.Show(message, DialogTitle, MessageBoxButton.OK, image);
        else
            MessageBox.Show(owner, message, DialogTitle, MessageBoxButton.OK, image);
    }

    /// <summary>
    /// A window that has never been shown cannot be an Owner — WPF throws. Activation can
    /// run before the editor's main window is up, so fall back to an unowned dialog rather
    /// than failing the whole flow.
    /// </summary>
    private static Window? OwnerWindow()
    {
        var main = Application.Current?.MainWindow;
        return main is { IsLoaded: true } ? main : null;
    }
}
