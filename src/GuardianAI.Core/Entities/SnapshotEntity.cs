namespace GuardianAI.Core.Entities;

/// <summary>
/// 快照实体。每次扫描结果可保存为命名快照。
/// 工作区快照 Id = <see cref="WorkspaceId"/>（0），表示当前扫描的瞬时数据。
/// </summary>
public class SnapshotEntity
{
    public long Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string ScanPath { get; set; } = string.Empty;
    public bool IsBaseline { get; set; }
    public bool IsWorkspace { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>工作区快照的固定 Id。</summary>
    public const long WorkspaceId = 0;

    /// <summary>是否为工作区快照。</summary>
    public bool IsWorkspaceSnapshot => Id == WorkspaceId;
}
