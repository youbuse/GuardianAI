using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GuardianAI.Core.Entities;
using GuardianAI.Core.Enums;
using GuardianAI.Core.Interfaces.Repositories;
using GuardianAI.Core.Interfaces.Services;
using GuardianAI.Core.Models;
using GuardianAI.Infrastructure.Configuration;
using GuardianAI.Infrastructure.Scanning;
using GuardianAI.UI.Views;

namespace GuardianAI.UI.ViewModels;

public partial class MainViewModel : ObservableObject
{
    private readonly ISnapshotRepository _repository;
    private readonly DirectoryScanner _scanner;
    private readonly IComparisonService _comparisonService;
    private readonly IAnomalyDetectionService _anomalyService;
    private readonly ICombinedAnomalyScorer _combinedScorer;
    private readonly IConfigProvider _configProvider;
    private CancellationTokenSource? _cts;

    [ObservableProperty]
    private string _statusText = "就绪";

    [ObservableProperty]
    private string _scanPath = @"C:\";

    [ObservableProperty]
    private bool _isScanning;

    [ObservableProperty]
    private string _currentScanningPath = string.Empty;

    public ObservableCollection<ScanTarget> ScanTargets { get; } = [];

    [ObservableProperty]
    private int _fileCount;

    [ObservableProperty]
    private SnapshotEntity? _selectedSnapshot;

    [ObservableProperty]
    private SnapshotEntity? _baselineForComparison;

    [ObservableProperty]
    private SnapshotEntity? _targetForComparison;

    [ObservableProperty]
    private string _comparisonSummary = string.Empty;

    [ObservableProperty]
    private string _anomalySummary = string.Empty;

    [ObservableProperty]
    private int _activeTab;

    [ObservableProperty]
    private int _recentSnapshotCount = 5;

    [ObservableProperty]
    private bool _includeWorkspace = true;

    [ObservableProperty]
    private int _randomFilenameMinConfidence = 60;

    [ObservableProperty]
    private int _timeWindowHours = 24;

    [ObservableProperty]
    private double _renameWeight = 0.5;

    [ObservableProperty]
    private double _randomWeight = 0.5;

    public ObservableCollection<SnapshotFileEntity> Files { get; } = [];

    public ObservableCollection<SnapshotEntity> Snapshots { get; } = [];

    public ObservableCollection<FileChangeRecord> ComparisonChanges { get; } = [];

    public ObservableCollection<AnomalyDisplayRow> Anomalies { get; } = [];

    public MainViewModel(
        ISnapshotRepository repository,
        DirectoryScanner scanner,
        IComparisonService comparisonService,
        IAnomalyDetectionService anomalyService,
        ICombinedAnomalyScorer combinedScorer,
        IConfigProvider configProvider)
    {
        _repository = repository;
        _scanner = scanner;
        _comparisonService = comparisonService;
        _anomalyService = anomalyService;
        _combinedScorer = combinedScorer;
        _configProvider = configProvider;
        InitializeScanTargets();
        LoadConfigFromProfile();
    }

    private void LoadConfigFromProfile()
    {
        var profile = _configProvider.GetProfile();
        TimeWindowHours = profile.RenameSettings.TimeWindowHours;
        RenameWeight = profile.GeneralSettings.RenameWeight;
        RandomWeight = profile.GeneralSettings.RandomWeight;
    }

    public async Task InitializeAsync()
    {
        await LoadWorkspaceFilesAsync();
        await LoadSnapshotsAsync();
    }

    private void InitializeScanTargets()
    {
        var presets = new[]
        {
            new ScanTarget { Path = @"C:\Windows\System32", Name = "System32", IsChecked = false },
            new ScanTarget { Path = @"C:\Program Files", Name = "Program Files", IsChecked = false },
            new ScanTarget { Path = @"C:\Program Files (x86)", Name = "Program Files (x86)", IsChecked = false },
            new ScanTarget { Path = @"C:\Users", Name = "用户目录", IsChecked = false },
            new ScanTarget { Path = @"C:\Windows\SysWOW64", Name = "SysWOW64", IsChecked = false },
            new ScanTarget { Path = @"C:\Windows\Temp", Name = "临时目录", IsChecked = false },
        };

        foreach (var preset in presets)
        {
            if (System.IO.Directory.Exists(preset.Path))
            {
                ScanTargets.Add(preset);
            }
        }
    }

