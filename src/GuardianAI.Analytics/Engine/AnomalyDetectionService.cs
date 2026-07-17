using System.Linq;
using GuardianAI.Core.Enums;
using GuardianAI.Core.Interfaces.Repositories;
using GuardianAI.Core.Interfaces.Services;
using GuardianAI.Core.Models;

namespace GuardianAI.Analytics.Engine;

/// <summary>
/// 异常检测聚合服务。聚合所有注册的 <see cref="IAnomalyDetector"/> 实现，
/// 提供统一调用入口。新规则只需实现 IAnomalyDetector 并在 DI 注册即可自动纳入。
/// 单个 detector 失败不影响其它 detector 执行。
/// </summary>
public class AnomalyDetectionService : IAnomalyDetectionService
{
    private readonly IReadOnlyList<IAnomalyDetector> _detectors;
    private readonly ISnapshotRepository _repository;

    public AnomalyDetectionService(
        IEnumerable<IAnomalyDetector> detectors,
        ISnapshotRepository repository)
    {
        _detectors = detectors.ToList();
        _repository = repository;
    }

    public IReadOnlyCollection<AnomalyType> RegisteredDetectors =>
        _detectors.Select(d => d.DetectorType).ToList();

    public Task<AnomalyReport> DetectAsync(DetectionScope scope, CancellationToken ct = default)
    {
        return DetectAsync(scope, _detectors.Select(d => d.DetectorType), ct);
    }

    public async Task<AnomalyReport> DetectAsync(
        DetectionScope scope, IEnumerable<AnomalyType> enabledTypes, CancellationToken ct = default)
    {
        return await DetectAsync(scope, new DetectionThreshold(), ct);
    }

    public async Task<AnomalyReport> DetectAsync(
        DetectionScope scope, DetectionThreshold threshold, CancellationToken ct = default)
    {
        var context = new AnomalyDetectionContext
        {
            Repository = _repository,
            Scope = scope,
            Threshold = threshold,
            CancellationToken = ct
        };

        var report = new AnomalyReport { Scope = scope };

        foreach (var detector in _detectors)
        {
            try
            {
                var records = await detector.DetectAsync(context, ct);
                report.Anomalies.AddRange(records);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch
            {
            }
        }

        report.Anomalies = report.Anomalies
            .OrderByDescending(a => a.Severity)
            .ThenBy(a => a.Type)
            .ToList();

        return report;
    }
}
