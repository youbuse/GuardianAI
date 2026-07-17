namespace GuardianAI.Core.Models;

/// <summary>
/// 异常检测阈值配置。
/// 用户决策：宽松阈值 —— MinSnapshots=2, MinDistinctPaths=2。
/// </summary>
public class DetectionThreshold
{
    public int MinSnapshots { get; set; } = 2;
    public int MinDistinctPaths { get; set; } = 2;
    public int RandomFilenameMinConfidence { get; set; } = 60;
}
