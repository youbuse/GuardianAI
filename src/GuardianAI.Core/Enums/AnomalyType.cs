namespace GuardianAI.Core.Enums;

/// <summary>
/// 异常类型枚举。
/// </summary>
public enum AnomalyType
{
    HashRenaming = 0,
    SizeAnomaly = 1,
    PathAnomaly = 2,
    TimestampAnomaly = 3,
    HashCollision = 4,
    RandomFilename = 5
}
