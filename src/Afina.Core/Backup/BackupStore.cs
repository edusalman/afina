using Afina.Core.Platform;

namespace Afina.Core.Backup;

/// <summary>One original value, saved before Afina changed it.</summary>
public sealed class BackupItem
{
    /// <summary>reg, dxpair, power, plan, mouse or access.</summary>
    public string Kind { get; set; } = "";
    public string Key { get; set; } = "";
    public bool Existed { get; set; }
    public string? ValueKind { get; set; }
    public string? Data { get; set; }
    public DateTime SavedAt { get; set; } = DateTime.Now;
}

/// <summary>
/// The original values Afina replaced, per tweak. The first value saved for a key wins,
/// so applying a tweak twice never overwrites the real original.
/// </summary>
public sealed class BackupStore
{
    private readonly string? _path;
    private readonly Dictionary<string, List<BackupItem>> _items;
    private readonly object _lock = new();

    /// <param name="path">JSON file, or null to keep everything in memory (tests).</param>
    public BackupStore(string? path)
    {
        _path = path;
        _items = path is null ? [] : JsonFile.Load<Dictionary<string, List<BackupItem>>>(path);
    }

    public IReadOnlyCollection<string> TweakIds
    {
        get { lock (_lock) return _items.Keys.ToList(); }
    }

    public bool Has(string tweakId)
    {
        lock (_lock) return _items.TryGetValue(tweakId, out var list) && list.Count > 0;
    }

    public void SaveOriginal(string tweakId, BackupItem item)
    {
        lock (_lock)
        {
            if (!_items.TryGetValue(tweakId, out var list)) _items[tweakId] = list = [];
            if (list.Any(i => i.Kind == item.Kind && i.Key == item.Key)) return;
            list.Add(item);
            Persist();
        }
    }

    public BackupItem? Find(string tweakId, string kind, string key)
    {
        lock (_lock)
            return _items.TryGetValue(tweakId, out var list)
                ? list.FirstOrDefault(i => i.Kind == kind && i.Key == key)
                : null;
    }

    public IReadOnlyList<BackupItem> Items(string tweakId)
    {
        lock (_lock) return _items.TryGetValue(tweakId, out var list) ? list.ToList() : [];
    }

    public void Clear(string tweakId)
    {
        lock (_lock)
        {
            if (_items.Remove(tweakId)) Persist();
        }
    }

    private void Persist()
    {
        if (_path is not null) JsonFile.Save(_path, _items);
    }
}
