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
        => Load().TryGetValue(identity, out var tokens) ? new HashSet<string>(tokens, StringComparer.Ordinal) : new HashSet<string>(StringComparer.Ordinal);

    private static bool Valid(EventIdentity id) => !string.IsNullOrWhiteSpace(id.AssetName)
        && id.StorageEventId.Length != 0 && !WeddingMemento.IsWeddingIdentity(id);

    internal bool Record(EventIdentity identity, IEnumerable<string> newTokens)
    {
        if (!Valid(identity)) return false;
        var current = Load();
        if (readOnly) return false;
        var old = current.GetValueOrDefault(identity);
        HashSet<string> merged = old is null ? new(StringComparer.Ordinal) : new(old, StringComparer.Ordinal);
        merged.UnionWith(newTokens.Where(t => !string.IsNullOrWhiteSpace(t)).Select(t => t.Trim()));
        if (merged.Count == (old?.Count ?? 0)) return true;
        return Write(new(current) { [identity] = merged });
    }

    internal bool Adopt(EventIdentity current, EventIdentity former)
    {
        if (!Valid(current) || !Valid(former) || current == former) return false;
        var entries = Load();
        if (readOnly || !entries.TryGetValue(former, out var old)) return false;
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
            fs.WriteNewFlushed(pending, JsonSerializer.SerializeToUtf8Bytes(new Document(1,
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

    private Dictionary<EventIdentity, HashSet<string>> Load()
    {
        if (records is not null) return records;
        records = new();
        try
        {
            if (!fs.FileExists(FilePath)) return records;
            try { return records = Read(FilePath); }
            catch (Exception ex) when (ex is InvalidDataException or JsonException or IOException or UnauthorizedAccessException)
            {
                warn("Unreadable branches: " + ex.Message);
                foreach (string backup in Backups())
                {
                    try { return records = Read(backup); }
                    catch (Exception bad) when (bad is InvalidDataException or JsonException or IOException or UnauthorizedAccessException or NotSupportedException) { }
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException) { warn(ex.Message); }
        readOnly = true;
        warn("Branch history is read-only.");
        return records;
    }

    private Dictionary<EventIdentity, HashSet<string>> Read(string path)
    {
        if (fs.GetFileLength(path) > 4 * 1024 * 1024) throw new InvalidDataException("Branch history is too large.");
        using JsonDocument json = JsonDocument.Parse(fs.ReadAllBytes(path));
        var root = json.RootElement;
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("Version", out var version)
            || version.ValueKind != JsonValueKind.Number || !version.TryGetInt32(out int number))
            throw new InvalidDataException("Missing branches version.");
        if (number != 1) throw new NotSupportedException($"Unsupported branches version {number}.");
        Document doc = root.Deserialize<Document>()!;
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
