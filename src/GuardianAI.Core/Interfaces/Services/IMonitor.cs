namespace GuardianAI.Core.Interfaces.Services;

public interface IMonitor
{
    Task StartAsync(CancellationToken ct);
    Task StopAsync(CancellationToken ct);
}
