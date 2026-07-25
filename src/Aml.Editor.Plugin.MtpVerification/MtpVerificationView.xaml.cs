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

        commands.Add(new PluginCommand
        {
            CommandName = "About",
            CommandToolTip = "About MTP Verification",
            Command = new RelayCommand(ShowAbout)
        });

        var credentials = new WindowsCredentialManagerStore();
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
        new SettingsWindow(_vm) { Owner = Window.GetWindow(this) }.ShowDialog();
    }

    private void ShowAbout()
    {
        new AboutWindow { Owner = Window.GetWindow(this) }.ShowDialog();
    }

    public void OnThemeChanged(ApplicationTheme theme)
    {
        var appTheme = ControlzEx.Theming.ThemeManager.Current.DetectTheme(Application.Current);
        if (appTheme is null) return;
        ControlzEx.Theming.ThemeManager.Current.ChangeTheme(this, Resources, appTheme);
        StatusBrushes.ApplyTo(Resources, appTheme);
    }
}
