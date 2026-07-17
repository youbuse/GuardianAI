using GuardianAI.Core.Entities;
using GuardianAI.Core.Enums;
using GuardianAI.Core.Interfaces.Repositories;
using GuardianAI.Core.Interfaces.Services;
using GuardianAI.Core.Models;
using GuardianAI.Analytics.Engine;
using GuardianAI.Infrastructure.Data;
using GuardianAI.Infrastructure.Data.Repositories;
using GuardianAI.Infrastructure.Logging;
using GuardianAI.Infrastructure.Configuration;
using Serilog;
using Xunit;

namespace GuardianAI.Tests.Integration;

/// <summary>
/// 异常检测（同哈希改名）+ 快照对比 集成测试。
/// </summary>
[Collection("Database")]
public class AnomalyDetectionTests : IDisposable
{
    private readonly string _tempDb;
    private readonly string _tempLogDir;
    private readonly DbConnectionFactory _factory;
    private readonly ISnapshotRepository _repository;
    private readonly AnomalyDetectionService _anomalyService;
    private readonly ComparisonService _comparisonService;

    public AnomalyDetectionTests()
    {
        _tempDb = Path.Combine(Path.GetTempPath(), $"guardianai_anom_{Guid.NewGuid():N}.db");
        _tempLogDir = Path.Combine(Path.GetTempPath(), $"guardianai_anom_logs_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempLogDir);

        Log.Logger = LoggingSetup.CreateLogger(_tempLogDir);

        _factory = new DbConnectionFactory($"Data Source={_tempDb};Foreign Keys=True;Pooling=False");
        var initializer = new DatabaseInitializer(_factory, _tempDb);
        initializer.Initialize();

        var configProvider = new ConfigProvider(Log.Logger, Path.Combine(_tempLogDir, "DetectionProfile.json"));
        _repository = new SnapshotRepository(_factory);
        _anomalyService = new AnomalyDetectionService(
            new IAnomalyDetector[] { new RenameAnomalyDetector(configProvider), new RandomFilenameDetector(configProvider) }, _repository);
        _comparisonService = new ComparisonService(_repository);
    }

    private async Task<SnapshotEntity> AddFilesAndPromoteAsync(string name, params (string Path, string Sha256)[] files)
    {
        await _repository.ClearWorkspaceAsync();
        foreach (var (path, sha256) in files)
        {
            await _repository.AddWorkspaceFileAsync(new SnapshotFileEntity
            {
                FilePath = path,
                Sha256 = sha256,
                Md5 = sha256[..16],
                FileSize = 100
            });
        }
        return await _repository.PromoteWorkspaceAsync(name, null);
    }

    [Fact]
    public async Task RenameDetector_SameHashTwoPathsTwoSnapshots_FlagsAnomaly()
    {
        var sha = "x".PadLeft(64, 'x');
        // 快照 1：malware.exe
        await AddFilesAndPromoteAsync("S1", (@"C:\temp\malware.exe", sha));
        // 快照 2：system_update.exe（同哈希，不同路径）
        await AddFilesAndPromoteAsync("S2", (@"C:\temp\system_update.exe", sha));

        var scope = new DetectionScope { RecentSnapshotCount = 5, IncludeWorkspace = false };
        var report = await _anomalyService.DetectAsync(scope);

        Assert.Equal(1, report.TotalCount);
        var anomaly = Assert.Single(report.RenameAnomalies);
        Assert.Equal(AnomalyType.HashRenaming, anomaly.Type);
        Assert.True(anomaly.DistinctPathCount >= 2);
        Assert.True(anomaly.SnapshotCount >= 2);
    }

    [Fact]
    public async Task RenameDetector_SameHashSamePath_NoAnomaly()
    {
        var sha = "y".PadLeft(64, 'y');
        // 两个快照，同哈希同路径 → 不应触发
        await AddFilesAndPromoteAsync("S1", (@"C:\temp\stable.exe", sha));
        await AddFilesAndPromoteAsync("S2", (@"C:\temp\stable.exe", sha));

        var scope = new DetectionScope { RecentSnapshotCount = 5, IncludeWorkspace = false };
        var report = await _anomalyService.DetectAsync(scope);

        Assert.Equal(0, report.TotalCount);
    }

    [Fact]
    public async Task Comparison_MovedFile_Detected()
    {
        var sha = "m".PadLeft(64, 'm');
        // 基线：A.exe
        var baseline = await AddFilesAndPromoteAsync("Baseline",
            (@"C:\app\A.exe", sha));
        // 目标：B.exe（同哈希不同名）
        var target = await AddFilesAndPromoteAsync("Target",
            (@"C:\app\B.exe", sha));

        var result = await _comparisonService.CompareAsync(baseline.Id, target.Id);

        Assert.True(result.MovedCount >= 1);
        Assert.Contains(result.Changes, c => c.ChangeType == FileChangeType.Moved
            && c.FilePath == @"C:\app\B.exe"
            && c.OldFilePath == @"C:\app\A.exe");
    }

    public void Dispose()
    {
        Log.CloseAndFlush();
        if (File.Exists(_tempDb)) File.Delete(_tempDb);
        if (File.Exists(_tempDb + ".bak_pre_v2")) File.Delete(_tempDb + ".bak_pre_v2");
        if (Directory.Exists(_tempLogDir)) Directory.Delete(_tempLogDir, true);
    }
}
