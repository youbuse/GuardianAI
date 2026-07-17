using GuardianAI.Core.Enums;

namespace GuardianAI.Core.Models;

/// <summary>
/// 同哈希改名异常记录。记录同一 Sha256 在多个快照中关联的多个不同路径。
/// </summary>
public class RenameAnomalyRecord : AnomalyRecord
{
    /// <summary>观察到的所有不同路径（按时序）。</summary>
    public List<string> ObservedPaths { get; init; } = [];

    /// <summary>出现该哈希的快照 Id 列表。</summary>
    public List<long> SnapshotIds { get; init; } = [];

    /// <summary>观察时间点列表（对应快照的创建时间）。</summary>
    public List<DateTime> ObservationTimes { get; init; } = [];

    public int DistinctPathCount => ObservedPaths.Distinct(StringComparer.OrdinalIgnoreCase).Count();
    public int SnapshotCount => SnapshotIds.Distinct().Count();
}
