using System.Globalization;
using System.Text.Json;

namespace StardewGallery;

internal sealed class ExploredBranchStore
{
    internal const int MaxBackups = 5;
    private sealed record Entry(string AssetName, string EventId, string[] Tokens);
    private sealed record Document(int Version, List<Entry> Records);
    private readonly IStorageFileSystem fs;
    private readonly Action<string> warn;
    private readonly string folder;
    private string FilePath => Path.Combine(folder, "branches.json");
    private string Archive => Path.Combine(folder, "archive");
    private Dictionary<EventIdentity, HashSet<string>>? records;
    private bool readOnly;
    private long retryReadAt;
    private readonly Dictionary<EventIdentity, HashSet<string>> pendingTokens = [];
    private int retryTicks;

    internal ExploredBranchStore(string root, SaveProfileKey profile, Action<string> warn)
        : this(root, profile, warn, PhysicalStorageFileSystem.Instance) { }

    internal ExploredBranchStore(string root, SaveProfileKey profile, Action<string> warn, IStorageFileSystem fs)
    {
        folder = Path.Combine(root, profile.FarmUniqueId.ToString("X16", CultureInfo.InvariantCulture) + "-"
            + profile.PlayerUniqueId.ToString("X16", CultureInfo.InvariantCulture));
        this.warn = warn;
        this.fs = fs;
    }

    internal IReadOnlySet<string> ReadTokens(EventIdentity identity)
        => Load() is { } current && current.TryGetValue(identity, out var tokens) ? new HashSet<string>(tokens, StringComparer.Ordinal) : new HashSet<string>(StringComparer.Ordinal);

    private static bool Valid(EventIdentity id) => !string.IsNullOrWhiteSpace(id.AssetName)
        && id.StorageEventId.Length != 0 && !WeddingMemento.IsWeddingIdentity(id);

    internal bool Record(EventIdentity identity, IEnumerable<string> newTokens)
    {
        if (!Valid(identity)) return false;
        if (readOnly) return false;
        if (!pendingTokens.TryGetValue(identity, out var tokens))
            pendingTokens[identity] = tokens = new(StringComparer.Ordinal);
        tokens.UnionWith(newTokens.Where(t => !string.IsNullOrWhiteSpace(t)).Select(t => t.Trim()));
        return FlushPending();
    }

    // Each store belongs to one save and player. Never carry pending choices into another profile.
    internal void RetryPending(bool immediately = false)
    {
        if (pendingTokens.Count == 0 || !immediately && retryTicks-- > 0) return;
        FlushPending();
    }

    private bool FlushPending()
    {
        retryTicks = 300;
        var current = Load(forWrite: true);
        if (current is null) return false;
        if (readOnly)
        {
            pendingTokens.Clear();
            return false;
        }

        Dictionary<EventIdentity, HashSet<string>>? next = null;
        foreach (var (id, tokens) in pendingTokens)
        {
            var old = current.GetValueOrDefault(id);
            if (tokens.Count == 0 || old is not null && old.IsSupersetOf(tokens)) continue;
            var merged = old is null ? new HashSet<string>(StringComparer.Ordinal) : new(old, StringComparer.Ordinal);
            merged.UnionWith(tokens);
            (next ??= new(current))[id] = merged;
        }
        if (next is not null && !Write(next)) return false;
        pendingTokens.Clear();
        return true;
    }

    internal bool Adopt(EventIdentity current, EventIdentity former)
    {
        if (!Valid(current) || !Valid(former) || current == former) return false;
        if (pendingTokens.Count != 0 && !FlushPending()) return false;
        if (records is not null && !records.ContainsKey(former)) return false;
        var entries = Load(forWrite: true);
        if (entries is null || readOnly || !entries.TryGetValue(former, out var old)) return false;
        var merged = new HashSet<string>(old, StringComparer.Ordinal);
        if (entries.TryGetValue(current, out var existing)) merged.UnionWith(existing);
        var next = new Dictionary<EventIdentity, HashSet<string>>(entries) { [current] = merged };
        next.Remove(former);
        return Write(next);
    }

    private bool Write(Dictionary<EventIdentity, HashSet<string>> next)
    {
        string pending = Path.Combine(folder, Guid.NewGuid().ToString("N") + ".pending");
        try
        {
            fs.CreateDirectory(folder);
            StorageDocument.WriteNew(fs, pending, JsonSerializer.SerializeToUtf8Bytes(new Document(1,
                next.Select(p => new Entry(p.Key.AssetName, p.Key.StorageEventId, p.Value.OrderBy(t => t, StringComparer.Ordinal).ToArray())).ToList())));
            if (fs.FileExists(FilePath))
            {
                fs.CreateDirectory(Archive);
                fs.ReplaceFile(pending, FilePath, Path.Combine(Archive, $"branches-{DateTime.UtcNow:yyyyMMddHHmmssfffffff}-{Guid.NewGuid():N}.json"));
            }
            else fs.MoveFile(pending, FilePath);
            records = next;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            records = null; // Merge pending tokens with a fresh read on the next attempt.
            warn("Could not save branches: " + ex.Message);
            try { if (fs.FileExists(pending)) fs.DeleteFile(pending); }
            catch (Exception cleanup) when (cleanup is IOException or UnauthorizedAccessException) { warn(cleanup.Message); }
            return false;
        }
        try { foreach (string old in Backups().Skip(MaxBackups)) fs.DeleteFile(old); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { warn(ex.Message); }
        return true;
    }

    private IEnumerable<string> Backups() => fs.EnumerateFiles(Archive, "branches-*.json")
        .OrderByDescending(fs.GetLastWriteTimeUtc).ThenByDescending(Path.GetFileName, StringComparer.Ordinal);

    private Dictionary<EventIdentity, HashSet<string>>? Load(bool forWrite = false)
    {
        if (records is not null && (!forWrite || readOnly)) return records;
        if (!forWrite && Environment.TickCount64 < retryReadAt) return null;
        var result = StorageDocument.Load(FilePath, Read, Backups, warn);
        if (result.Status == StorageReadStatus.Unavailable)
        {
            records = null;
            retryReadAt = Environment.TickCount64 + 1000;
            return null;
        }
        readOnly = result.Status == StorageReadStatus.ReadOnly;
        return records = result.Value ?? new();
    }

    private Dictionary<EventIdentity, HashSet<string>> Read(string path)
    {
        Document doc = StorageDocument.ReadV1<Document>(fs, path);
        if (doc.Records is null) throw new InvalidDataException("Missing branches records.");
        Dictionary<EventIdentity, HashSet<string>> result = new();
        foreach (var item in doc.Records)
        {
            if (item is null || item.Tokens is null || item.Tokens.Any(string.IsNullOrWhiteSpace))
                throw new InvalidDataException("Invalid branch tokens.");
            EventIdentity id = new(item.AssetName, item.EventId);
            if (WeddingMemento.IsWeddingIdentity(id)) continue;
            if (!Valid(id) || !result.TryAdd(id, item.Tokens.ToHashSet(StringComparer.Ordinal)))
                throw new InvalidDataException("Invalid branch identity.");
        }
        return result;
    }
}
