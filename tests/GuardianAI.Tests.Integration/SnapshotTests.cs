using GuardianAI.Core.Entities;
using GuardianAI.Core.Interfaces.Repositories;
using GuardianAI.Infrastructure.Data;
using GuardianAI.Infrastructure.Data.Repositories;
using GuardianAI.Infrastructure.Logging;
using Serilog;
using Xunit;

namespace GuardianAI.Tests.Integration;

/// <summary>
/// 快照 CRUD / 基线切换 / CASCADE 删除 集成测试。
/// </summary>
[Collection("Database")]
public class SnapshotTests : IDisposable
{
    private readonly string _tempDb;
    private readonly string _tempLogDir;
    private readonly DbConnectionFactory _factory;
    private readonly ISnapshotRepository _repository;

    public SnapshotTests()
    {
        _tempDb = Path.Combine(Path.GetTempPath(), $"guardianai_snap_{Guid.NewGuid():N}.db");
        _tempLogDir = Path.Combine(Path.GetTempPath(), $"guardianai_snap_logs_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempLogDir);

        Log.Logger = LoggingSetup.CreateLogger(_tempLogDir);

        _factory = new DbConnectionFactory($"Data Source={_tempDb};Foreign Keys=True;Pooling=False");
        var initializer = new DatabaseInitializer(_factory, _tempDb);
        initializer.Initialize();

        _repository = new SnapshotRepository(_factory);
    }

    private async Task<SnapshotEntity> AddFilesAndPromoteAsync(string name, params (string Path, string Sha256)[] files)
    {
        // 清空工作区，填入指定文件，然后提升为命名快照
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
    public async Task Snapshot_PromoteThenGetAll_ContainsSnapshot()
    {
        var snapshot = await AddFilesAndPromoteAsync("S1", (@"C:\a.exe", "a".PadLeft(64, 'a')));

        var all = await _repository.GetAllSnapshotsAsync();
        Assert.Contains(all, s => s.Id == snapshot.Id && s.Name == "S1");
    }

    [Fact]
    public async Task Snapshot_Rename_UpdatesName()
    {
        var snapshot = await AddFilesAndPromoteAsync("OldName", (@"C:\a.exe", "a".PadLeft(64, 'a')));

        await _repository.RenameSnapshotAsync(snapshot.Id, "NewName");

        var updated = await _repository.GetSnapshotAsync(snapshot.Id);
        Assert.NotNull(updated);
        Assert.Equal("NewName", updated.Name);
    }

    [Fact]
    public async Task Snapshot_Delete_RemovesFromList()
    {
        var snapshot = await AddFilesAndPromoteAsync("ToDelete", (@"C:\a.exe", "a".PadLeft(64, 'a')));

        await _repository.DeleteSnapshotAsync(snapshot.Id);

        var all = await _repository.GetAllSnapshotsAsync();
        Assert.DoesNotContain(all, s => s.Id == snapshot.Id);
    }

    [Fact]
    public async Task Snapshot_Delete_CascadeRemovesFiles()
    {
        var snapshot = await AddFilesAndPromoteAsync("CascadeTest",
            (@"C:\a.exe", "a".PadLeft(64, 'a')),
            (@"C:\b.exe", "b".PadLeft(64, 'b')));

        var filesBefore = await _repository.GetSnapshotFilesAsync(snapshot.Id);
        Assert.Equal(2, filesBefore.Count);

        await _repository.DeleteSnapshotAsync(snapshot.Id);

        var filesAfter = await _repository.GetSnapshotFilesAsync(snapshot.Id);
        Assert.Empty(filesAfter);
    }

    [Fact]
    public async Task Snapshot_SetBaseline_TogglesExclusively()
    {
        var s1 = await AddFilesAndPromoteAsync("S1", (@"C:\a.exe", "a".PadLeft(64, 'a')));
        await _repository.ClearWorkspaceAsync();
        var s2 = await AddFilesAndPromoteAsync("S2", (@"C:\b.exe", "b".PadLeft(64, 'b')));

        // 设 S1 为基线
        await _repository.SetBaselineAsync(s1.Id, true);
        var s1After = await _repository.GetSnapshotAsync(s1.Id);
        Assert.True(s1After!.IsBaseline);

        // 设 S2 为基线 → S1 应自动取消
        await _repository.SetBaselineAsync(s2.Id, true);
        var s1Final = await _repository.GetSnapshotAsync(s1.Id);
        var s2Final = await _repository.GetSnapshotAsync(s2.Id);
        Assert.False(s1Final!.IsBaseline);
        Assert.True(s2Final!.IsBaseline);
    }

    [Fact]
    public async Task Snapshot_DeleteWorkspace_Rejected()
    {
        // 工作区 Id=0 不能删除
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => _repository.DeleteSnapshotAsync(0));
    }

    public void Dispose()
    {
        Log.CloseAndFlush();
        if (File.Exists(_tempDb)) File.Delete(_tempDb);
        if (File.Exists(_tempDb + ".bak_pre_v2")) File.Delete(_tempDb + ".bak_pre_v2");
        if (Directory.Exists(_tempLogDir)) Directory.Delete(_tempLogDir, true);
    }
}
