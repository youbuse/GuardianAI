namespace GuardianAI.Core.Entities;

public class ProcessEntity
{
    public int Pid { get; }
    public int ParentPid { get; set; }
    public string ProcessName { get; set; } = string.Empty;
    public string CommandLine { get; set; } = string.Empty;
    public DateTime StartTime { get; set; }

    public ProcessEntity(int pid)
    {
        if (pid < 0)
            throw new ArgumentException("Pid must be greater than or equal to 0.", nameof(pid));
        Pid = pid;
    }
}
