using System.IO;
using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using GuardianAI.Core.Interfaces.Repositories;
using GuardianAI.Infrastructure.Data;
using GuardianAI.Infrastructure.Data.Repositories;
using GuardianAI.Infrastructure.Scanning;
using GuardianAI.Infrastructure.Logging;
using GuardianAI.Infrastructure.Configuration;
using GuardianAI.Infrastructure.Caching;
using Serilog;
using GuardianAI.Core.Interfaces.Services;
using GuardianAI.Analytics.Engine;

namespace GuardianAI.UI;

public partial class App : System.Windows.Application
{
    public IServiceProvider Services { get; private set; } = null!;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        const string dataDir = @"F:\youbuse\GuardianAI";
        Directory.CreateDirectory(dataDir);

        var dbPath = Path.Combine(dataDir, "guardianai.db");
        var logDir = Path.Combine(dataDir, "logs");
        var configPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "DetectionProfile.json");

        var logger = LoggingSetup.CreateLogger(logDir);
        Log.Logger = logger;

        var services = new ServiceCollection();
        services.AddSingleton(logger);
        services.AddSingleton<IConfigProvider>(new ConfigProvider(logger, configPath));
        services.AddSingleton<IHashPathCache, HashPathCache>();
        var connectionFactory = new DbConnectionFactory($"Data Source={dbPath};Foreign Keys=True");
        services.AddSingleton(connectionFactory);
        services.AddSingleton(new DatabaseInitializer(connectionFactory, dbPath));
        services.AddSingleton<ISnapshotRepository, SnapshotRepository>();
        services.AddSingleton<IComparisonService, ComparisonService>();
        services.AddSingleton<IAnomalyDetector, RenameAnomalyDetector>();
        services.AddSingleton<IAnomalyDetector, RandomFilenameDetector>();
        services.AddSingleton<IAnomalyDetectionService, AnomalyDetectionService>();
        services.AddSingleton<ICombinedAnomalyScorer, CombinedAnomalyScorer>();
        services.AddSingleton<DirectoryScanner>();
        services.AddTransient<ViewModels.MainViewModel>();

        Services = services.BuildServiceProvider();

        var initializer = Services.GetRequiredService<DatabaseInitializer>();
        initializer.Initialize();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        Log.CloseAndFlush();
        base.OnExit(e);
    }
}

