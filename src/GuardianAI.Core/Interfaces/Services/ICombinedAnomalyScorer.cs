using GuardianAI.Core.Models;

namespace GuardianAI.Core.Interfaces.Services;

public interface ICombinedAnomalyScorer
{
    Task<IReadOnlyList<CombinedAnomalyRecord>> ScoreAsync(DetectionScope scope, DetectionThreshold threshold, CancellationToken ct = default);
}