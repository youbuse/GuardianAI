using System.Security.Cryptography;
using GuardianAI.Core.Entities;
using GuardianAI.Core.Interfaces.Repositories;
using Serilog;

namespace GuardianAI.Infrastructure.Scanning;

public readonly struct ScanProgress
{
    public string CurrentPath { get; init; }
    public int FileCount { get; init; }
}

/// <summary>
/// 目录扫描器。扫描前清空工作区，遍历目录计算哈希，写入工作区（SnapshotId=0）。
/// </summary>
public class DirectoryScanner
{
    private readonly ISnapshotRepository _repository;
    private readonly ILogger _logger;

    public DirectoryScanner(ISnapshotRepository repository, ILogger logger)
    {
        _repository = repository;
        _logger = logger;
    }

    public async Task<int> ScanAsync(IEnumerable<string> rootPaths, IProgress<ScanProgress>? progress = null, CancellationToken ct = default)
    {
        var rootList = rootPaths.ToList();
        var totalCount = 0;

        await _repository.ClearWorkspaceAsync(ct);
        await _repository.UpdateWorkspaceScanPathAsync(string.Join(";", rootList), ct);

        _logger.Information("工作区已清空，开始扫描任务，目标目录数: {Count}", rootList.Count);

        var options = new EnumerationOptions
        {
            RecurseSubdirectories = true,
            IgnoreInaccessible = true,
            AttributesToSkip = FileAttributes.System | FileAttributes.Hidden,
            MaxRecursionDepth = 64
        };

        foreach (var root in rootList)
        {
            if (!Directory.Exists(root))
            {
                _logger.Warning("目录不存在，跳过: {Path}", root);
                continue;
            }

            _logger.Information("扫描目录: {Path}", root);
            var dirCount = await ScanDirectoryAsync(root, options, progress, ct);
            totalCount += dirCount;
        }

        _logger.Information("扫描完成，共处理 {Count} 个文件", totalCount);
        return totalCount;
    }

    private async Task<int> ScanDirectoryAsync(string root, EnumerationOptions options, IProgress<ScanProgress>? progress, CancellationToken ct)
    {
        var count = 0;

        try
        {
            foreach (var filePath in Directory.EnumerateFiles(root, "*", options))
            {
                ct.ThrowIfCancellationRequested();

                try
                {
                    await ProcessFileAsync(filePath, ct);
                    count++;
                    progress?.Report(new ScanProgress { CurrentPath = root, FileCount = count });
                }
                catch (Exception ex)
                {
                    _logger.Warning(ex, "处理文件失败: {Path}", filePath);
                }
            }
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "扫描目录出错: {Path}", root);
        }

        return count;
    }

    private async Task ProcessFileAsync(string filePath, CancellationToken ct)
    {
        var fileInfo = new FileInfo(filePath);
        if (!fileInfo.Exists) return;

        var sha256 = await ComputeSha256Async(filePath, ct);
        var md5 = await ComputeMd5Async(filePath, ct);

        var fileEntity = new SnapshotFileEntity
        {
            FilePath = filePath,
            Sha256 = sha256,
            Md5 = md5,
            FileSize = fileInfo.Length,
            CapturedAt = DateTime.UtcNow
        };

        await _repository.AddWorkspaceFileAsync(fileEntity, ct);
        _logger.Debug("已索引文件: {Path}", filePath);
    }

    private static async Task<string> ComputeSha256Async(string filePath, CancellationToken ct)
    {
        await using var stream = File.OpenRead(filePath);
        var hash = await SHA256.HashDataAsync(stream, ct);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    private static async Task<string> ComputeMd5Async(string filePath, CancellationToken ct)
    {
        await using var stream = File.OpenRead(filePath);
        var hash = await MD5.HashDataAsync(stream, ct);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }
}
