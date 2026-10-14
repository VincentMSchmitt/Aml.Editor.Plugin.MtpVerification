using System.Windows;
using System.Windows.Controls;
using Aml.Editor.Plugin.MtpVerification.Core.Auth;
using Aml.Editor.Plugin.MtpVerification.Core.Credentials;
using Aml.Editor.Plugin.MtpVerification.Core.Validation;
using Aml.Editor.Plugin.MtpVerification.Theming;
using MahApps.Metro.Controls;

namespace Aml.Editor.Plugin.MtpVerification.Views;

/// <summary>
/// The settings window: Semodia sign-in, and the plugin's own behaviour options.
/// </summary>
public partial class SettingsWindow : MetroWindow
{
    private readonly MtpPluginController _controller;

    // Guards OnOpenPdfAfterSaveChanged against the Checked event the constructor's own
    // IsChecked assignment raises — without it, opening Settings writes the settings file
    // twice, and a Save() failure would ShowError (a MessageBox) mid-construction.
    private readonly bool _initialising = true;

    /// <summary>Creates the window over the controller it reads and writes settings through.</summary>
    /// <param name="controller">The controller whose credentials and options this window edits.</param>
    public SettingsWindow(MtpPluginController controller)
    {
        InitializeComponent();
        _controller = controller;

        // Must run before anything sets StatusText's colour — this is what puts the
        // MahApps and Status.* brushes into the window's Resources.
        ApplyHostTheme();

        var saved = _controller.GetSavedCredentials();
        if (saved is not null)
        {
            EmailBox.Text = saved.Email;
            PasswordBox.Password = saved.Password;
        }

        OpenPdfAfterSaveCheck.IsChecked = _controller.OpenPdfAfterSave;

        ForgetButton.IsEnabled = saved is not null;
        UpdateSignInEnabled();

        // Shows the current auth state (logged in / no account / error) the instant the
        // window opens, rather than leaving the status line blank until the user acts.
        ShowAuthState();
        _controller.StateChanged += OnControllerStateChanged;
        Closed += (_, _) => _controller.StateChanged -= OnControllerStateChanged;

        _initialising = false;

        Loaded += OnLoadedFreezeMinimumHeight;
    }

    /// <summary>
    /// Live-updates the status line for auth-state changes that happen outside this window's
    /// own Sign in/Forget buttons — e.g. the plan name arriving after auto-login, or a stale
    /// window still open when the state changes elsewhere.
    /// </summary>
    private void OnControllerStateChanged(object? sender, EventArgs e) => ShowAuthState();

    private void ShowAuthState()
    {
        var (message, success) = _controller.AuthState switch
        {
            AuthState.LoggedIn => (_controller.AuthMessage ?? "Logged in.", (bool?)true),
            AuthState.Error => (_controller.AuthMessage ?? "Sign-in failed.", (bool?)false),
            _ => ("No account signed in.", (bool?)null)
        };
        ShowStatus(message, success);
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
    /// Applies the host theme, then the status colours that depend on which theme won.
    /// </summary>
    internal void ApplyHostTheme()
    {
        var theme = WindowTheming.ApplyHostTheme(this);
        if (theme is not null) StatusBrushes.ApplyTo(Resources, theme);
    }

    // TextChanged and PasswordChanged have different delegate types, so they need
    // separate handlers even though both just re-evaluate the same predicate.
    private void OnEmailChanged(object sender, TextChangedEventArgs e) => UpdateSignInEnabled();

    private void OnPasswordChanged(object sender, RoutedEventArgs e) => UpdateSignInEnabled();

    private void UpdateSignInEnabled() =>
        SignInButton.IsEnabled = CredentialInputValidator.IsUsable(EmailBox.Text, PasswordBox.Password);

    private void OnOpenPdfAfterSaveChanged(object sender, RoutedEventArgs e)
    {
        if (_initialising) return;
        _controller.OpenPdfAfterSave = OpenPdfAfterSaveCheck.IsChecked == true;
    }

    private async void OnSignInClick(object sender, RoutedEventArgs e)
    {
        SetBusy(true);
        CredentialOutcome? outcome = null;
        try
        {
            ShowStatus("Signing in…", null);
            outcome = await _controller.SaveAndVerifyAsync(EmailBox.Text.Trim(), PasswordBox.Password.Trim());
        }
        finally
        {
            SetBusy(false);

            if (outcome is not null)
            {
                ShowStatus(outcome.Message, outcome.Success);
            }

            // A successful sign-in means there is now something to forget.
            ForgetButton.IsEnabled = _controller.GetSavedCredentials() is not null;
            UpdateSignInEnabled();
        }
    }

    private void OnForgetClick(object sender, RoutedEventArgs e)
    {
        var outcome = _controller.ClearCredentials();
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
