using GuardianAI.Core.Entities;

namespace GuardianAI.Infrastructure.Data.Models;

/// <summary>
/// SnapshotFiles 表的 DTO，与 <see cref="SnapshotFileEntity"/> 互转。
/// </summary>
internal class SnapshotFileDto
{
    public long Id { get; set; }
    public long SnapshotId { get; set; }
    public string FilePath { get; set; } = string.Empty;
    public string Sha256 { get; set; } = string.Empty;
    public string Md5 { get; set; } = string.Empty;
    public long FileSize { get; set; }
    public DateTime CapturedAt { get; set; }

    public SnapshotFileEntity ToEntity() => new()
    {
        Id = Id,
        SnapshotId = SnapshotId,
        FilePath = FilePath,
        Sha256 = Sha256,
        Md5 = Md5,
        FileSize = FileSize,
        CapturedAt = CapturedAt
    };

    public static SnapshotFileDto FromEntity(SnapshotFileEntity e) => new()
    {
        Id = e.Id,
        SnapshotId = e.SnapshotId,
        FilePath = e.FilePath,
        Sha256 = e.Sha256,
        Md5 = e.Md5,
        FileSize = e.FileSize,
        CapturedAt = e.CapturedAt
    };
}
