using GuardianAI.Core.Entities;

namespace GuardianAI.Core.Models;

public class BehaviorContext
{
    public ProcessEntity Process { get; set; } = null!;
    public FileEntity? File { get; set; }
    public List<string> BehaviorSignals { get; set; } = [];
}
