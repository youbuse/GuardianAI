using GuardianAI.Core.Enums;
using GuardianAI.Core.Interfaces.Services;
using GuardianAI.Core.Models;
using GuardianAI.Infrastructure.Configuration;

namespace GuardianAI.Analytics.Engine;

public class RandomFilenameDetector : IAnomalyDetector
{
    private readonly IConfigProvider _configProvider;

    private static readonly HashSet<char> Vowels = ['a', 'e', 'i', 'o', 'u', 'A', 'E', 'I', 'O', 'U'];
    private static readonly HashSet<char> Digits = ['0', '1', '2', '3', '4', '5', '6', '7', '8', '9'];
    private static readonly HashSet<string> ProtectedDirectories = new(StringComparer.OrdinalIgnoreCase)
    {
        @"C:\Windows\System32", @"C:\Windows\SysWOW64", @"C:\Windows\WinSxS"
    };

    public RandomFilenameDetector(IConfigProvider configProvider)
    {
        _configProvider = configProvider;
    }

    public AnomalyType DetectorType => AnomalyType.RandomFilename;

    public string DisplayName => "随机文件名检测";

    public async Task<IReadOnlyList<AnomalyRecord>> DetectAsync(
        AnomalyDetectionContext context, CancellationToken ct = default)
    {
        var scope = context.Scope;
        var threshold = context.Threshold;
        var profile = _configProvider.GetProfile();
        var randomSettings = profile.RandomSettings;
        var minConfidence = threshold.RandomFilenameMinConfidence;

        var files = await context.Repository.GetFilesForDetectionAsync(
            scope.RecentSnapshotCount, scope.IncludeWorkspace, ct);

        var allCommonWords = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        allCommonWords.UnionWith(randomSettings.CommonWords);
        allCommonWords.UnionWith(randomSettings.UserWhitelistWords);

        var anomalies = new List<RandomFilenameAnomalyRecord>();

        foreach (var file in files)
        {
            ct.ThrowIfCancellationRequested();

            if (IsProtectedDirectory(file.FilePath))
                continue;

            var fileName = Path.GetFileNameWithoutExtension(file.FilePath);
            var fileExtension = Path.GetExtension(file.FilePath).ToLower();

            var confidence = CalculateRandomnessConfidence(
                fileName, fileExtension, file.FilePath, file.FileSize, randomSettings, allCommonWords);

            if (confidence <= 0)
                continue;

            if (confidence >= minConfidence)
            {
                var signals = GetTriggeredSignals(
                    fileName, fileExtension, file.FilePath, file.FileSize, randomSettings, allCommonWords);
                var severity = confidence switch
                {
                    >= 80 => Severity.Critical,
                    >= 60 => Severity.Warning,
                    _ => Severity.Info
                };

                anomalies.Add(new RandomFilenameAnomalyRecord
                {
                    Type = AnomalyType.RandomFilename,
                    Severity = severity,
                    Sha256 = file.Sha256,
                    FilePath = file.FilePath,
                    FileName = fileName,
                    ConfidenceScore = confidence,
                    TriggeredSignals = signals,
                    Description = $"文件名 '{fileName}' 随机置信度 {confidence}%（{string.Join(", ", signals)}）"
                });
            }
        }

        return anomalies
            .OrderByDescending(a => a.ConfidenceScore)
            .Cast<AnomalyRecord>()
            .ToList();
    }

    private int CalculateRandomnessConfidence(string fileName, string extension, string fullPath, long fileSize,
        RandomSettings settings, HashSet<string> allCommonWords)
    {
        if (string.IsNullOrWhiteSpace(fileName)) return 0;

        var weights = settings.SignalWeights;
        var score = 0;

        var entropy = CalculateEntropy(fileName);
        if (entropy > 3.5) score += weights.EntropyWeight;
        else if (entropy > 2.5) score += weights.EntropyWeight / 2;

        var vowelRatio = CalculateVowelRatio(fileName);
        if (vowelRatio < 0.15) score += weights.VowelRatioWeight;
        else if (vowelRatio < 0.25) score += weights.VowelRatioWeight / 2;

        var digitRatio = CalculateDigitRatio(fileName);
        if (digitRatio > 0.3) score += weights.DigitRatioWeight;
        else if (digitRatio > 0.2) score += weights.DigitRatioWeight / 2;

        var hasCommonWords = ContainsCommonWords(fileName, allCommonWords);
        if (!hasCommonWords && fileName.Length >= 8) score += weights.CommonWordWeight;
        else if (hasCommonWords) score -= weights.CommonWordWeight / 2;

        if (HasLongConsonantClusters(fileName)) score += weights.ConsonantClusterWeight;

        if (settings.ExtensionRiskMap.TryGetValue(extension, out var extRisk))
            score += extRisk;

        var pathDepth = CalculatePathDepth(fullPath);
        if (pathDepth >= 4 && ContainsRiskyPathKeywords(fullPath))
            score += weights.PathDepthWeight;

        if (IsSmallExecutable(fileSize, extension))
            score += weights.FileSizeWeight;

        return Math.Max(0, Math.Min(score, 100));
    }

