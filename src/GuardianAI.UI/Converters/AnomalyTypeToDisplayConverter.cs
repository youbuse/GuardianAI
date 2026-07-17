using System.Globalization;
using System.Windows.Data;
using GuardianAI.Core.Enums;

namespace GuardianAI.UI.Converters;

/// <summary>
/// 异常类型 → 中文显示文本。
/// </summary>
public class AnomalyTypeToDisplayConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is AnomalyType type)
        {
            return type switch
            {
                AnomalyType.HashRenaming     => "哈希改名",
                AnomalyType.SizeAnomaly      => "大小异常",
                AnomalyType.PathAnomaly      => "路径异常",
                AnomalyType.TimestampAnomaly => "时间戳异常",
                AnomalyType.HashCollision    => "哈希碰撞",
                AnomalyType.RandomFilename   => "随机文件名",
                _ => type.ToString()
            };
        }
        return value?.ToString() ?? string.Empty;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => Binding.DoNothing;
}
