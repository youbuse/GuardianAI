using GuardianAI.Core.Enums;

namespace GuardianAI.Core.Models;

public class CombinedAnomalyRecord : AnomalyRecord
{
    public int MergedScore { get; set; }
    public List<AnomalyType> TriggeredDetectors { get; set; } = [];
    public List<string> TriggeredSignals { get; set; } = [];
    public List<string> ObservedPaths { get; set; } = [];
    public List<long> SnapshotIds { get; set; } = [];
    public List<DateTime> ObservationTimes { get; set; } = [];
    public string? FilePath { get; set; }
    public string? FileName { get; set; }
}