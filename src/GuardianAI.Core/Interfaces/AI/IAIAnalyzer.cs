using GuardianAI.Core.Models;

namespace GuardianAI.Core.Interfaces.AI;

public interface IAIAnalyzer
{
    Task<AIAnalysisResult> AnalyzeAsync(BehaviorContext context, CancellationToken ct);
}
