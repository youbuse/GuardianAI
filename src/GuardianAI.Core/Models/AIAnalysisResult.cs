namespace GuardianAI.Core.Models;

public record AIAnalysisResult(bool IsMalicious, float Confidence, string Reasoning);
