using System.Text.Json;

namespace StardewGallery;

/// <summary>
/// Cross-save local persistence for favorited story identities in <c>user-data/favorite-events.json</c>.
/// Matches <see cref="EventNameStore"/> durability invariants: flushed temporary write + atomic replace,
/// automatic recovery from the newest valid backup (capped at 5), and read-only protection on newer schema versions.
/// </summary>
internal sealed class FavoriteEventStore
{
    internal const int MaxBackups = 5;

    private sealed record FavoriteRecord(string AssetName, string EventId);
    private sealed record Document(int Version, List<FavoriteRecord> Favorites);

    private readonly string directory;
    private readonly Action<string> warn;
    private readonly IStorageFileSystem fs;
    private Dictionary<EventIdentity, EventIdentity>? favorites;
    private bool readOnly;

    internal FavoriteEventStore(string directory, Action<string> warn)
        : this(directory, warn, PhysicalStorageFileSystem.Instance) { }

    internal FavoriteEventStore(string directory, Action<string> warn, IStorageFileSystem fileSystem)
    {
        this.directory = directory;
        this.warn = warn;
        fs = fileSystem;
    }

    private string FilePath => Path.Combine(directory, "favorite-events.json");
    private string ArchivePath => Path.Combine(directory, "archive");

    internal int Revision { get; private set; }
    internal bool IsReadOnly { get { Load(); return readOnly; } }

    internal bool IsFavorite(EventIdentity identity)
    {
        Load();
        return !WeddingMemento.IsWeddingIdentity(identity) && favorites!.ContainsKey(Canonical(identity));
    }

    internal IReadOnlyList<EventIdentity> All()
    {
        Load();
        return favorites!.Values
            .OrderBy(item => item.AssetName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(item => item.StorageEventId, StringComparer.Ordinal)
            .ToArray();
    }

    internal bool Toggle(EventIdentity identity) => Update(identity, null);

    internal bool Set(EventIdentity identity, bool favorite) => Update(identity, favorite);

    private bool Update(EventIdentity identity, bool? requested)
    {
        Load(forWrite: true);
        if (readOnly || WeddingMemento.IsWeddingIdentity(identity) || string.IsNullOrWhiteSpace(identity.AssetName) || identity.StorageEventId.Length == 0)
            return false;

        EventIdentity normalized = Canonical(identity);
        bool currentlySet = favorites!.ContainsKey(normalized);
        bool favorite = requested ?? !currentlySet;
        if (currentlySet == favorite)
            return true;

        var next = new Dictionary<EventIdentity, EventIdentity>(favorites);
        if (favorite)
            next[normalized] = normalized;
        else
            next.Remove(normalized);
        return Write(next);
    }

    /// <summary>Carry a retired identity's favorite mark onto its current merged identity.</summary>
    internal bool Adopt(EventIdentity current, EventIdentity former)
    {
        EventIdentity normCurrent = Canonical(current);
        EventIdentity normFormer = Canonical(former);
        if (favorites is not null && !favorites.ContainsKey(normFormer)) return false;
        Load(forWrite: true);
        if (readOnly || normCurrent == normFormer || !favorites!.ContainsKey(normFormer))
            return false;

        var next = new Dictionary<EventIdentity, EventIdentity>(favorites);
        next.Remove(normFormer);
        next[normCurrent] = normCurrent;
        return Write(next);
    }

    private static EventIdentity Canonical(EventIdentity identity)
        => new(identity.AssetName, identity.StorageEventId);

    private bool Write(Dictionary<EventIdentity, EventIdentity> next)
    {
        string pending = Path.Combine(directory, "favorite-events-" + Guid.NewGuid().ToString("N") + ".pending");
        try
        {
            fs.CreateDirectory(directory);
            FavoriteRecord[] records = next.Values
                .OrderBy(item => item.AssetName, StringComparer.OrdinalIgnoreCase)
                .ThenBy(item => item.StorageEventId, StringComparer.Ordinal)
                .Select(item => new FavoriteRecord(item.AssetName, item.StorageEventId))
                .ToArray();
            byte[] payload = JsonSerializer.SerializeToUtf8Bytes(new Document(1, records.ToList()));
            StorageDocument.WriteNew(fs, pending, payload);

            if (fs.FileExists(FilePath))
            {
                fs.CreateDirectory(ArchivePath);
                string backup = Path.Combine(ArchivePath, $"favorite-events-{DateTime.UtcNow:yyyyMMddHHmmssfffffff}-{Guid.NewGuid():N}.json");
                fs.ReplaceFile(pending, FilePath, backup);
                TrimBackups();
            }
            else
            {
                fs.MoveFile(pending, FilePath);
            }

            favorites = next;
            Revision++;
            return true;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            try { if (fs.FileExists(pending)) fs.DeleteFile(pending); }
            catch (Exception cleanup) when (cleanup is IOException or UnauthorizedAccessException) { }
            warn("Favorite events could not be saved: " + error.Message);
            return false;
        }
    }

    private void TrimBackups()
    {
        try
        {
            foreach (string old in Backups().Skip(MaxBackups))
                fs.DeleteFile(old);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            warn("Old favorite event backups could not be removed: " + error.Message);
        }
    }

    private IEnumerable<string> Backups()
        => fs.EnumerateFiles(ArchivePath, "favorite-events-*.json")
            .OrderByDescending(path => fs.GetLastWriteTimeUtc(path))
            .ThenByDescending(Path.GetFileName, StringComparer.Ordinal);

    private void Load(bool forWrite = false)
    {
        if (favorites is not null && (!forWrite || readOnly)) return;
        var result = StorageDocument.Load(FilePath, Read, Backups, warn);
        readOnly = result.Status != StorageReadStatus.Writable;
        favorites = result.Value ?? [];
    }

    private Dictionary<EventIdentity, EventIdentity> Read(string path)
    {
        Document doc = StorageDocument.ReadV1<Document>(fs, path);
        if (doc.Favorites is null)
            throw new InvalidDataException("Favorite events document has no Favorites list.");

        Dictionary<EventIdentity, EventIdentity> result = [];
        foreach (FavoriteRecord record in doc.Favorites)
        {
            if (record is null || string.IsNullOrWhiteSpace(record.AssetName) || string.IsNullOrWhiteSpace(record.EventId))
                throw new InvalidDataException("Favorite events document contains an invalid identity.");
            EventIdentity normalized = new(record.AssetName, record.EventId.Trim());
            if (WeddingMemento.IsWeddingIdentity(normalized))
                continue;
            result[normalized] = normalized;
        }
        return result;
    }
}
