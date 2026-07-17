using GuardianAI.Core.Entities;

namespace GuardianAI.Core.Interfaces.Repositories;

/// <summary>
/// 快照仓储接口。管理工作区（SnapshotId=0）与命名快照，提供哈希历史查询用于异常检测。
/// </summary>
public interface ISnapshotRepository
{
    // ===== 工作区操作（SnapshotId = SnapshotEntity.WorkspaceId = 0） =====

    /// <summary>清空工作区所有文件记录（扫描前调用）。</summary>
    Task ClearWorkspaceAsync(CancellationToken ct = default);

    /// <summary>添加单个文件到工作区（Upsert 语义，按 (SnapshotId, FilePath) 去重）。</summary>
    Task AddWorkspaceFileAsync(SnapshotFileEntity file, CancellationToken ct = default);

    /// <summary>批量添加文件到工作区。</summary>
    Task<int> AddWorkspaceFilesAsync(IEnumerable<SnapshotFileEntity> files, CancellationToken ct = default);

    /// <summary>更新工作区快照的扫描路径（供后续 PromoteWorkspace 携带）。</summary>
    Task UpdateWorkspaceScanPathAsync(string scanPath, CancellationToken ct = default);

    /// <summary>获取工作区文件列表。</summary>
    Task<IReadOnlyList<SnapshotFileEntity>> GetWorkspaceFilesAsync(int limit = 1000, CancellationToken ct = default);

    /// <summary>获取工作区文件数量。</summary>
    Task<int> GetWorkspaceFileCountAsync(CancellationToken ct = default);

    // ===== 命名快照 CRUD =====

    /// <summary>创建命名快照（不拷贝工作区，仅创建空快照记录）。</summary>
    Task<SnapshotEntity> CreateSnapshotAsync(string name, string? description, string scanPath, CancellationToken ct = default);

    Task<SnapshotEntity?> GetSnapshotAsync(long id, CancellationToken ct = default);

    /// <summary>获取所有命名快照（不含工作区），按创建时间倒序。</summary>
    Task<IReadOnlyList<SnapshotEntity>> GetAllSnapshotsAsync(CancellationToken ct = default);

    /// <summary>获取最近 N 次命名快照（不含工作区）。</summary>
    Task<IReadOnlyList<SnapshotEntity>> GetRecentSnapshotsAsync(int count, CancellationToken ct = default);

    Task RenameSnapshotAsync(long id, string newName, CancellationToken ct = default);

    Task UpdateSnapshotDescriptionAsync(long id, string? description, CancellationToken ct = default);

    /// <summary>设置/取消基线标志。设为基线时自动清除其它快照的基线标志（同时仅一个基线）。</summary>
    Task SetBaselineAsync(long id, bool isBaseline, CancellationToken ct = default);

    /// <summary>删除命名快照（CASCADE 自动清理其文件记录）。拒绝删除工作区。</summary>
    Task DeleteSnapshotAsync(long id, CancellationToken ct = default);

    // ===== 快照文件查询 =====

    Task<IReadOnlyList<SnapshotFileEntity>> GetSnapshotFilesAsync(long snapshotId, CancellationToken ct = default);

    Task<int> GetSnapshotFileCountAsync(long snapshotId, CancellationToken ct = default);

    // ===== 工作区提升为命名快照（原子拷贝） =====

    /// <summary>把当前工作区内容拷贝为新的命名快照（事务包裹，工作区保持不变）。</summary>
    Task<SnapshotEntity> PromoteWorkspaceAsync(string name, string? description, CancellationToken ct = default);

    // ===== 哈希历史查询（异常检测用） =====

    /// <summary>取指定哈希在最近 N 次快照（可选含工作区）的所有出现记录。</summary>
    Task<IReadOnlyList<SnapshotFileEntity>> GetHashHistoryAsync(
        string sha256, int recentSnapshotCount, bool includeWorkspace = true, CancellationToken ct = default);

    /// <summary>取最近 N 次快照中所有 (Sha256 -> 出现记录列表) 的聚合视图（用于改名检测批量扫描）。</summary>
    Task<IReadOnlyDictionary<string, List<SnapshotFileEntity>>> GetHashPathHistoryAsync(
        int recentSnapshotCount, bool includeWorkspace = true, int? timeWindowHours = null, CancellationToken ct = default);

    /// <summary>取最近 N 次快照（可选含工作区）中的所有文件记录（用于随机文件名检测）。</summary>
    Task<IReadOnlyList<SnapshotFileEntity>> GetFilesForDetectionAsync(
        int recentSnapshotCount, bool includeWorkspace = true, CancellationToken ct = default);
}
