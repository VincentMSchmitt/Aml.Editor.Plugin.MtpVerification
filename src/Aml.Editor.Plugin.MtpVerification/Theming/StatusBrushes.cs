using System.Windows;
using System.Windows.Media;
using ControlzEx.Theming;

namespace Aml.Editor.Plugin.MtpVerification.Theming;

/// <summary>
/// The status line's success and error colours, defined once and applied to every window
/// that shows status text. The light-theme pair is unreadable on the dark theme background
/// and vice versa, so each theme gets its own pair rather than one compromise colour.
/// </summary>
internal static class StatusBrushes
{
    internal const string SuccessKey = "Status.Success.Brush";
    internal const string ErrorKey = "Status.Error.Brush";

    internal static void ApplyTo(ResourceDictionary resources, Theme theme)
    {
        var isDark = theme.BaseColorScheme == ThemeManager.BaseColorDark;
        resources[SuccessKey] = Brush(isDark ? "#66BB6A" : "#1B8A3D");
        resources[ErrorKey] = Brush(isDark ? "#EF5350" : "#C62828");
    }

    private static SolidColorBrush Brush(string hex) =>
        new((Color)ColorConverter.ConvertFromString(hex)!);
}
