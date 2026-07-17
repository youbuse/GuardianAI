using GuardianAI.Core.Entities;

namespace GuardianAI.Infrastructure.Data.Models;

/// <summary>
/// Snapshots 表的 DTO。SQLite 无 bool，用 long (0/1) 存储，与 Entity 互转。
/// </summary>
internal class SnapshotDto
{
    public long Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string ScanPath { get; set; } = string.Empty;

    /// <summary>SQLite bool 字段：0=false, 1=true。</summary>
    public long IsBaseline { get; set; }

    public long IsWorkspace { get; set; }

    public DateTime CreatedAt { get; set; }

    public SnapshotEntity ToEntity() => new()
    {
        Id = Id,
        Name = Name,
        Description = Description,
        ScanPath = ScanPath,
        IsBaseline = IsBaseline != 0,
        IsWorkspace = IsWorkspace != 0,
        CreatedAt = CreatedAt
    };

    public static SnapshotDto FromEntity(SnapshotEntity e) => new()
    {
        Id = e.Id,
        Name = e.Name,
        Description = e.Description,
        ScanPath = e.ScanPath,
        IsBaseline = e.IsBaseline ? 1 : 0,
        IsWorkspace = e.IsWorkspace ? 1 : 0,
        CreatedAt = e.CreatedAt
    };
}
