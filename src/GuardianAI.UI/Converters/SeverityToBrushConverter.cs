using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;
using GuardianAI.Core.Enums;

namespace GuardianAI.UI.Converters;

/// <summary>
/// 严重度 → 颜色画刷（用于异常报告行/单元格高亮）。
/// </summary>
public class SeverityToBrushConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is Severity severity)
        {
            return severity switch
            {
                Severity.Critical => new SolidColorBrush(Color.FromRgb(0xD3, 0x2F, 0x2F)),
                Severity.Warning  => new SolidColorBrush(Color.FromRgb(0xF5, 0x7C, 0x00)),
                Severity.Info     => new SolidColorBrush(Color.FromRgb(0x75, 0x75, 0x75)),
                _ => Brushes.Black
            };
        }
        return Brushes.Black;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => Binding.DoNothing;
}
