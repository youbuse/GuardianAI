using GuardianAI.Core.Enums;

namespace GuardianAI.Core.Models;

/// <summary>
/// 异常记录抽象基类。支持多态，便于 IAnomalyDetectionService 聚合多种 detector 的结果。
/// 每种异常类型派生一个子类（如 <see cref="RenameAnomalyRecord"/>）。
/// </summary>
public abstract class AnomalyRecord
{
    public AnomalyType Type { get; init; }
    public Severity Severity { get; init; } = Severity.Warning;

    /// <summary>主对象哈希（如有）。</summary>
    public string Sha256 { get; init; } = string.Empty;

    public string Description { get; init; } = string.Empty;

    public DateTime DetectedAt { get; init; } = DateTime.UtcNow;
}
