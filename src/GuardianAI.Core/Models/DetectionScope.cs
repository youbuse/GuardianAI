namespace GuardianAI.Core.Models;

/// <summary>
/// 异常检测范围配置。
/// </summary>
public class DetectionScope
{
    /// <summary>检测范围：最近 N 次快照（不含工作区时纯历史快照）。默认 5。</summary>
    public int RecentSnapshotCount { get; set; } = 5;

    /// <summary>是否把工作区（SnapshotId=0）纳入检测。默认 true。</summary>
    public bool IncludeWorkspace { get; set; } = true;
}
