using GuardianAI.Core.Models;

namespace GuardianAI.Core.Interfaces.Services;

/// <summary>
/// 快照对比服务接口。对比两个快照的文件差异，输出 5 分类变更记录。
/// </summary>
public interface IComparisonService
{
    /// <summary>对比两个命名快照。</summary>
    Task<ComparisonResult> CompareAsync(long baselineSnapshotId, long targetSnapshotId, CancellationToken ct = default);

    /// <summary>对比命名快照 vs 当前工作区。</summary>
    Task<ComparisonResult> CompareWithWorkspaceAsync(long baselineSnapshotId, CancellationToken ct = default);

    /// <summary>增量对比：工作区 vs 最近基线快照。</summary>
    Task<ComparisonResult?> CompareIncrementalAsync(CancellationToken ct = default);
}