    // ===== 扫描 =====

    [RelayCommand]
    private async Task ScanAsync()
    {
        if (IsScanning) return;

        var selectedPaths = GetSelectedScanPaths().ToList();
        if (selectedPaths.Count == 0)
        {
            StatusText = "请选择至少一个扫描目录";
            return;
        }

        IsScanning = true;
        StatusText = "扫描中...";
        _cts = new CancellationTokenSource();
        var totalCount = 0;
        var lastProgressUpdate = DateTime.Now;

        try
        {
            var progress = new Progress<ScanProgress>(update =>
            {
                totalCount += update.FileCount;
                CurrentScanningPath = update.CurrentPath;

                var now = DateTime.Now;
                if ((now - lastProgressUpdate).TotalMilliseconds >= 200)
                {
                    FileCount = totalCount;
                    StatusText = $"扫描中 [{update.CurrentPath}]... 已处理 {totalCount} 个文件";
                    lastProgressUpdate = now;
                }
            });

            var total = await _scanner.ScanAsync(selectedPaths, progress, _cts.Token);

            await LoadWorkspaceFilesAsync();
            StatusText = $"扫描完成，共处理 {total} 个文件";
        }
        catch (OperationCanceledException)
        {
            await LoadWorkspaceFilesAsync();
            StatusText = $"扫描已停止，已处理 {totalCount} 个文件";
        }
        catch (Exception ex)
        {
            StatusText = $"扫描失败: {ex.Message}";
        }
        finally
        {
            IsScanning = false;
            CurrentScanningPath = string.Empty;
            _cts?.Dispose();
            _cts = null;
        }
    }

