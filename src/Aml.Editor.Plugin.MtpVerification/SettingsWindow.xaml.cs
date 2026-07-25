using System.Windows;
using System.Windows.Controls;
using Aml.Editor.Plugin.MtpVerification.Core.Services;
using MahApps.Metro.Controls;

namespace Aml.Editor.Plugin.MtpVerification;

public partial class SettingsWindow : MetroWindow
{
    private readonly MtpVerificationViewModel _vm;

    public SettingsWindow(MtpVerificationViewModel vm)
    {
        InitializeComponent();
        _vm = vm;

        // Must run before anything sets StatusText's colour — this is what puts the
        // MahApps and Status.* brushes into the window's Resources.
        ApplyHostTheme();

        var saved = _vm.GetSavedCredentials();
        if (saved is not null)
        {
            EmailBox.Text = saved.Email;
            PasswordBox.Password = saved.Password;
        }

        ForgetButton.IsEnabled = saved is not null;
        UpdateSignInEnabled();

        Loaded += OnLoadedFreezeMinimumHeight;
    }

    /// <summary>
    /// SizeToContent="Height" has settled the height by the time Loaded fires, so adopt it
    /// as the floor. A hard-coded MinHeight cannot do this job: too large and it reintroduces
    /// the dead space below the buttons that SizeToContent exists to remove, too small and the
    /// dialog can still be dragged until the buttons are clipped. Deriving it from the measured
    /// height keeps both properties true, and keeps holding as the content changes.
    /// </summary>
    private void OnLoadedFreezeMinimumHeight(object sender, RoutedEventArgs e)
    {
        Loaded -= OnLoadedFreezeMinimumHeight;
        MinHeight = ActualHeight;
    }

    /// <summary>
    /// Pulls the host editor's current MahApps/ControlzEx theme into this window's own
    /// resources so both the title bar chrome and the body follow the editor's theme,
    /// and so the MetroWindow template finds its theme resources even if the host has
    /// not registered them. Without this, MahApps.Brushes.* resolves to nothing and
    /// TextBlocks fall back to black.
    /// </summary>
    private void ApplyHostTheme()
    {
        var manager = ControlzEx.Theming.ThemeManager.Current;
        var theme = Application.Current is null ? null : manager.DetectTheme(Application.Current);
        theme ??= manager.GetTheme("Light.Blue");
        if (theme is null) return;

        manager.ChangeTheme(this, Resources, theme);
        StatusBrushes.ApplyTo(Resources, theme);
    }

    // TextChanged and PasswordChanged have different delegate types, so they need
    // separate handlers even though both just re-evaluate the same predicate.
    private void OnEmailChanged(object sender, TextChangedEventArgs e) => UpdateSignInEnabled();

    private void OnPasswordChanged(object sender, RoutedEventArgs e) => UpdateSignInEnabled();

    private void UpdateSignInEnabled() =>
        SignInButton.IsEnabled = CredentialInputValidator.IsUsable(EmailBox.Text, PasswordBox.Password);

    private async void OnSignInClick(object sender, RoutedEventArgs e)
    {
        SetBusy(true);
        CredentialOutcome? outcome = null;
        try
        {
            ShowStatus("Signing in…", null);
            outcome = await _vm.SaveAndVerifyAsync(EmailBox.Text.Trim(), PasswordBox.Password.Trim());
        }
        finally
        {
            SetBusy(false);

            if (outcome is not null)
            {
                ShowStatus(outcome.Message, outcome.Success);
            }

            // A successful sign-in means there is now something to forget.
            ForgetButton.IsEnabled = _vm.GetSavedCredentials() is not null;
            UpdateSignInEnabled();
        }
    }

    private void OnForgetClick(object sender, RoutedEventArgs e)
    {
        var outcome = _vm.ClearCredentials();
        if (outcome.Success)
        {
            EmailBox.Text = string.Empty;
            PasswordBox.Password = string.Empty;
            ForgetButton.IsEnabled = false;
        }

        ShowStatus(outcome.Message, outcome.Success ? null : false);
        UpdateSignInEnabled();
    }

    private void SetBusy(bool busy)
    {
        EmailBox.IsEnabled = !busy;
        PasswordBox.IsEnabled = !busy;
        SignInButton.IsEnabled = !busy;
        ForgetButton.IsEnabled = !busy;
    }

    /// <summary>
    /// success: true = green, false = red, null = ordinary theme text.
    /// </summary>
    private void ShowStatus(string message, bool? success)
    {
        StatusText.Text = message;
        var key = success switch
        {
            true => StatusBrushes.SuccessKey,
            false => StatusBrushes.ErrorKey,
            _ => "MahApps.Brushes.Text"
        };
        StatusText.SetResourceReference(TextBlock.ForegroundProperty, key);
    }
}
