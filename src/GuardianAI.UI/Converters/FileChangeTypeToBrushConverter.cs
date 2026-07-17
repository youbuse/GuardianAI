using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;
using GuardianAI.Core.Enums;

namespace GuardianAI.UI.Converters;

/// <summary>
/// 文件变更类型 → 行颜色画刷（用于对比结果 DataGrid 行高亮）。
/// </summary>
public class FileChangeTypeToBrushConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is FileChangeType type)
        {
            return type switch
            {
                FileChangeType.Unchanged => new SolidColorBrush(Color.FromRgb(0x33, 0x33, 0x33)),
                FileChangeType.Modified  => new SolidColorBrush(Color.FromRgb(0xD3, 0x2F, 0x2F)),
                FileChangeType.Added     => new SolidColorBrush(Color.FromRgb(0x38, 0x8E, 0x3C)),
                FileChangeType.Deleted   => new SolidColorBrush(Color.FromRgb(0x75, 0x75, 0x75)),
                FileChangeType.Moved     => new SolidColorBrush(Color.FromRgb(0x19, 0x76, 0xD2)),
                _ => Brushes.Black
            };
        }
        return Brushes.Black;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => Binding.DoNothing;
}
