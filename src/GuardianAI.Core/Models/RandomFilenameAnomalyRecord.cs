using GuardianAI.Core.Enums;

namespace GuardianAI.Core.Models;

public class RandomFilenameAnomalyRecord : AnomalyRecord
{
    public string FilePath { get; init; } = string.Empty;
    public string FileName { get; init; } = string.Empty;
    public int ConfidenceScore { get; init; }
    public List<string> TriggeredSignals { get; init; } = [];
}