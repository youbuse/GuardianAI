using GuardianAI.Core.Enums;

namespace GuardianAI.Core.Models;

/// <summary>
/// 异常检测报告。聚合多个 detector 的结果。
/// </summary>
public class AnomalyReport
{
    public DateTime GeneratedAt { get; set; } = DateTime.UtcNow;
    public DetectionScope Scope { get; set; } = new();

    /// <summary>多态混合的异常记录列表。</summary>
    public List<AnomalyRecord> Anomalies { get; set; } = [];

    public int TotalCount => Anomalies.Count;
    public int CriticalCount => Anomalies.Count(a => a.Severity == Severity.Critical);
    public int WarningCount => Anomalies.Count(a => a.Severity == Severity.Warning);

    public IEnumerable<RenameAnomalyRecord> RenameAnomalies =>
        Anomalies.OfType<RenameAnomalyRecord>();

    public string SummaryText => $"共 {TotalCount} 项（严重 {CriticalCount}，警告 {WarningCount}）";
}
