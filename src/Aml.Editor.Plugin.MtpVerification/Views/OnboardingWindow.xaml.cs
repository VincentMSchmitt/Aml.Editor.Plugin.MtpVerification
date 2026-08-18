using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Navigation;
using Aml.Editor.Plugin.MtpVerification.Theming;
using MahApps.Metro.Controls;

namespace Aml.Editor.Plugin.MtpVerification.Views;

public partial class OnboardingWindow : MetroWindow
{
    private readonly Action _openSettings;
    private readonly Func<bool> _canOpenSettings;
    private readonly Action<bool> _setDontShowAgain;

    // Guards OnDontShowAgainChanged against the Checked/Unchecked event the constructor's own
    // IsChecked assignment raises — without it, opening the window would write settings.json
    // on every activation even when the user never touches the checkbox.
    private readonly bool _initialising = true;

    /// <summary>
    /// <paramref name="canOpenSettings"/> mirrors the Settings menu command's own enablement
    /// rule (deactivated plugin ⇒ no Settings). The window is never told about later state
    /// changes, so evaluating this at construction and again on click is sufficient — a full
    /// binding would be more machinery than a gate this simple warrants.
    /// </summary>
    public OnboardingWindow(Action openSettings, Func<bool> canOpenSettings,
        bool dontShowAgain, Action<bool> setDontShowAgain)
    {
        InitializeComponent();
        VersionRun.Text = PluginVersion.Current;
        _openSettings = openSettings;
        _canOpenSettings = canOpenSettings;
        _setDontShowAgain = setDontShowAgain;
        ApplyHostTheme();
        SettingsButton.IsEnabled = _canOpenSettings();
        DontShowAgainCheckBox.IsChecked = dontShowAgain;
        _initialising = false;
    }

    /// <summary>
    /// Same idiom as SettingsWindow: pull the host editor's current theme into this window's
    /// resources so MahApps.Brushes.* resolve and the window follows light/dark.
    /// </summary>
    internal void ApplyHostTheme() => WindowTheming.ApplyHostTheme(this);

    private void OnSettingsClick(object sender, RoutedEventArgs e)
    {
        SettingsButton.IsEnabled = _canOpenSettings();
        if (SettingsButton.IsEnabled) _openSettings();
    }

    private void OnCloseClick(object sender, RoutedEventArgs e) => Close();

    private void OnDontShowAgainChanged(object sender, RoutedEventArgs e)
    {
        if (_initialising) return;
        _setDontShowAgain(DontShowAgainCheckBox.IsChecked == true);
    }

    private void OnHyperlinkRequestNavigate(object sender, RequestNavigateEventArgs e)
    {
        try
        {
            // UseShellExecute is mandatory on .NET 8 — Process.Start(string) throws for a URL.
            Process.Start(new ProcessStartInfo(e.Uri.AbsoluteUri) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"Could not open the link:\n{e.Uri}\n\n{ex.Message}",
                "MTP Verification", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        e.Handled = true;
    }
}
