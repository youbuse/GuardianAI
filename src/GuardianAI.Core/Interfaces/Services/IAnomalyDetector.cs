using GuardianAI.Core.Enums;
using GuardianAI.Core.Models;

namespace GuardianAI.Core.Interfaces.Services;

/// <summary>
/// 异常检测规则接口（可插拔）。每个实现代表一类检测规则，
/// 由 <see cref="IAnomalyDetectionService"/> 聚合调用。
/// 未来扩展新规则只需实现此接口并注册到 DI。
/// </summary>
public interface IAnomalyDetector
{
    /// <summary>该检测器处理的异常类型。</summary>
    AnomalyType DetectorType { get; }

    /// <summary>规则显示名称（用于 UI 展示）。</summary>
    string DisplayName { get; }

    /// <summary>执行检测，返回命中的异常记录。</summary>
    Task<IReadOnlyList<AnomalyRecord>> DetectAsync(AnomalyDetectionContext context, CancellationToken ct = default);
}
