using System.Text.Json;
using GuardianAI.Core.Models;
using Serilog;

namespace GuardianAI.Infrastructure.Configuration;

public interface IConfigProvider
{
    DetectionProfile GetProfile();
    void SaveProfile(DetectionProfile profile);
    void Reload();
}

public class ConfigProvider : IConfigProvider
{
    private readonly ILogger _logger;
    private readonly string _configPath;
    private DetectionProfile _profile;
    private readonly object _lock = new();

    public ConfigProvider(ILogger logger, string configPath)
    {
        _logger = logger;
        _configPath = configPath;
        _profile = LoadProfile();
    }

    public DetectionProfile GetProfile()
    {
        lock (_lock)
        {
            return _profile;
        }
    }

    public void SaveProfile(DetectionProfile profile)
    {
        lock (_lock)
        {
            var json = JsonSerializer.Serialize(profile, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(_configPath, json);
            _profile = profile;
            _logger.Information("配置文件已保存: {Path}", _configPath);
        }
    }

    public void Reload()
    {
        lock (_lock)
        {
            _profile = LoadProfile();
            _logger.Information("配置文件已重载");
        }
    }

    private DetectionProfile LoadProfile()
    {
        try
        {
            if (File.Exists(_configPath))
            {
                var json = File.ReadAllText(_configPath);
                var profile = JsonSerializer.Deserialize<DetectionProfile>(json);
                if (profile != null)
                {
                    MergeWithDefaults(profile);
                    return profile;
                }
            }
        }
        catch (Exception ex)
        {
            _logger.Warning(ex, "加载配置文件失败，使用默认配置");
        }

        var defaultProfile = new DetectionProfile();
        SaveProfile(defaultProfile);
        return defaultProfile;
    }

    private void MergeWithDefaults(DetectionProfile profile)
    {
        if (profile.RenameSettings == null)
            profile.RenameSettings = new RenameSettings();
        if (profile.RandomSettings == null)
            profile.RandomSettings = new RandomSettings();
        if (profile.GeneralSettings == null)
            profile.GeneralSettings = new GeneralSettings();
        if (profile.RandomSettings.SignalWeights == null)
            profile.RandomSettings.SignalWeights = new SignalWeights();
    }
}