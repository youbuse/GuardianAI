using GuardianAI.Core.Enums;
using GuardianAI.Core.Interfaces.Services;
using GuardianAI.Core.Models;
using GuardianAI.Infrastructure.Configuration;

namespace GuardianAI.Analytics.Engine;

public class CombinedAnomalyScorer : ICombinedAnomalyScorer
{
    private readonly IAnomalyDetectionService _detectionService;
    private readonly IConfigProvider _configProvider;

    public CombinedAnomalyScorer(IAnomalyDetectionService detectionService, IConfigProvider configProvider)
    {
        _detectionService = detectionService;
        _configProvider = configProvider;
    }

    public async Task<IReadOnlyList<CombinedAnomalyRecord>> ScoreAsync(
        DetectionScope scope, DetectionThreshold threshold, CancellationToken ct = default)
    {
        var profile = _configProvider.GetProfile();
        var generalSettings = profile.GeneralSettings;

        var report = await _detectionService.DetectAsync(scope, threshold, ct);

        var renameMap = new Dictionary<string, List<RenameAnomalyRecord>>();
        var randomMap = new Dictionary<string, List<RandomFilenameAnomalyRecord>>();

        foreach (var anomaly in report.Anomalies)
        {
            ct.ThrowIfCancellationRequested();

            if (anomaly is RenameAnomalyRecord rename)
            {
                if (!renameMap.ContainsKey(rename.Sha256))
                    renameMap[rename.Sha256] = [];
                renameMap[rename.Sha256].Add(rename);
            }
            else if (anomaly is RandomFilenameAnomalyRecord random)
            {
                if (!randomMap.ContainsKey(random.Sha256))
                    randomMap[random.Sha256] = [];
                randomMap[random.Sha256].Add(random);
            }
        }

        var allHashes = new HashSet<string>(renameMap.Keys);
        allHashes.UnionWith(randomMap.Keys);

        var combinedRecords = new List<CombinedAnomalyRecord>();

        foreach (var sha256 in allHashes)
        {
            ct.ThrowIfCancellationRequested();

            var renameRecords = renameMap.TryGetValue(sha256, out var rr) ? rr : [];
            var randomRecords = randomMap.TryGetValue(sha256, out var rm) ? rm : [];

            var combined = MergeRecords(sha256, renameRecords, randomRecords, generalSettings);
            combinedRecords.Add(combined);
        }

        return combinedRecords
            .OrderByDescending(c => c.MergedScore)
            .ThenByDescending(c => c.Severity)
            .ToList();
    }

    private CombinedAnomalyRecord MergeRecords(string sha256, List<RenameAnomalyRecord> renameRecords,
        List<RandomFilenameAnomalyRecord> randomRecords, GeneralSettings settings)
    {
        var triggeredDetectors = new List<AnomalyType>();
        var triggeredSignals = new List<string>();
        var observedPaths = new HashSet<string>();
        var snapshotIds = new HashSet<long>();
        var observationTimes = new HashSet<DateTime>();
        var filePaths = new HashSet<string>();
        var fileNames = new HashSet<string>();

        int renameScore = 0;
        int randomScore = 0;

        if (renameRecords.Count > 0)
        {
            triggeredDetectors.Add(AnomalyType.HashRenaming);
            var bestRename = renameRecords.OrderByDescending(r => r.DistinctPathCount).First();
            renameScore = CalculateRenameScore(bestRename);
            triggeredSignals.Add($"改名检测({renameScore})");
            observedPaths.UnionWith(bestRename.ObservedPaths);
            snapshotIds.UnionWith(bestRename.SnapshotIds);
            observationTimes.UnionWith(bestRename.ObservationTimes);
        }

        if (randomRecords.Count > 0)
        {
            triggeredDetectors.Add(AnomalyType.RandomFilename);
            var bestRandom = randomRecords.OrderByDescending(r => r.ConfidenceScore).First();
            randomScore = bestRandom.ConfidenceScore;
            triggeredSignals.AddRange(bestRandom.TriggeredSignals);
            filePaths.Add(bestRandom.FilePath);
            fileNames.Add(bestRandom.FileName);
        }

        var mergedScore = (int)(renameScore * settings.RenameWeight + randomScore * settings.RandomWeight);
        var severity = mergedScore switch
        {
            >= 80 => Severity.Critical,
            >= 60 => Severity.Warning,
            _ => Severity.Info
        };

        var shortHash = sha256.Length > 12 ? sha256[..12] : sha256;
        var detectorNames = string.Join(" + ", triggeredDetectors.Select(d => GetDetectorName(d)));

        return new CombinedAnomalyRecord
        {
            Type = triggeredDetectors.Contains(AnomalyType.RandomFilename) 
                ? AnomalyType.RandomFilename 
                : AnomalyType.HashRenaming,
            Severity = severity,
            Sha256 = sha256,
            MergedScore = mergedScore,
            TriggeredDetectors = triggeredDetectors,
            TriggeredSignals = triggeredSignals,
            ObservedPaths = observedPaths.ToList(),
            SnapshotIds = snapshotIds.ToList(),
            ObservationTimes = observationTimes.ToList(),
            FilePath = filePaths.FirstOrDefault(),
            FileName = fileNames.FirstOrDefault(),
            Description = $"综合评分 {mergedScore}%（{detectorNames}）"
        };
    }

    private int CalculateRenameScore(RenameAnomalyRecord record)
    {
        var score = record.DistinctPathCount * 20 + record.SnapshotCount * 10;
        return Math.Min(score, 100);
    }

    private string GetDetectorName(AnomalyType type)
    {
        return type switch
        {
            AnomalyType.HashRenaming => "哈希改名",
            AnomalyType.RandomFilename => "随机文件名",
            _ => type.ToString()
        };
    }
}