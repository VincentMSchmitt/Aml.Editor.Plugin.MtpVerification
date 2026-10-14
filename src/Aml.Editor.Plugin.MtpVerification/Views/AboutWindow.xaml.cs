using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Navigation;
using MahApps.Metro.Controls;

namespace Aml.Editor.Plugin.MtpVerification.Views;

/// <summary>
/// The About window: plugin version, the standards it implements, and its acknowledgements.
/// </summary>
public partial class AboutWindow : MetroWindow
{
    /// <summary>Creates the window, stamped with the running version and themed to match the host.</summary>
    public AboutWindow()
    {
        InitializeComponent();
        VersionRun.Text = PluginVersion.Current;

        // Clamp to the work area. At the XAML-declared Height="600" this rarely fires, but
        // it remains the only guard against an off-screen title bar on a heavily DPI-scaled
        // display: the window centres on a typically-maximized editor, so any overflow
        // splits top and bottom and takes the title bar with it.
        // The body ScrollViewer already handles any resulting body-content overflow.
        MaxHeight = SystemParameters.WorkArea.Height;
        Height = Math.Min(600, SystemParameters.WorkArea.Height - 48);

        ApplyHostTheme();
    }

    /// <summary>
    /// Pulls the host editor's current MahApps/ControlzEx theme into this window's own
    /// resources so the title bar chrome matches the editor, and so the MetroWindow
    /// template finds its theme resources even if the host has not registered them.
    /// The body binds to the merged MahApps.Brushes.* keys via DynamicResource, so both
    /// the chrome and the body follow the editor's light/dark theme.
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
