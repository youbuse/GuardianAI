using GuardianAI.Core.Interfaces.Repositories;

namespace GuardianAI.Core.Models;

/// <summary>
/// 异常检测器调用上下文。封装检测所需的仓库、范围、阈值与取消令牌。
/// </summary>
public class AnomalyDetectionContext
{
    public required ISnapshotRepository Repository { get; init; }
    public DetectionScope Scope { get; init; } = new();
    public DetectionThreshold Threshold { get; init; } = new();
    public CancellationToken CancellationToken { get; init; }
}
