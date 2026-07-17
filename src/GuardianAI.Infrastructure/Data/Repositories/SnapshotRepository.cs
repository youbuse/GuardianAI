using System.Data;
using System.Linq;
using Dapper;
using GuardianAI.Core.Entities;
using GuardianAI.Core.Interfaces.Repositories;
using GuardianAI.Infrastructure.Caching;
using GuardianAI.Infrastructure.Data.Models;

namespace GuardianAI.Infrastructure.Data.Repositories;

/// <summary>
/// 快照仓储实现。Dapper 模式，管理工作区（Id=0）与命名快照。
/// 工作区快照受 trigger 保护，无法删除（DeleteSnapshotAsync 也显式拒绝 Id=0）。
/// </summary>
public class SnapshotRepository : ISnapshotRepository
{
    private readonly DbConnectionFactory _connectionFactory;
    private readonly IHashPathCache? _hashPathCache;
    private const long WorkspaceId = SnapshotEntity.WorkspaceId;

    public SnapshotRepository(DbConnectionFactory connectionFactory, IHashPathCache? hashPathCache = null)
    {
        _connectionFactory = connectionFactory;
        _hashPathCache = hashPathCache;
    }

    // ===== 工作区操作 =====

    public async Task ClearWorkspaceAsync(CancellationToken ct = default)
    {
        using var conn = _connectionFactory.CreateConnection();
        await conn.ExecuteAsync(
            "DELETE FROM SnapshotFiles WHERE SnapshotId = @WorkspaceId",
            new { WorkspaceId });
    }

    public async Task AddWorkspaceFileAsync(SnapshotFileEntity file, CancellationToken ct = default)
    {
        using var conn = _connectionFactory.CreateConnection();
        file.SnapshotId = WorkspaceId;
        const string sql = @"
            INSERT INTO SnapshotFiles (SnapshotId, FilePath, Sha256, Md5, FileSize, CapturedAt)
            VALUES (@SnapshotId, @FilePath, @Sha256, @Md5, @FileSize, @CapturedAt)
            ON CONFLICT(SnapshotId, FilePath) DO UPDATE SET
                Sha256 = excluded.Sha256,
                Md5 = excluded.Md5,
                FileSize = excluded.FileSize,
                CapturedAt = excluded.CapturedAt";
        await conn.ExecuteAsync(sql, SnapshotFileDto.FromEntity(file));
    }

    public async Task<int> AddWorkspaceFilesAsync(IEnumerable<SnapshotFileEntity> files, CancellationToken ct = default)
    {
        using var conn = _connectionFactory.CreateConnection();
        const string sql = @"
            INSERT INTO SnapshotFiles (SnapshotId, FilePath, Sha256, Md5, FileSize, CapturedAt)
            VALUES (@SnapshotId, @FilePath, @Sha256, @Md5, @FileSize, @CapturedAt)
            ON CONFLICT(SnapshotId, FilePath) DO UPDATE SET
                Sha256 = excluded.Sha256,
                Md5 = excluded.Md5,
                FileSize = excluded.FileSize,
                CapturedAt = excluded.CapturedAt";
        var dtos = files.Select(f =>
        {
            f.SnapshotId = WorkspaceId;
            return SnapshotFileDto.FromEntity(f);
        }).ToList();
        return await conn.ExecuteAsync(sql, dtos);
    }

    public async Task UpdateWorkspaceScanPathAsync(string scanPath, CancellationToken ct = default)
    {
        using var conn = _connectionFactory.CreateConnection();
        await conn.ExecuteAsync(
            "UPDATE Snapshots SET ScanPath = @ScanPath WHERE Id = @WorkspaceId",
            new { ScanPath = scanPath, WorkspaceId });
    }

    public async Task<IReadOnlyList<SnapshotFileEntity>> GetWorkspaceFilesAsync(int limit = 1000, CancellationToken ct = default)
    {
        using var conn = _connectionFactory.CreateConnection();
        var dtos = await conn.QueryAsync<SnapshotFileDto>(
            "SELECT * FROM SnapshotFiles WHERE SnapshotId = @WorkspaceId ORDER BY Id DESC LIMIT @Limit",
            new { WorkspaceId, Limit = limit });
        return dtos.Select(d => d.ToEntity()).ToList();
    }

