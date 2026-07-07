using System;
using System.Net.Http;
using System.Windows;
using Aml.Editor.Plugin.Contract;
using Aml.Editor.Plugin.MtpVerification.Core.Services;
using Microsoft.Win32;

namespace Aml.Editor.Plugin.MtpVerification;

public partial class MtpVerificationView : PluginViewBase, ISupportsThemes
{
    private static readonly HttpClient Http = new()
    {
        BaseAddress = new Uri("https://api.mtp.semodia.com/v2/")
    };

    private readonly MtpVerificationViewModel _vm;

    public MtpVerificationView()
    {
        InitializeComponent();
        DisplayName = "MTP Verification";

        var secrets = new DpapiSecretStore();
        var client = new SemodiaMtpClient(Http);
        var orchestrator = new ValidationOrchestrator(
            new LocalPreflightValidator(), client, new ValidationReportMapper(), secrets);

        _vm = new MtpVerificationViewModel(
            new MtpContainerReader(), orchestrator, secrets, client, PickContainer);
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

    private void OnSettingsClick(object sender, RoutedEventArgs e)
    {
        var input = Microsoft.VisualBasic.Interaction.InputBox(
            "Enter your Semodia API key:", "MTP Verification — Settings", "");
        if (!string.IsNullOrWhiteSpace(input)) _vm.SaveKey(input.Trim());
    }

    public void OnThemeChanged(ApplicationTheme theme)
    {
        var appTheme = ControlzEx.Theming.ThemeManager.Current.DetectTheme(Application.Current);
        if (appTheme is null) return;
        ControlzEx.Theming.ThemeManager.Current.ChangeTheme(this, Resources, appTheme);
    }
}
