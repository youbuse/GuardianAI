using GuardianAI.Core.Interfaces.Services;

namespace GuardianAI.Infrastructure.Windows;

public class ProcessMonitor : IMonitor
{
    public Task StartAsync(CancellationToken ct)
    {
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken ct)
    {
        return Task.CompletedTask;
    }
}
