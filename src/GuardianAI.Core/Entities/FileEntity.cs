namespace GuardianAI.Core.Entities;

public class FileEntity
{
    private string _sha256 = string.Empty;

    public long Id { get; set; }

    public string FilePath { get; set; } = string.Empty;

    public string Sha256
    {
        get => _sha256;
        set
        {
            if (string.IsNullOrWhiteSpace(value))
                throw new ArgumentException("Sha256 cannot be null or whitespace.", nameof(value));
            _sha256 = value;
        }
    }

    public string Md5 { get; set; } = string.Empty;
    public long FileSize { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
