using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Navigation;
using MahApps.Metro.Controls;

namespace Aml.Editor.Plugin.MtpVerification;

public partial class AboutWindow : MetroWindow
{
    public AboutWindow()
    {
        InitializeComponent();

        // Clamp to the work area: on a 1366x768 laptop, or any 1080p display at Windows'
        // default 125%/150% scaling, the XAML-declared Height="900" exceeds the work area.
        // Since the window centres on a typically-maximized editor, the overflow splits
        // top and bottom — the title bar goes off-screen above and the CLOSE footer below.
        // The body ScrollViewer already handles any resulting body-content overflow.
        MaxHeight = SystemParameters.WorkArea.Height;
        Height = Math.Min(900, SystemParameters.WorkArea.Height - 48);

        ApplyHostTheme();
    }

    /// <summary>
    /// Pulls the host editor's current MahApps/ControlzEx theme into this window's own
    /// resources so the title bar chrome matches the editor, and so the MetroWindow
    /// template finds its theme resources even if the host has not registered them.
    /// Only the chrome follows the theme — the body palette is deliberately static.
    /// </summary>
    private void ApplyHostTheme()
    {
        var manager = ControlzEx.Theming.ThemeManager.Current;
        var theme = Application.Current is null ? null : manager.DetectTheme(Application.Current);
        theme ??= manager.GetTheme("Light.Blue");
        if (theme is not null)
            manager.ChangeTheme(this, Resources, theme);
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

    private void OnCloseClick(object sender, RoutedEventArgs e) => Close();
}