    [RelayCommand]
    private void AddCustomScanPath()
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = "选择要添加的自定义扫描目录",
            Filter = "文件夹|*.folder",
            CheckFileExists = false,
            CheckPathExists = true,
            ValidateNames = false,
            FileName = "选择文件夹"
        };

        if (dialog.ShowDialog() == true && !string.IsNullOrWhiteSpace(dialog.FileName))
        {
            var selectedPath = System.IO.Path.GetDirectoryName(dialog.FileName) ?? dialog.FileName;
            if (!string.IsNullOrWhiteSpace(selectedPath) && System.IO.Directory.Exists(selectedPath))
            {
                if (!ScanTargets.Any(t => t.Path.Equals(selectedPath, StringComparison.OrdinalIgnoreCase)))
                {
                    ScanTargets.Add(new ScanTarget
                    {
                        Path = selectedPath,
                        Name = System.IO.Path.GetFileName(selectedPath) ?? selectedPath,
                        IsChecked = true,
                        IsPreset = false
                    });
                }
            }
        }
    }

    [RelayCommand]
    private void RemoveSelectedScanPath()
    {
        var toRemove = ScanTargets.Where(t => t.IsChecked && !t.IsPreset).ToList();
        foreach (var target in toRemove)
        {
            ScanTargets.Remove(target);
        }
    }

    [RelayCommand]
    private void RefreshScanPathFromTargets()
    {
        var selectedPaths = GetSelectedScanPaths();
        ScanPath = string.Join("; ", selectedPaths);
    }

    private IEnumerable<string> GetSelectedScanPaths()
    {
        return ScanTargets.Where(t => t.IsChecked).Select(t => t.Path);
    }

    [RelayCommand]
    private void StopScan()
    {
        if (!IsScanning || _cts == null) return;
        _cts.Cancel();
        StatusText = "正在停止扫描...";
    }

    [RelayCommand]
    private async Task ClearWorkspaceAsync()
    {
        if (IsScanning)
        {
            StatusText = "扫描进行中，无法清空工作区";
            return;
        }

        var result = System.Windows.MessageBox.Show(
            "确定要清空当前工作区的所有文件记录吗？\n（不影响已保存的命名快照）",
            "确认清空工作区",
            System.Windows.MessageBoxButton.YesNo,
            System.Windows.MessageBoxImage.Warning);

        if (result != System.Windows.MessageBoxResult.Yes) return;

        try
        {
            StatusText = "正在清空工作区...";
            await _repository.ClearWorkspaceAsync();
            await LoadWorkspaceFilesAsync();
            StatusText = "工作区已清空";
        }
        catch (Exception ex)
        {
            StatusText = $"清空失败: {ex.Message}";
        }
    }

    // ===== 快照管理 =====

    [RelayCommand]
    private async Task SaveAsSnapshotAsync()
    {
        try
        {
            var defaultName = $"Snapshot_{DateTime.Now:yyyyMMdd_HHmm}";
            var snapshot = await _repository.PromoteWorkspaceAsync(defaultName, null);
            await LoadSnapshotsAsync();
            SelectedSnapshot = Snapshots.FirstOrDefault(s => s.Id == snapshot.Id);
            StatusText = $"已保存为快照：{snapshot.Name}（共 {FileCount} 个文件）";
        }
        catch (Exception ex)
        {
            StatusText = $"保存快照失败: {ex.Message}";
        }
    }

    [RelayCommand]
    private async Task DeleteSnapshotAsync()
    {
        if (SelectedSnapshot == null)
        {
            StatusText = "请先选中一个快照";
            return;
        }

        var result = System.Windows.MessageBox.Show(
            $"确定要删除快照「{SelectedSnapshot.Name}」吗？\n其所有文件记录将一并删除（CASCADE）。",
            "确认删除快照",
            System.Windows.MessageBoxButton.YesNo,
            System.Windows.MessageBoxImage.Warning);

        if (result != System.Windows.MessageBoxResult.Yes) return;

        try
        {
            await _repository.DeleteSnapshotAsync(SelectedSnapshot.Id);
            await LoadSnapshotsAsync();
            SelectedSnapshot = null;
            StatusText = "快照已删除";
        }
        catch (Exception ex)
        {
            StatusText = $"删除失败: {ex.Message}";
        }
    }

    [RelayCommand]
    private async Task RenameSnapshotAsync()
    {
        if (SelectedSnapshot == null)
        {
            StatusText = "请先选中一个快照";
            return;
        }

        var dialog = new RenameSnapshotDialog
        {
            Owner = System.Windows.Application.Current.MainWindow,
            SnapshotName = SelectedSnapshot.Name,
            SnapshotDescription = SelectedSnapshot.Description ?? string.Empty
        };

        if (dialog.ShowDialog() != true) return;

        try
        {
            await _repository.RenameSnapshotAsync(SelectedSnapshot.Id, dialog.SnapshotName);
            if (!string.IsNullOrWhiteSpace(dialog.SnapshotDescription))
            {
                await _repository.UpdateSnapshotDescriptionAsync(SelectedSnapshot.Id, dialog.SnapshotDescription);
            }
            await LoadSnapshotsAsync();
            StatusText = $"快照已重命名为：{dialog.SnapshotName}";
        }
        catch (Exception ex)
        {
            StatusText = $"重命名失败: {ex.Message}";
        }
    }

    [RelayCommand]
    private async Task SetBaselineAsync()
    {
        if (SelectedSnapshot == null)
        {
            StatusText = "请先选中一个快照";
            return;
        }

        try
        {
            var newBaseline = !SelectedSnapshot.IsBaseline;
            await _repository.SetBaselineAsync(SelectedSnapshot.Id, newBaseline);
            await LoadSnapshotsAsync();
            // 重新选中（刷新后对象已替换）
            SelectedSnapshot = Snapshots.FirstOrDefault(s => s.Id == SelectedSnapshot.Id);
            StatusText = newBaseline
                ? $"已将「{SelectedSnapshot?.Name}」设为基线"
                : "已取消基线标志";
        }
        catch (Exception ex)
        {
            StatusText = $"设置基线失败: {ex.Message}";
        }
    }

    // ===== 对比 =====

    [RelayCommand]
    private async Task CompareSnapshotsAsync()
    {
        if (BaselineForComparison == null || TargetForComparison == null)
        {
            StatusText = "请选择基线快照和目标快照";
            return;
        }

        if (BaselineForComparison.Id == TargetForComparison.Id)
        {
            StatusText = "基线与目标不能相同";
            return;
        }

        try
        {
            StatusText = "正在对比...";
            var result = await _comparisonService.CompareAsync(
                BaselineForComparison.Id, TargetForComparison.Id);

            ComparisonChanges.Clear();
            foreach (var change in result.Changes)
            {
                ComparisonChanges.Add(change);
            }
            ComparisonSummary = $"基线「{result.BaselineSnapshotName}」→ 目标「{result.TargetSnapshotName}」  {result.SummaryText}";
            ActiveTab = 1;
            StatusText = $"对比完成：{result.SummaryText}";
        }
        catch (Exception ex)
        {
            StatusText = $"对比失败: {ex.Message}";
        }
    }

    // ===== 异常检测 =====

    [RelayCommand]
    private async Task DetectAnomaliesAsync()
    {
        try
        {
            StatusText = "正在检测异常行为...";
            var scope = new DetectionScope
            {
                RecentSnapshotCount = RecentSnapshotCount,
                IncludeWorkspace = IncludeWorkspace
            };

            var threshold = new DetectionThreshold
            {
                MinSnapshots = 2,
                MinDistinctPaths = 2,
                RandomFilenameMinConfidence = RandomFilenameMinConfidence
            };

            var report = await _anomalyService.DetectAsync(scope, threshold);
            var combined = await _combinedScorer.ScoreAsync(scope, threshold);

            Anomalies.Clear();
            foreach (var anomaly in report.Anomalies)
            {
                var displayRow = ToDisplayRow(anomaly);
                var combinedRecord = combined.FirstOrDefault(c => c.Sha256 == anomaly.Sha256);
                if (combinedRecord != null)
                {
                    displayRow.ConfidenceScore = combinedRecord.MergedScore;
                    displayRow.Description = combinedRecord.Description;
                }
                Anomalies.Add(displayRow);
            }

            AnomalySummary = report.SummaryText;
            ActiveTab = 2;
            StatusText = Anomalies.Count > 0
                ? $"发现 {Anomalies.Count} 项可疑：{report.SummaryText}"
                : "未发现可疑改名行为";
        }
        catch (Exception ex)
        {
            StatusText = $"检测失败: {ex.Message}";
        }
    }

    [RelayCommand]
    private async Task MarkAsFalsePositiveAsync(AnomalyDisplayRow row)
    {
        if (string.IsNullOrWhiteSpace(row.ObservedPathsText))
            return;

        try
        {
            var profile = _configProvider.GetProfile();
            var keywords = row.ObservedPathsText.Split(new[] { '|', ' ' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(k => k.Trim())
                .Where(k => !string.IsNullOrWhiteSpace(k));

            foreach (var keyword in keywords)
            {
                if (!profile.RandomSettings.UserWhitelistWords.Contains(keyword, StringComparer.OrdinalIgnoreCase))
                {
                    profile.RandomSettings.UserWhitelistWords.Add(keyword);
                }
            }

            _configProvider.SaveProfile(profile);
            StatusText = $"已将关键词添加到白名单：{string.Join(", ", keywords)}";

            await DetectAnomaliesAsync();
        }
        catch (Exception ex)
        {
            StatusText = $"标记失败: {ex.Message}";
        }
    }

    [RelayCommand]
    private async Task CompareIncrementalAsync()
    {
        try
        {
            StatusText = "正在增量对比...";
            var result = await _comparisonService.CompareIncrementalAsync();

            if (result == null)
            {
                StatusText = "没有可用的基线快照";
                return;
            }

            ComparisonChanges.Clear();
            foreach (var change in result.Changes)
            {
                ComparisonChanges.Add(change);
            }
            ComparisonSummary = $"增量对比：工作区 vs 基线「{result.BaselineSnapshotName}」  {result.SummaryText}";
            ActiveTab = 1;
            StatusText = $"增量对比完成：{result.SummaryText}";
        }
        catch (Exception ex)
        {
            StatusText = $"增量对比失败: {ex.Message}";
        }
    }

    // ===== 数据加载 =====

    private async Task LoadWorkspaceFilesAsync()
    {
        var files = await _repository.GetWorkspaceFilesAsync(limit: 1000);
        Files.Clear();
        foreach (var f in files)
        {
            Files.Add(f);
        }
        FileCount = Files.Count;

        if (FileCount == 1000)
        {
            StatusText += "（结果过多，仅显示最新 1000 条）";
        }
    }

    private async Task LoadSnapshotsAsync()
    {
        var snaps = await _repository.GetAllSnapshotsAsync();
        Snapshots.Clear();
        foreach (var s in snaps)
        {
            Snapshots.Add(s);
        }
    }

    // ===== AnomalyDisplayRow 转换 =====

    private static AnomalyDisplayRow ToDisplayRow(AnomalyRecord anomaly)
    {
        var typeDisplay = anomaly.Type switch
        {
            AnomalyType.HashRenaming => "哈希改名",
            AnomalyType.SizeAnomaly => "大小异常",
            AnomalyType.PathAnomaly => "路径异常",
            AnomalyType.TimestampAnomaly => "时间戳异常",
            AnomalyType.HashCollision => "哈希碰撞",
            AnomalyType.RandomFilename => "随机文件名",
            _ => anomaly.Type.ToString()
        };

        var severityDisplay = anomaly.Severity switch
        {
            Severity.Critical => "严重",
            Severity.Warning => "警告",
            Severity.Info => "信息",
            _ => anomaly.Severity.ToString()
        };

        var row = new AnomalyDisplayRow
        {
            TypeDisplay = typeDisplay,
            SeverityDisplay = severityDisplay,
            Severity = anomaly.Severity,
            Sha256 = anomaly.Sha256,
            Description = anomaly.Description
        };

        if (anomaly is RenameAnomalyRecord rename)
        {
            row.PathCount = rename.DistinctPathCount;
            row.SnapshotCount = rename.SnapshotCount;
            row.ObservedPathsText = string.Join(" | ", rename.ObservedPaths);
            row.ObservationTimesText = string.Join(" | ",
                rename.ObservationTimes.Select(t => t.ToString("yyyy-MM-dd HH:mm")));
        }
        else if (anomaly is RandomFilenameAnomalyRecord random)
        {
            row.ConfidenceScore = random.ConfidenceScore;
            row.ObservedPathsText = random.FileName;
        }

        return row;
    }
}

/// <summary>
/// 异常检测结果的扁平包装行（消化多态绑定，供 DataGrid 直接绑定）。
/// </summary>
public class AnomalyDisplayRow
{
    public string TypeDisplay { get; set; } = string.Empty;
    public string SeverityDisplay { get; set; } = string.Empty;
    public Severity Severity { get; set; } = Severity.Info;
    public string Sha256 { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public int PathCount { get; set; }
    public int SnapshotCount { get; set; }
    public int ConfidenceScore { get; set; }
    public string ObservedPathsText { get; set; } = string.Empty;
    public string ObservationTimesText { get; set; } = string.Empty;
}

public class ScanTarget : ObservableObject
{
    public string Path { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public bool IsPreset { get; set; } = true;

    private bool _isChecked;
    public bool IsChecked
    {
        get => _isChecked;
        set => SetProperty(ref _isChecked, value);
    }
}
