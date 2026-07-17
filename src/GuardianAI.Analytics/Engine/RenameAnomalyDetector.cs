using GuardianAI.Core.Entities;
using GuardianAI.Core.Enums;
using GuardianAI.Core.Interfaces.Services;
using GuardianAI.Core.Models;
using GuardianAI.Infrastructure.Configuration;

namespace GuardianAI.Analytics.Engine;

public class RenameAnomalyDetector : IAnomalyDetector
{
    private readonly IConfigProvider _configProvider;

    public RenameAnomalyDetector(IConfigProvider configProvider)
    {
        _configProvider = configProvider;
    }

    public AnomalyType DetectorType => AnomalyType.HashRenaming;

    public string DisplayName => "哈希改名伪装检测";

    public async Task<IReadOnlyList<AnomalyRecord>> DetectAsync(
        AnomalyDetectionContext context, CancellationToken ct = default)
    {
        var scope = context.Scope;
        var threshold = context.Threshold;
        var profile = _configProvider.GetProfile();
        var renameSettings = profile.RenameSettings;

        var hashHistory = await context.Repository.GetHashPathHistoryAsync(
            scope.RecentSnapshotCount, scope.IncludeWorkspace, renameSettings.TimeWindowHours, ct);

        var totalSnapshotCount = await context.Repository.GetAllSnapshotsAsync(ct);
        var dynamicMinSnapshots = Math.Max(2, (int)Math.Floor(totalSnapshotCount.Count * 0.3));
        var effectiveMinSnapshots = Math.Max(renameSettings.MinSnapshots, dynamicMinSnapshots);

        var anomalies = new List<RenameAnomalyRecord>();

        foreach (var (sha256, occurrences) in hashHistory)
        {
            ct.ThrowIfCancellationRequested();

            var distinctPaths = occurrences
                .Select(o => o.FilePath)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            var snapshotIds = occurrences
                .Select(o => o.SnapshotId)
                .Distinct()
                .ToList();

            if (snapshotIds.Count < effectiveMinSnapshots || distinctPaths.Count < renameSettings.MinDistinctPaths)
                continue;

            if (IsWhitelistedPath(distinctPaths, renameSettings.PathRiskLevels))
                continue;

            var riskScore = CalculateRiskScore(distinctPaths, occurrences, renameSettings);
            var severity = riskScore >= 80 ? Severity.Critical : riskScore >= 60 ? Severity.Warning : Severity.Info;

            var shortHash = sha256.Length > 12 ? sha256[..12] : sha256;
            anomalies.Add(new RenameAnomalyRecord
            {
                Type = AnomalyType.HashRenaming,
                Severity = severity,
                Sha256 = sha256,
                ObservedPaths = distinctPaths,
                SnapshotIds = snapshotIds,
                ObservationTimes = occurrences.Select(o => o.CapturedAt).OrderBy(t => t).ToList(),
                Description = $"哈希 {shortHash}... 在 {snapshotIds.Count} 个快照中以 {distinctPaths.Count} 个不同路径出现，风险评分: {riskScore}"
            });
        }

        return anomalies
            .OrderByDescending(a => a.DistinctPathCount)
            .ThenByDescending(a => a.SnapshotCount)
            .Cast<AnomalyRecord>()
            .ToList();
    }

    private int CalculateRiskScore(List<string> distinctPaths, List<SnapshotFileEntity> occurrences, RenameSettings settings)
    {
        var score = 0;

        foreach (var path in distinctPaths)
        {
            var riskLevel = GetPathRiskLevel(path, settings.PathRiskLevels);
            score += riskLevel;
        }

        var now = DateTime.UtcNow;
        foreach (var occurrence in occurrences)
        {
            var hoursAgo = (now - occurrence.CapturedAt).TotalHours;
            if (hoursAgo <= settings.TimeWindowHours)
            {
                var decayFactor = 1.0 - (hoursAgo / settings.TimeWindowHours);
                score += (int)(10 * decayFactor);
            }
        }

        score = Math.Min(score, 100);
        return score;
    }

    private int GetPathRiskLevel(string path, Dictionary<string, int> pathRiskLevels)
    {
        foreach (var (prefix, level) in pathRiskLevels)
        {
            if (path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                return level;
            }
        }
        return 3;
    }

    private bool IsWhitelistedPath(List<string> paths, Dictionary<string, int> pathRiskLevels)
    {
        foreach (var path in paths)
        {
            var riskLevel = GetPathRiskLevel(path, pathRiskLevels);
            if (riskLevel >= 8 && IsLikelySystemFile(path))
            {
                return true;
            }
        }
        return false;
    }

    private bool IsLikelySystemFile(string path)
    {
        var fileName = Path.GetFileName(path).ToLower();
        var systemPrefixes = new[] { "ntdll", "kernel32", "user32", "advapi32", "gdi32", "win32u", "msvcrt" };
        return systemPrefixes.Any(p => fileName.StartsWith(p));
    }
}