    private List<string> GetTriggeredSignals(string fileName, string extension, string fullPath, long fileSize,
        RandomSettings settings, HashSet<string> allCommonWords)
    {
        var signals = new List<string>();

        var entropy = CalculateEntropy(fileName);
        if (entropy > 3.5) signals.Add("高熵");

        var vowelRatio = CalculateVowelRatio(fileName);
        if (vowelRatio < 0.15) signals.Add("低元音比");

        var digitRatio = CalculateDigitRatio(fileName);
        if (digitRatio > 0.3) signals.Add("高数字比");

        if (!ContainsCommonWords(fileName, allCommonWords) && fileName.Length >= 8) signals.Add("无常见词");

        if (HasLongConsonantClusters(fileName)) signals.Add("长辅音簇");

        if (settings.ExtensionRiskMap.TryGetValue(extension, out var extRisk) && extRisk > 0)
            signals.Add($"扩展名风险({extension})");

        var pathDepth = CalculatePathDepth(fullPath);
        if (pathDepth >= 4 && ContainsRiskyPathKeywords(fullPath))
            signals.Add("深路径");

        if (IsSmallExecutable(fileSize, extension))
            signals.Add("小型可执行");

        return signals;
    }

    private static double CalculateEntropy(string text)
    {
        var charCounts = new Dictionary<char, int>();
        foreach (var c in text)
        {
            charCounts[c] = charCounts.GetValueOrDefault(c) + 1;
        }

        var entropy = 0.0;
        var total = text.Length;

        foreach (var count in charCounts.Values)
        {
            var probability = (double)count / total;
            entropy -= probability * Math.Log2(probability);
        }

        return entropy;
    }

    private static double CalculateVowelRatio(string text)
    {
        if (string.IsNullOrEmpty(text)) return 0;
        var vowelCount = text.Count(c => Vowels.Contains(c));
        return (double)vowelCount / text.Length;
    }

    private static double CalculateDigitRatio(string text)
    {
        if (string.IsNullOrEmpty(text)) return 0;
        var digitCount = text.Count(c => Digits.Contains(c));
        return (double)digitCount / text.Length;
    }

    private static bool ContainsCommonWords(string text, HashSet<string> commonWords)
    {
        foreach (var word in commonWords)
        {
            if (text.Contains(word, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }
        return false;
    }

    private static bool HasLongConsonantClusters(string text)
    {
        var maxCluster = 0;
        var currentCluster = 0;

        foreach (var c in text)
        {
            if (!Vowels.Contains(c) && !Digits.Contains(c) && !char.IsWhiteSpace(c))
            {
                currentCluster++;
                maxCluster = Math.Max(maxCluster, currentCluster);
            }
            else
            {
                currentCluster = 0;
            }
        }

        return maxCluster >= 5;
    }

    private static int CalculatePathDepth(string path)
    {
        return path.Split(new[] { '\\', '/' }, StringSplitOptions.RemoveEmptyEntries).Length;
    }

    private static bool ContainsRiskyPathKeywords(string path)
    {
        var lowerPath = path.ToLower();
        return lowerPath.Contains("appdata") || lowerPath.Contains("temp") || 
               lowerPath.Contains("cache") || lowerPath.Contains("roaming");
    }

    private static bool IsSmallExecutable(long fileSize, string extension)
    {
        var executableExtensions = new[] { ".exe", ".dll", ".scr", ".bat", ".cmd", ".ps1" };
        if (!executableExtensions.Contains(extension)) return false;
        return fileSize > 0 && fileSize < 1024 * 1024;
    }

    private static bool IsProtectedDirectory(string path)
    {
        foreach (var protectedDir in ProtectedDirectories)
        {
            if (path.StartsWith(protectedDir, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }
        return false;
    }
}