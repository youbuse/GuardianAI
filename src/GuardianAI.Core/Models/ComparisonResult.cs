using GuardianAI.Core.Enums;

namespace GuardianAI.Core.Models;

/// <summary>
/// 两个快照对比的结果。
/// </summary>
public class ComparisonResult
{
    public long BaselineSnapshotId { get; set; }
    public long TargetSnapshotId { get; set; }
    public string BaselineSnapshotName { get; set; } = string.Empty;
    public string TargetSnapshotName { get; set; } = string.Empty;
    public DateTime ComparedAt { get; set; } = DateTime.UtcNow;

    public List<FileChangeRecord> Changes { get; set; } = [];

    public int UnchangedCount => Changes.Count(c => c.ChangeType == FileChangeType.Unchanged);
    public int ModifiedCount => Changes.Count(c => c.ChangeType == FileChangeType.Modified);
    public int AddedCount => Changes.Count(c => c.ChangeType == FileChangeType.Added);
    public int DeletedCount => Changes.Count(c => c.ChangeType == FileChangeType.Deleted);
    public int MovedCount => Changes.Count(c => c.ChangeType == FileChangeType.Moved);

    public bool HasChanges => Changes.Any(c => c.ChangeType != FileChangeType.Unchanged);

    public string SummaryText =>
        $"+{AddedCount}  -{DeletedCount}  ~{ModifiedCount}  →{MovedCount}";
}
