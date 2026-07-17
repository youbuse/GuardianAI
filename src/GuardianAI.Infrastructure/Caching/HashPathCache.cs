using System.Collections.Concurrent;
using GuardianAI.Core.Entities;

namespace GuardianAI.Infrastructure.Caching;

public interface IHashPathCache
{
    void Set(string sha256, List<SnapshotFileEntity> entries);
    bool TryGet(string sha256, out List<SnapshotFileEntity>? entries);
    void Remove(string sha256);
    void Clear();
    int Count { get; }
}

public class HashPathCache : IHashPathCache
{
    private readonly ConcurrentDictionary<string, CachedEntry> _cache = new();
    private readonly TimeSpan _cacheDuration = TimeSpan.FromMinutes(5);

    private class CachedEntry
    {
        public List<SnapshotFileEntity> Entries { get; set; } = [];
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }

    public void Set(string sha256, List<SnapshotFileEntity> entries)
    {
        _cache[sha256] = new CachedEntry { Entries = entries, CreatedAt = DateTime.UtcNow };
    }

    public bool TryGet(string sha256, out List<SnapshotFileEntity>? entries)
    {
        entries = null;

        if (!_cache.TryGetValue(sha256, out var entry))
            return false;

        if (DateTime.UtcNow - entry.CreatedAt > _cacheDuration)
        {
            _cache.TryRemove(sha256, out _);
            return false;
        }

        entries = entry.Entries;
        return true;
    }

    public void Remove(string sha256)
    {
        _cache.TryRemove(sha256, out _);
    }

    public void Clear()
    {
        _cache.Clear();
    }

    public int Count => _cache.Count;
}