using System.Collections.Generic;

namespace GuardianAI.Core.Models;

public class DetectionProfile
{
    public RenameSettings RenameSettings { get; set; } = new();
    public RandomSettings RandomSettings { get; set; } = new();
    public GeneralSettings GeneralSettings { get; set; } = new();
}

public class RenameSettings
{
    public int MinSnapshots { get; set; } = 2;
    public int MinDistinctPaths { get; set; } = 2;
    public int TimeWindowHours { get; set; } = 24;
    public Dictionary<string, int> PathRiskLevels { get; set; } = new()
    {
        { @"C:\Windows\System32", 10 },
        { @"C:\Windows\SysWOW64", 10 },
        { @"C:\Windows\WinSxS", 5 },
        { @"C:\Program Files", 3 },
        { @"C:\Program Files (x86)", 3 },
        { @"C:\Users", 2 },
        { @"C:\Windows\Temp", 8 },
        { @"C:\Users\Default\AppData", 8 },
        { @"C:\Users\Public", 5 }
    };
}

public class RandomSettings
{
    public SignalWeights SignalWeights { get; set; } = new();
    public List<string> CommonWords { get; set; } = new()
    {
        "setup", "install", "update", "config", "data", "temp", "cache", "log", "bin",
        "exe", "dll", "sys", "dat", "cfg", "ini", "xml", "json", "txt", "log",
        "program", "service", "agent", "client", "server", "driver", "helper", "tool",
        "win", "system", "user", "app", "file", "doc", "image", "video", "audio",
        "backup", "restore", "sync", "task", "job", "process", "thread", "core",
        "main", "start", "stop", "run", "init", "clean", "scan", "check", "test"
    };
    public List<string> UserWhitelistWords { get; set; } = [];
    public Dictionary<string, int> ExtensionRiskMap { get; set; } = new()
    {
        { ".exe", 15 },
        { ".dll", 10 },
        { ".scr", 20 },
        { ".bat", 15 },
        { ".cmd", 15 },
        { ".ps1", 15 },
        { ".com", 15 },
        { ".msi", 10 },
        { ".txt", -5 },
        { ".log", -5 },
        { ".tmp", 0 },
        { ".dat", 5 },
        { ".cfg", -3 },
        { ".ini", -3 },
        { ".xml", -3 },
        { ".json", -3 },
        { ".md", -5 },
        { ".pdf", -3 },
        { ".doc", -3 },
        { ".docx", -3 },
        { ".xls", -3 },
        { ".xlsx", -3 },
        { ".ppt", -3 },
        { ".pptx", -3 },
        { ".zip", 0 },
        { ".rar", 0 },
        { ".7z", 0 },
        { ".tar", 0 }
    };
}

public class SignalWeights
{
    public int EntropyWeight { get; set; } = 30;
    public int VowelRatioWeight { get; set; } = 25;
    public int DigitRatioWeight { get; set; } = 20;
    public int CommonWordWeight { get; set; } = 25;
    public int ConsonantClusterWeight { get; set; } = 15;
    public int PathDepthWeight { get; set; } = 10;
    public int FileSizeWeight { get; set; } = 10;
}

public class GeneralSettings
{
    public bool EnableCache { get; set; } = true;
    public int MaxParallelism { get; set; } = 4;
    public double RenameWeight { get; set; } = 0.5;
    public double RandomWeight { get; set; } = 0.5;
}