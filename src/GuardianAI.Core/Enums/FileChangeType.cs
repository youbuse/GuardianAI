namespace GuardianAI.Core.Enums;

/// <summary>
/// 文件变更类型（快照对比结果分类）。
/// </summary>
public enum FileChangeType
{
    /// <summary>未变化：路径相同且哈希相同。</summary>
    Unchanged = 0,

    /// <summary>已修改：路径相同但哈希不同（可能被篡改/更新）。</summary>
    Modified = 1,

    /// <summary>新增：目标快照有，基线快照无。</summary>
    Added = 2,

    /// <summary>已删除：基线快照有，目标快照无。</summary>
    Deleted = 3,

    /// <summary>已移动/改名：路径不同但哈希相同。</summary>
    Moved = 4
}
