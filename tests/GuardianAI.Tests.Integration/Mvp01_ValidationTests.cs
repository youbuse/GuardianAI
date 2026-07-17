using Dapper;
using GuardianAI.Core.Entities;
using GuardianAI.Core.Interfaces.Repositories;
using GuardianAI.Infrastructure.Data;
using GuardianAI.Infrastructure.Data.Repositories;
using GuardianAI.Infrastructure.Logging;
using GuardianAI.Infrastructure.Scanning;
using Serilog;
using Xunit;

namespace GuardianAI.Tests.Integration;

[Collection("Database")]
public class Mvp01_ValidationTests : IDisposable
{
    private readonly string _tempDb;
    private readonly string _tempLogDir;
    private readonly DbConnectionFactory _factory;
    private readonly ISnapshotRepository _repository;
    private readonly ILogger _logger;

    public Mvp01_ValidationTests()
    {
        _tempDb = Path.Combine(Path.GetTempPath(), $"guardianai_test_{Guid.NewGuid():N}.db");
        _tempLogDir = Path.Combine(Path.GetTempPath(), $"guardianai_test_logs_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempLogDir);

        _logger = LoggingSetup.CreateLogger(_tempLogDir);
        Log.Logger = _logger;

        _factory = new DbConnectionFactory($"Data Source={_tempDb};Foreign Keys=True;Pooling=False");
        var initializer = new DatabaseInitializer(_factory, _tempDb);
        initializer.Initialize();

        _repository = new SnapshotRepository(_factory);
    }

    [Fact]
    public void AC01_DatabaseMigration_CreatesSnapshotTables()
    {
        using var conn = _factory.CreateConnection();
        conn.Open();
        var tables = conn.Query<string>("SELECT name FROM sqlite_master WHERE type='table'").ToList();
        Assert.Contains("Snapshots", tables);
        Assert.Contains("SnapshotFiles", tables);
        // FileInfo 表应已废弃（V2 迁移后 DROP）
        Assert.DoesNotContain("FileInfo", tables);
    }

    [Fact]
    public async Task AC02_AddWorkspaceFileAndGetBySha256_WorksCorrectly()
    {
        var sha256 = "a".PadLeft(64, 'a');
        var file = new SnapshotFileEntity
        {
            FilePath = @"C:\test\file.txt",
            Sha256 = sha256,
            Md5 = "a".PadLeft(32, 'a'),
            FileSize = 1024
        };

        await _repository.AddWorkspaceFileAsync(file);
        var allFiles = await _repository.GetWorkspaceFilesAsync(limit: int.MaxValue);
        var found = allFiles.FirstOrDefault(f => f.Sha256 == sha256);

        Assert.NotNull(found);
        Assert.Equal(file.FilePath, found.FilePath);
        Assert.Equal(file.FileSize, found.FileSize);
    }

    [Fact]
    public async Task AC03_GetWorkspaceFiles_LimitParameter_WorksCorrectly()
    {
        for (int i = 0; i < 15; i++)
        {
            var f = new SnapshotFileEntity
            {
                FilePath = $@"C:\test\file_{i}.txt",
                Sha256 = $"{i}".PadLeft(64, '0'),
                Md5 = $"{i}".PadLeft(32, '0'),
                FileSize = i * 100
            };
            await _repository.AddWorkspaceFileAsync(f);
        }

        // GetWorkspaceFilesAsync 按 Id DESC 排序，limit 截断
        var limited = (await _repository.GetWorkspaceFilesAsync(limit: 5)).ToList();
        Assert.Equal(5, limited.Count);

        var all = (await _repository.GetWorkspaceFilesAsync(limit: int.MaxValue)).ToList();
        Assert.Equal(15, all.Count);
    }

    [Fact]
    public async Task AC04_DirectoryScanner_ScanDirectory_ReturnsFileCount()
    {
        var scanner = new DirectoryScanner(_repository, _logger);
        var testDir = Path.Combine(Path.GetTempPath(), $"guardianai_scan_test_{Guid.NewGuid():N}");
        Directory.CreateDirectory(testDir);
        for (int i = 0; i < 10; i++)
        {
            File.WriteAllText(Path.Combine(testDir, $"file_{i}.txt"), $"content_{i}");
        }

        var count = await scanner.ScanAsync(new[] { testDir });

        Assert.Equal(10, count);
        var allFiles = (await _repository.GetWorkspaceFilesAsync(limit: int.MaxValue)).ToList();
        Assert.Equal(10, allFiles.Count);

        Directory.Delete(testDir, true);
    }

    [Fact]
    public void AC05_FileEntity_Sha256_RejectsNullOrWhiteSpace()
    {
        var file = new FileEntity();
        Assert.Throws<ArgumentException>(() => file.Sha256 = "");
        Assert.Throws<ArgumentException>(() => file.Sha256 = "   ");
        Assert.Throws<ArgumentException>(() => file.Sha256 = null!);
    }

    [Fact]
    public void AC06_ProcessEntity_Pid_AllowsZero()
    {
        var entity = new ProcessEntity(0);
        Assert.Equal(0, entity.Pid);
    }

    [Fact]
    public void AC07_ProcessEntity_Pid_RejectsNegative()
    {
        Assert.Throws<ArgumentException>(() => new ProcessEntity(-1));
    }

    [Fact]
    public async Task AC08_AddWorkspaceFile_OnConflict_UpdatesExistingRecord()
    {
        var filePath = @"C:\test\same.txt";
        var sha256_v1 = "b".PadLeft(64, 'b');
        var sha256_v2 = "c".PadLeft(64, 'c');

        // 第一次写入
        var file1 = new SnapshotFileEntity
        {
            FilePath = filePath,
            Sha256 = sha256_v1,
            Md5 = "old",
            FileSize = 100
        };
        await _repository.AddWorkspaceFileAsync(file1);

        // 第二次写入同 FilePath（UNIQUE(SnapshotId, FilePath) 触发 Upsert 覆盖）
        var file2 = new SnapshotFileEntity
        {
            FilePath = filePath,
            Sha256 = sha256_v2,
            Md5 = "new",
            FileSize = 200
        };
        await _repository.AddWorkspaceFileAsync(file2);

        var allFiles = (await _repository.GetWorkspaceFilesAsync(limit: int.MaxValue)).ToList();
        // 应只有 1 条记录（同 FilePath 被覆盖，不是新增）
        Assert.Single(allFiles);
        var found = allFiles[0];
        Assert.Equal(sha256_v2, found.Sha256);
        Assert.Equal(200, found.FileSize);
        Assert.Equal("new", found.Md5);
    }

    public void Dispose()
    {
        Log.CloseAndFlush();
        if (File.Exists(_tempDb)) File.Delete(_tempDb);
        if (File.Exists(_tempDb + ".bak_pre_v2")) File.Delete(_tempDb + ".bak_pre_v2");
        if (Directory.Exists(_tempLogDir)) Directory.Delete(_tempLogDir, true);
    }
}
