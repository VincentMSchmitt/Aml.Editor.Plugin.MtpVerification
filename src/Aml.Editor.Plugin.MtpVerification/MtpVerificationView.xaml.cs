using System;
using System.Net.Http;
using System.Windows;
using Aml.Editor.Plugin.Contracts;
using Aml.Editor.Plugin.Contracts.Commanding;
using Aml.Editor.Plugin.MtpVerification.Core.Services;
using Aml.Editor.Plugin.WPFBase;
using Microsoft.Win32;

namespace Aml.Editor.Plugin.MtpVerification;

public partial class MtpVerificationView : PluginViewBase, ISupportsThemes, IEditorCommanding
{
    private static readonly HttpClient Http = new()
    {
        BaseAddress = new Uri("https://api.mtp.semodia.com/v1/")
    };

    private readonly MtpVerificationViewModel _vm;

    public override bool CanClose => true;

    public override string PackageName => "Aml.Editor.Plugin.MtpVerification";

    public CommandExecution EditorCommand { get; set; } = null!;

    public MtpVerificationView()
    {
        InitializeComponent();
        DisplayName = "MTP Verification";

        var credentials = new DpapiCredentialStore();
        var authClient = new SemodiaAuthClient(Http);
        var client = new SemodiaMtpClient(Http);
        var orchestrator = new ValidationOrchestrator(
            new LocalPreflightValidator(), authClient, client, credentials);

        _vm = new MtpVerificationViewModel(
            new MtpContainerReader(), orchestrator, credentials, authClient, PickContainer, OpenInEditor);
        DataContext = _vm;
    }

    private static string? PickContainer()
    {
        var dlg = new OpenFileDialog
        {
            Filter = "MTP container (*.mtp;*.amlx;*.zip)|*.mtp;*.amlx;*.zip|All files (*.*)|*.*",
            Title = "Open MTP container"
        };
        return dlg.ShowDialog() == true ? dlg.FileName : null;
    }

    private string? OpenInEditor(string amlPath)
    {
        try
        {
            if (!this.OpenCAEXFile(amlPath, out var args))
                return args.Cancelled ? "cancelled" : "editor could not open the file";
        }
        catch (Exception ex)
        {
            return $"unavailable ({ex.Message})";
        }
        return null;
    }

    private void OnSettingsClick(object sender, RoutedEventArgs e)
    {
        var win = new Window
        {
            Title = "MTP Verification — Settings",
            Width = 380, Height = 210, WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Owner = Window.GetWindow(this)
        };
        var emailBox = new System.Windows.Controls.TextBox { Margin = new Thickness(12, 4, 12, 4) };
        var passwordBox = new System.Windows.Controls.PasswordBox { Margin = new Thickness(12, 4, 12, 4) };
        var ok = new System.Windows.Controls.Button
        {
            Content = "Sign in", Width = 80, Margin = new Thickness(12),
            HorizontalAlignment = HorizontalAlignment.Right
        };
        var panel = new System.Windows.Controls.StackPanel();
        panel.Children.Add(new System.Windows.Controls.TextBlock
        {
            Text = "Semodia account email:", Margin = new Thickness(12, 12, 12, 0)
        });
        panel.Children.Add(emailBox);
        panel.Children.Add(new System.Windows.Controls.TextBlock
        {
            Text = "Password:", Margin = new Thickness(12, 8, 12, 0)
        });
        panel.Children.Add(passwordBox);
        panel.Children.Add(ok);
        win.Content = panel;
        ok.Click += (_, _) => { win.DialogResult = true; win.Close(); };

        if (win.ShowDialog() == true
            && !string.IsNullOrWhiteSpace(emailBox.Text)
            && !string.IsNullOrWhiteSpace(passwordBox.Password))
        {
            _vm.SaveCredentials(emailBox.Text.Trim(), passwordBox.Password.Trim());
        }
    }

    public void OnThemeChanged(ApplicationTheme theme)
    {
        var appTheme = ControlzEx.Theming.ThemeManager.Current.DetectTheme(Application.Current);
        if (appTheme is null) return;
        ControlzEx.Theming.ThemeManager.Current.ChangeTheme(this, Resources, appTheme);
    }
}
