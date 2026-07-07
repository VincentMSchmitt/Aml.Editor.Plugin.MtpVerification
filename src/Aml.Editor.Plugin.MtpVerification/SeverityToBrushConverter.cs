using System;
using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;
using Aml.Editor.Plugin.MtpVerification.Core.Models;

namespace Aml.Editor.Plugin.MtpVerification;

public sealed class SeverityToBrushConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        => value is Severity s
            ? s switch
            {
                Severity.Information => Brushes.SteelBlue,
                Severity.Recommendation => Brushes.DarkCyan,
                Severity.Warning => Brushes.DarkOrange,
                Severity.Error => Brushes.Firebrick,
                Severity.Critical => Brushes.DarkRed,
                _ => Brushes.Gray
            }
            : Brushes.Gray;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