    public async Task<int> GetWorkspaceFileCountAsync(CancellationToken ct = default)
    {
        using var conn = _connectionFactory.CreateConnection();
        return await conn.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM SnapshotFiles WHERE SnapshotId = @WorkspaceId",
            new { WorkspaceId });
    }

    // ===== 命名快照 CRUD =====

    public async Task<SnapshotEntity> CreateSnapshotAsync(string name, string? description, string scanPath, CancellationToken ct = default)
    {
        using var conn = _connectionFactory.CreateConnection();
        var id = await conn.ExecuteScalarAsync<long>(@"
            INSERT INTO Snapshots (Name, Description, ScanPath, IsBaseline, IsWorkspace, CreatedAt)
            VALUES (@Name, @Description, @ScanPath, 0, 0, @CreatedAt);
            SELECT last_insert_rowid();",
            new { Name = name, Description = description, ScanPath = scanPath, CreatedAt = DateTime.UtcNow.ToString("O") });
        return (await GetSnapshotAsync(id, ct))!;
    }

    public async Task<SnapshotEntity?> GetSnapshotAsync(long id, CancellationToken ct = default)
    {
        using var conn = _connectionFactory.CreateConnection();
        var dto = await conn.QueryFirstOrDefaultAsync<SnapshotDto>(
            "SELECT * FROM Snapshots WHERE Id = @Id", new { Id = id });
        return dto?.ToEntity();
    }

    public async Task<IReadOnlyList<SnapshotEntity>> GetAllSnapshotsAsync(CancellationToken ct = default)
    {
        using var conn = _connectionFactory.CreateConnection();
        var dtos = await conn.QueryAsync<SnapshotDto>(
            "SELECT * FROM Snapshots WHERE Id != @WorkspaceId ORDER BY CreatedAt DESC",
            new { WorkspaceId });
        return dtos.Select(d => d.ToEntity()).ToList();
    }

    public async Task<IReadOnlyList<SnapshotEntity>> GetRecentSnapshotsAsync(int count, CancellationToken ct = default)
    {
        using var conn = _connectionFactory.CreateConnection();
        var dtos = await conn.QueryAsync<SnapshotDto>(
            "SELECT * FROM Snapshots WHERE Id != @WorkspaceId ORDER BY CreatedAt DESC LIMIT @Count",
            new { WorkspaceId, Count = count });
        return dtos.Select(d => d.ToEntity()).ToList();
    }

    public async Task RenameSnapshotAsync(long id, string newName, CancellationToken ct = default)
    {
        if (id == WorkspaceId) throw new InvalidOperationException("不能重命名工作区快照。");
        using var conn = _connectionFactory.CreateConnection();
        await conn.ExecuteAsync(
            "UPDATE Snapshots SET Name = @Name WHERE Id = @Id AND Id != @WorkspaceId",
            new { Name = newName, Id = id, WorkspaceId });
    }

    public async Task UpdateSnapshotDescriptionAsync(long id, string? description, CancellationToken ct = default)
    {
        if (id == WorkspaceId) throw new InvalidOperationException("不能修改工作区快照描述。");
        using var conn = _connectionFactory.CreateConnection();
        await conn.ExecuteAsync(
            "UPDATE Snapshots SET Description = @Description WHERE Id = @Id AND Id != @WorkspaceId",
            new { Description = description, Id = id, WorkspaceId });
    }

    public async Task SetBaselineAsync(long id, bool isBaseline, CancellationToken ct = default)
    {
        if (id == WorkspaceId) throw new InvalidOperationException("不能将工作区设为基线。");
        using var conn = _connectionFactory.CreateConnection();
        // 设为基线时，先清除其它快照的基线标志（同时仅一个基线）
        if (isBaseline)
        {
            await conn.ExecuteAsync(
                "UPDATE Snapshots SET IsBaseline = 0 WHERE Id != @WorkspaceId",
                new { WorkspaceId });
        }
        await conn.ExecuteAsync(
            "UPDATE Snapshots SET IsBaseline = @IsBaseline WHERE Id = @Id",
            new { IsBaseline = isBaseline ? 1 : 0, Id = id });
    }

    public async Task DeleteSnapshotAsync(long id, CancellationToken ct = default)
    {
        if (id == WorkspaceId) throw new InvalidOperationException("不能删除工作区快照（Id=0）。");
        using var conn = _connectionFactory.CreateConnection();
        // ON DELETE CASCADE 自动清理 SnapshotFiles（需连接字符串 Foreign Keys=True）
        await conn.ExecuteAsync("DELETE FROM Snapshots WHERE Id = @Id", new { Id = id });
    }

    // ===== 快照文件查询 =====

    public async Task<IReadOnlyList<SnapshotFileEntity>> GetSnapshotFilesAsync(long snapshotId, CancellationToken ct = default)
    {
        using var conn = _connectionFactory.CreateConnection();
        var dtos = await conn.QueryAsync<SnapshotFileDto>(
            "SELECT * FROM SnapshotFiles WHERE SnapshotId = @SnapshotId ORDER BY FilePath",
            new { SnapshotId = snapshotId });
        return dtos.Select(d => d.ToEntity()).ToList();
    }

    public async Task<int> GetSnapshotFileCountAsync(long snapshotId, CancellationToken ct = default)
    {
        using var conn = _connectionFactory.CreateConnection();
        return await conn.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM SnapshotFiles WHERE SnapshotId = @SnapshotId",
            new { SnapshotId = snapshotId });
    }

    // ===== 工作区提升为命名快照（原子拷贝） =====

    public async Task<SnapshotEntity> PromoteWorkspaceAsync(string name, string? description, CancellationToken ct = default)
    {
        using var conn = _connectionFactory.CreateConnection();
        conn.Open();
        using var tx = conn.BeginTransaction();
        try
        {
            // 取工作区 ScanPath（携带到新快照）
            var scanPath = await conn.ExecuteScalarAsync<string>(
                "SELECT ScanPath FROM Snapshots WHERE Id = @WorkspaceId",
                new { WorkspaceId }, transaction: tx) ?? "";

            // 创建新命名快照
            var id = await conn.ExecuteScalarAsync<long>(@"
                INSERT INTO Snapshots (Name, Description, ScanPath, IsBaseline, IsWorkspace, CreatedAt)
                VALUES (@Name, @Description, @ScanPath, 0, 0, @CreatedAt);
                SELECT last_insert_rowid();",
                new { Name = name, Description = description, ScanPath = scanPath, CreatedAt = DateTime.UtcNow.ToString("O") },
                transaction: tx);

            // 拷贝工作区文件到新快照
            await conn.ExecuteAsync(@"
                INSERT INTO SnapshotFiles (SnapshotId, FilePath, Sha256, Md5, FileSize, CapturedAt)
                SELECT @NewId, FilePath, Sha256, Md5, FileSize, CapturedAt
                FROM SnapshotFiles WHERE SnapshotId = @WorkspaceId;",
                new { NewId = id, WorkspaceId }, transaction: tx);

            tx.Commit();
            return (await GetSnapshotAsync(id, ct))!;
        }
        catch
        {
            tx.Rollback();
            throw;
        }
    }

    // ===== 哈希历史查询（异常检测用） =====

    public async Task<IReadOnlyList<SnapshotFileEntity>> GetHashHistoryAsync(
        string sha256, int recentSnapshotCount, bool includeWorkspace = true, CancellationToken ct = default)
    {
        using var conn = _connectionFactory.CreateConnection();

        // 取最近 N 次命名快照的 Id
        var recentSnapshotIds = (await conn.QueryAsync<long>(
            "SELECT Id FROM Snapshots WHERE Id != @WorkspaceId ORDER BY CreatedAt DESC LIMIT @Count",
            new { WorkspaceId, Count = recentSnapshotCount })).ToList();

        IEnumerable<SnapshotFileDto> results = Enumerable.Empty<SnapshotFileDto>();

        if (recentSnapshotIds.Count > 0)
        {
            results = await conn.QueryAsync<SnapshotFileDto>(
                "SELECT * FROM SnapshotFiles WHERE Sha256 = @Sha256 AND SnapshotId IN @SnapshotIds",
                new { Sha256 = sha256, SnapshotIds = recentSnapshotIds });
        }

        if (includeWorkspace)
        {
            var workspaceHits = await conn.QueryAsync<SnapshotFileDto>(
                "SELECT * FROM SnapshotFiles WHERE Sha256 = @Sha256 AND SnapshotId = @WorkspaceId",
                new { Sha256 = sha256, WorkspaceId });
            results = results.Concat(workspaceHits);
        }

        return results.Select(d => d.ToEntity()).ToList();
    }

    public async Task<IReadOnlyDictionary<string, List<SnapshotFileEntity>>> GetHashPathHistoryAsync(
        int recentSnapshotCount, bool includeWorkspace = true, int? timeWindowHours = null, CancellationToken ct = default)
    {
        if (_hashPathCache != null)
        {
            var cacheKey = $"hashHistory_{recentSnapshotCount}_{includeWorkspace}_{timeWindowHours}";
            if (_hashPathCache.TryGet(cacheKey, out var cachedEntries))
            {
                return cachedEntries.GroupBy(e => e.Sha256)
                    .ToDictionary(g => g.Key, g => g.ToList());
            }
        }

        using var conn = _connectionFactory.CreateConnection();

        var recentSnapshotIds = (await conn.QueryAsync<long>(
            "SELECT Id FROM Snapshots WHERE Id != @WorkspaceId ORDER BY CreatedAt DESC LIMIT @Count",
            new { WorkspaceId, Count = recentSnapshotCount })).ToList();

        IEnumerable<SnapshotFileDto> allFiles = Enumerable.Empty<SnapshotFileDto>();

        var timeFilter = timeWindowHours.HasValue
            ? $" AND CapturedAt >= @TimeThreshold"
            : "";
        var parameters = new Dictionary<string, object> { { "SnapshotIds", recentSnapshotIds } };
        if (timeWindowHours.HasValue)
        {
            parameters["TimeThreshold"] = DateTime.UtcNow.AddHours(-timeWindowHours.Value).ToString("O");
        }

        if (recentSnapshotIds.Count > 0)
        {
            allFiles = await conn.QueryAsync<SnapshotFileDto>(
                $"SELECT * FROM SnapshotFiles WHERE SnapshotId IN @SnapshotIds{timeFilter} ORDER BY CapturedAt DESC",
                parameters);
        }

        if (includeWorkspace)
        {
            var workspaceParams = new Dictionary<string, object> { { "WorkspaceId", WorkspaceId } };
            if (timeWindowHours.HasValue)
            {
                workspaceParams["TimeThreshold"] = parameters["TimeThreshold"];
            }
            var workspaceFiles = await conn.QueryAsync<SnapshotFileDto>(
                $"SELECT * FROM SnapshotFiles WHERE SnapshotId = @WorkspaceId{timeFilter} ORDER BY CapturedAt DESC",
                workspaceParams);
            allFiles = allFiles.Concat(workspaceFiles);
        }

        var result = allFiles
            .GroupBy(d => d.Sha256)
            .ToDictionary(g => g.Key, g => g.Select(d => d.ToEntity()).ToList());

        if (_hashPathCache != null)
        {
            var cacheKey = $"hashHistory_{recentSnapshotCount}_{includeWorkspace}_{timeWindowHours}";
            var flatList = result.SelectMany(kv => kv.Value).ToList();
            _hashPathCache.Set(cacheKey, flatList);
        }

        return result;
    }

    public async Task<IReadOnlyList<SnapshotFileEntity>> GetFilesForDetectionAsync(
        int recentSnapshotCount, bool includeWorkspace = true, CancellationToken ct = default)
    {
        using var conn = _connectionFactory.CreateConnection();

        var recentSnapshotIds = (await conn.QueryAsync<long>(
            "SELECT Id FROM Snapshots WHERE Id != @WorkspaceId ORDER BY CreatedAt DESC LIMIT @Count",
            new { WorkspaceId, Count = recentSnapshotCount })).ToList();

        IEnumerable<SnapshotFileDto> allFiles = Enumerable.Empty<SnapshotFileDto>();

        if (recentSnapshotIds.Count > 0)
        {
            allFiles = await conn.QueryAsync<SnapshotFileDto>(
                "SELECT * FROM SnapshotFiles WHERE SnapshotId IN @SnapshotIds",
                new { SnapshotIds = recentSnapshotIds });
        }

        if (includeWorkspace)
        {
            var workspaceFiles = await conn.QueryAsync<SnapshotFileDto>(
                "SELECT * FROM SnapshotFiles WHERE SnapshotId = @WorkspaceId",
                new { WorkspaceId });
            allFiles = allFiles.Concat(workspaceFiles);
        }

        return allFiles.Select(d => d.ToEntity()).ToList();
    }
}
