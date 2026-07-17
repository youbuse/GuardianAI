using GuardianAI.Core.Enums;

namespace GuardianAI.Core.Models;

/// <summary>
/// 单条文件变更记录（快照对比结果的一项）。
/// </summary>
public class FileChangeRecord
{
    public string FilePath { get; set; } = string.Empty;

    /// <summary>Moved 时的原路径，其它类型为 null。</summary>
    public string? OldFilePath { get; set; }

    public FileChangeType ChangeType { get; set; }

    public string? OldSha256 { get; set; }
    public string? NewSha256 { get; set; }
    public long? OldSize { get; set; }
    public long? NewSize { get; set; }
}
