using System.Windows;
using ControlzEx.Theming;

namespace Aml.Editor.Plugin.MtpVerification.Theming;

/// <summary>
/// Pulls the host editor's current MahApps/ControlzEx theme into a window's own resources,
/// so both the title-bar chrome and the body follow the editor's theme — and so the
/// MetroWindow template finds its theme resources even if the host never registered them.
/// Without this, MahApps.Brushes.* resolves to nothing and text falls back to black.
/// </summary>
internal static class WindowTheming
{
    /// <summary>Returns the theme that was applied, or null when none could be resolved.</summary>
    internal static Theme? ApplyHostTheme(Window window)
    {
        var manager = ThemeManager.Current;
        var theme = Application.Current is null ? null : manager.DetectTheme(Application.Current);
        theme ??= manager.GetTheme("Light.Blue");
        if (theme is null) return null;

        manager.ChangeTheme(window, window.Resources, theme);
        return theme;
    }
}
