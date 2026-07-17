using GuardianAI.Core.Enums;
using GuardianAI.Core.Models;

namespace GuardianAI.Core.Interfaces.Services;

/// <summary>
/// 异常检测聚合服务。聚合所有注册的 <see cref="IAnomalyDetector"/> 实现，
/// 提供统一调用入口。新规则只需实现 IAnomalyDetector 并在 DI 注册即可自动纳入。
/// </summary>
public interface IAnomalyDetectionService
{
    /// <summary>已注册的检测器类型集合。</summary>
    IReadOnlyCollection<AnomalyType> RegisteredDetectors { get; }

    /// <summary>执行所有已注册检测器，聚合结果。</summary>
    Task<AnomalyReport> DetectAsync(DetectionScope scope, CancellationToken ct = default);

    /// <summary>仅执行指定类型的检测器。</summary>
    Task<AnomalyReport> DetectAsync(DetectionScope scope, IEnumerable<AnomalyType> enabledTypes, CancellationToken ct = default);

    /// <summary>执行所有已注册检测器，使用自定义阈值配置。</summary>
    Task<AnomalyReport> DetectAsync(DetectionScope scope, DetectionThreshold threshold, CancellationToken ct = default);
}
