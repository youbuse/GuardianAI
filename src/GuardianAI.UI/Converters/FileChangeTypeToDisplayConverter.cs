using System.Globalization;
using System.Windows.Data;
using GuardianAI.Core.Enums;

namespace GuardianAI.UI.Converters;

/// <summary>
/// 文件变更类型 → 中文显示文本。
/// </summary>
public class FileChangeTypeToDisplayConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is FileChangeType type)
        {
            return type switch
            {
                FileChangeType.Unchanged => "未变化",
                FileChangeType.Modified  => "已修改",
                FileChangeType.Added     => "新增",
                FileChangeType.Deleted   => "已删除",
                FileChangeType.Moved     => "已移动/改名",
                _ => type.ToString()
            };
        }
        return value?.ToString() ?? string.Empty;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => Binding.DoNothing;
}
