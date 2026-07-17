using System.Linq;
using GuardianAI.Core.Entities;
using GuardianAI.Core.Enums;
using GuardianAI.Core.Interfaces.Repositories;
using GuardianAI.Core.Interfaces.Services;
using GuardianAI.Core.Models;

namespace GuardianAI.Analytics.Engine;

/// <summary>
/// 快照对比服务。对比两个快照的文件差异，输出 5 分类变更记录。
/// Moved 检测：路径不同但哈希相同 → 文件被移动/改名。
/// </summary>
public class ComparisonService : IComparisonService
{
    private readonly ISnapshotRepository _repository;

    public ComparisonService(ISnapshotRepository repository)
    {
        _repository = repository;
    }

    public async Task<ComparisonResult> CompareAsync(long baselineSnapshotId, long targetSnapshotId, CancellationToken ct = default)
    {
        var baseline = await _repository.GetSnapshotAsync(baselineSnapshotId, ct)
            ?? throw new ArgumentException($"基线快照 {baselineSnapshotId} 不存在", nameof(baselineSnapshotId));
        var target = await _repository.GetSnapshotAsync(targetSnapshotId, ct)
            ?? throw new ArgumentException($"目标快照 {targetSnapshotId} 不存在", nameof(targetSnapshotId));

        var baselineFiles = await _repository.GetSnapshotFilesAsync(baselineSnapshotId, ct);
        var targetFiles = await _repository.GetSnapshotFilesAsync(targetSnapshotId, ct);

        return BuildResult(baseline, target, baselineFiles, targetFiles);
    }

    public async Task<ComparisonResult> CompareWithWorkspaceAsync(long baselineSnapshotId, CancellationToken ct = default)
    {
        var baseline = await _repository.GetSnapshotAsync(baselineSnapshotId, ct)
            ?? throw new ArgumentException($"基线快照 {baselineSnapshotId} 不存在", nameof(baselineSnapshotId));

        var baselineFiles = await _repository.GetSnapshotFilesAsync(baselineSnapshotId, ct);
        var workspaceFiles = await _repository.GetWorkspaceFilesAsync(limit: int.MaxValue, ct);

        var workspaceSnapshot = new SnapshotEntity
        {
            Id = SnapshotEntity.WorkspaceId,
            Name = "工作区",
            CreatedAt = DateTime.UtcNow
        };

        return BuildResult(baseline, workspaceSnapshot, baselineFiles, workspaceFiles);
    }

    public async Task<ComparisonResult?> CompareIncrementalAsync(CancellationToken ct = default)
    {
        var snapshots = await _repository.GetAllSnapshotsAsync(ct);
        var baselineSnapshot = snapshots.FirstOrDefault(s => s.IsBaseline) 
            ?? snapshots.OrderByDescending(s => s.CreatedAt).FirstOrDefault();

        if (baselineSnapshot == null)
            return null;

        var baselineFiles = await _repository.GetSnapshotFilesAsync(baselineSnapshot.Id, ct);
        var workspaceFiles = await _repository.GetWorkspaceFilesAsync(limit: int.MaxValue, ct);

        var workspaceSnapshot = new SnapshotEntity
        {
            Id = SnapshotEntity.WorkspaceId,
            Name = "工作区",
            CreatedAt = DateTime.UtcNow
        };

        return BuildResult(baselineSnapshot, workspaceSnapshot, baselineFiles, workspaceFiles);
    }

    private static ComparisonResult BuildResult(
        SnapshotEntity baseline, SnapshotEntity target,
        IReadOnlyList<SnapshotFileEntity> baselineFiles, IReadOnlyList<SnapshotFileEntity> targetFiles)
    {
        var baselineByPath = baselineFiles.ToDictionary(f => f.FilePath, StringComparer.OrdinalIgnoreCase);
        var targetByPath = targetFiles.ToDictionary(f => f.FilePath, StringComparer.OrdinalIgnoreCase);

        // 按哈希索引 baseline（用于 Moved 检测）：同一哈希可能对应多个路径
        var baselineByHash = baselineFiles
            .GroupBy(f => f.Sha256, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);

        var result = new ComparisonResult
        {
            BaselineSnapshotId = baseline.Id,
            TargetSnapshotId = target.Id,
            BaselineSnapshotName = baseline.Name,
            TargetSnapshotName = target.Name
        };

        // 记录已被识别为 Moved 的旧路径，避免在第二遍被误判为 Deleted
        var movedOldPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        // 第一遍：遍历 target，判定 Unchanged / Modified / Added / Moved
        foreach (var tf in targetFiles)
        {
            if (baselineByPath.TryGetValue(tf.FilePath, out var bf))
            {
                // 路径相同：比较哈希
                if (string.Equals(bf.Sha256, tf.Sha256, StringComparison.OrdinalIgnoreCase))
                {
                    result.Changes.Add(new FileChangeRecord
                    {
                        FilePath = tf.FilePath,
                        ChangeType = FileChangeType.Unchanged,
                        OldSha256 = bf.Sha256, NewSha256 = tf.Sha256,
                        OldSize = bf.FileSize, NewSize = tf.FileSize
                    });
                }
                else
                {
                    result.Changes.Add(new FileChangeRecord
                    {
                        FilePath = tf.FilePath,
                        ChangeType = FileChangeType.Modified,
                        OldSha256 = bf.Sha256, NewSha256 = tf.Sha256,
                        OldSize = bf.FileSize, NewSize = tf.FileSize
                    });
                }
            }
            else
            {
                // 路径在 baseline 不存在：检查是否是 Moved（哈希在 baseline 其它路径出现过）
                if (baselineByHash.TryGetValue(tf.Sha256, out var hashMatches) && hashMatches.Count > 0)
                {
                    // 选第一个未在 target 中存在的旧路径作为 OldFilePath
                    var oldPath = hashMatches
                        .Select(h => h.FilePath)
                        .FirstOrDefault(p => !targetByPath.ContainsKey(p))
                        ?? hashMatches[0].FilePath;

                    movedOldPaths.Add(oldPath);
                    result.Changes.Add(new FileChangeRecord
                    {
                        FilePath = tf.FilePath,
                        OldFilePath = oldPath,
                        ChangeType = FileChangeType.Moved,
                        OldSha256 = tf.Sha256, NewSha256 = tf.Sha256,
                        OldSize = tf.FileSize, NewSize = tf.FileSize
                    });
                }
                else
                {
                    result.Changes.Add(new FileChangeRecord
                    {
                        FilePath = tf.FilePath,
                        ChangeType = FileChangeType.Added,
                        NewSha256 = tf.Sha256,
                        NewSize = tf.FileSize
                    });
                }
            }
        }

        // 第二遍：遍历 baseline，判定 Deleted（排除已被 Moved 的旧路径）
        foreach (var bf in baselineFiles)
        {
            if (!targetByPath.ContainsKey(bf.FilePath) && !movedOldPaths.Contains(bf.FilePath))
            {
                result.Changes.Add(new FileChangeRecord
                {
                    FilePath = bf.FilePath,
                    ChangeType = FileChangeType.Deleted,
                    OldSha256 = bf.Sha256,
                    OldSize = bf.FileSize
                });
            }
        }

        return result;
    }
}
