using System.Data;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using Dapper;

namespace GuardianAI.Infrastructure.Data;

/// <summary>
/// 数据库初始化与迁移管理。支持版本追踪、事务包裹、旧数据迁移。
/// 迁移脚本约定：V{数字}_{名称}.sql，按版本号顺序执行，已执行则跳过。
/// </summary>
public class DatabaseInitializer
{
    private readonly DbConnectionFactory _connectionFactory;
    private readonly string _dbFilePath;
    private const string MigrationNamespace = "GuardianAI.Infrastructure.Data.Migrations";
    private static readonly Regex VersionRegex = new(@"V(\d+)_[^./]*\.sql$", RegexOptions.Compiled);
    private const string BackupSuffix = ".bak_pre_v2";

    public DatabaseInitializer(DbConnectionFactory connectionFactory, string dbFilePath)
    {
        _connectionFactory = connectionFactory;
        _dbFilePath = dbFilePath;
    }

    public void Initialize()
    {
        using var conn = _connectionFactory.CreateConnection();
        conn.Open();

        // Step 1: 引导 schema_version 表（迁移系统的根，最先创建）
        conn.Execute(@"
            CREATE TABLE IF NOT EXISTS schema_version (
                Version    INTEGER PRIMARY KEY,
                Name       TEXT NOT NULL,
                AppliedAt  TEXT NOT NULL
            );");

        // Step 2: 旧库兼容 —— 若 FileInfo 已存在但 schema_version 为空，补记 V1 legacy
        MigrateLegacyV1IfNeeded(conn);

        // Step 3: V2 迁移前自动备份（仅当 V2 未执行且备份不存在）
        BackupDatabaseIfNeeded(conn);

        // Step 4: 解析所有 V*.sql 资源，跳过已执行版本
        var currentVersion = conn.ExecuteScalar<long>(
            "SELECT COALESCE(MAX(Version), 0) FROM schema_version");

        var pendingMigrations = Assembly.GetExecutingAssembly()
            .GetManifestResourceNames()
            .Where(n => n.StartsWith(MigrationNamespace) && n.EndsWith(".sql"))
            .Select(n => new { Resource = n, Version = ParseVersion(n) })
            .Where(m => m.Version > currentVersion)
            .OrderBy(m => m.Version)
            .ToList();

        // Step 5: 逐个执行迁移（事务包裹，失败回滚，schema_version 不记录 → 下次重启重试）
        foreach (var migration in pendingMigrations)
        {
            using var tx = conn.BeginTransaction();
            try
            {
                var sql = ReadEmbeddedResource(migration.Resource);
                conn.Execute(sql, transaction: tx);

                // V2 特殊处理：把旧 FileInfo 数据迁移到工作区（SnapshotId=0），再 DROP 旧表
                // 顺序：V2 脚本建新表 → 此处搬数据 → DROP 旧表 → 记录版本（全在同一事务）
                if (migration.Version == 2)
                {
                    MigrateFileInfoToWorkspace(conn, tx);
                    conn.Execute("DROP TABLE IF EXISTS FileInfo;", transaction: tx);
                }

                conn.Execute(
                    "INSERT INTO schema_version (Version, Name, AppliedAt) VALUES (@Version, @Name, @AppliedAt)",
                    new { Version = migration.Version, Name = migration.Resource, AppliedAt = DateTime.UtcNow.ToString("O") },
                    transaction: tx);
                tx.Commit();
            }
            catch
            {
                tx.Rollback();
                throw;
            }
        }
    }

    private static int ParseVersion(string resourceName)
    {
        // 资源名形如 "GuardianAI.Infrastructure.Data.Migrations.V1_Initial.sql"
        // 直接在完整资源名上匹配末尾的 V{N}_*.sql（资源名用点号分隔，无路径分隔符）
        var match = VersionRegex.Match(resourceName);
        return match.Success ? int.Parse(match.Groups[1].Value) : 0;
    }

    private static string ReadEmbeddedResource(string resourceName)
    {
        using var stream = Assembly.GetExecutingAssembly()
            .GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"嵌入资源 {resourceName} 不存在");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    private static void MigrateLegacyV1IfNeeded(IDbConnection conn)
    {
        // 若 schema_version 已有记录，说明不是旧库
        var versionCount = conn.ExecuteScalar<long>("SELECT COUNT(*) FROM schema_version");
        if (versionCount > 0) return;

        // 检查是否存在 FileInfo 表（V1 旧库标志）
        var tables = conn.Query<string>("SELECT name FROM sqlite_master WHERE type='table'").ToList();
        if (tables.Contains("FileInfo"))
        {
            // 旧库：V1 实际已应用但未记录到 schema_version，补记
            conn.Execute(
                "INSERT INTO schema_version (Version, Name, AppliedAt) VALUES (1, 'V1_Initial (legacy)', @Now)",
                new { Now = DateTime.UtcNow.ToString("O") });
        }
    }

    private static void MigrateFileInfoToWorkspace(IDbConnection conn, IDbTransaction tx)
    {
        // 检查 FileInfo 表是否存在（新库无此表，跳过迁移）
        var fileInfoExists = conn.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name='FileInfo'",
            transaction: tx);
        if (fileInfoExists == 0) return;

        // 把 FileInfo 数据搬到 SnapshotFiles (SnapshotId=0)
        // 用 INSERT OR IGNORE 避免违反 UNIQUE(SnapshotId, FilePath) 约束
        conn.Execute(@"
            INSERT OR IGNORE INTO SnapshotFiles (SnapshotId, FilePath, Sha256, Md5, FileSize, CapturedAt)
            SELECT 0, FilePath, Sha256, Md5, FileSize, CreatedAt FROM FileInfo;",
            transaction: tx);
    }

    private void BackupDatabaseIfNeeded(IDbConnection conn)
    {
        // V2 已执行则无需备份
        var v2Applied = conn.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM schema_version WHERE Version >= 2");
        if (v2Applied > 0) return;

        // 备份已存在则跳过（避免每次启动重复备份）
        var backupPath = _dbFilePath + BackupSuffix;
        if (File.Exists(backupPath)) return;

        // 源库不存在则跳过（首次启动，无库可备份）
        if (!File.Exists(_dbFilePath)) return;

        try
        {
            File.Copy(_dbFilePath, backupPath, overwrite: false);
        }
        catch
        {
            // 备份失败不阻塞迁移流程，继续执行
            // 实际项目应注入 ILogger 记录警告
        }
    }
}
