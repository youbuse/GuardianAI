namespace GuardianAI.Core.Entities;

/// <summary>
/// 快照内的文件记录。同一快照内 (SnapshotId, FilePath) 唯一。
/// 不同快照可能记录同一哈希的不同路径（用于改名检测）。
/// </summary>
public class SnapshotFileEntity
{
    private string _sha256 = string.Empty;

    public long Id { get; set; }

    public long SnapshotId { get; set; }

    public string FilePath { get; set; } = string.Empty;

    /// <summary>SHA-256 哈希，非空校验（复用 FileEntity 的校验模式）。</summary>
    public string Sha256
    {
        get => _sha256;
        set => _sha256 = string.IsNullOrWhiteSpace(value)
            ? throw new ArgumentException("Sha256 cannot be null or whitespace.", nameof(value))
            : value;
    }

    public string Md5 { get; set; } = string.Empty;

    public long FileSize { get; set; }

    public DateTime CapturedAt { get; set; } = DateTime.UtcNow;
}
