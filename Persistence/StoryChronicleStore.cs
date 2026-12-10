using System.Globalization;
using System.Text.Json;

namespace StardewGallery;

internal sealed record StoryDateRecord(int Year, string Season, int DayOfMonth, int Order = 0)
{
    internal bool IsValid => Year >= 1 && DayOfMonth >= 1 && WeddingDateRecord.NormalizeSeason(Season) is not null;
    internal static int SeasonOrder(string? season) => WeddingDateRecord.NormalizeSeason(season) switch
    {
        "spring" => 0, "summer" => 1, "fall" => 2, "winter" => 3, _ => 4
    };
}

internal enum StoryChronicleRecordStatus
{
    Recorded,
    AlreadyRecorded,
    InvalidInput,
    ReadOnly,
    Failed
}

internal sealed class StoryChronicleStore
{
    internal const int MaxBackups = 5;
    private sealed record Entry(string EventId, StoryDateRecord Date);
    private sealed record Document(int Version, List<Entry> Records);
    private readonly IStorageFileSystem fs;
    private readonly Action<string> warn;
    private readonly string folder;
    private string FilePath => Path.Combine(folder, "chronicle.json");
    private string Archive => Path.Combine(folder, "archive");
    private Dictionary<string, StoryDateRecord>? records;
    private bool readOnly;

    internal StoryChronicleStore(string root, SaveProfileKey profile, Action<string> warn)
        : this(root, profile, warn, PhysicalStorageFileSystem.Instance) { }

    internal StoryChronicleStore(string root, SaveProfileKey profile, Action<string> warn, IStorageFileSystem fs)
    {
        folder = Path.Combine(root, profile.FarmUniqueId.ToString("X16", CultureInfo.InvariantCulture) + "-"
            + profile.PlayerUniqueId.ToString("X16", CultureInfo.InvariantCulture));
        this.warn = warn;
        this.fs = fs;
    }

    internal StoryDateRecord? TryGet(string? eventId) => eventId is null ? null : Load().GetValueOrDefault(eventId.Trim());
    internal IReadOnlyDictionary<string, StoryDateRecord> All() => new System.Collections.ObjectModel.ReadOnlyDictionary<string, StoryDateRecord>(Load());

    internal bool RecordIfAbsent(string eventId, int year, string? season, int dayOfMonth)
        => TryRecordIfAbsent(eventId, year, season, dayOfMonth) == StoryChronicleRecordStatus.Recorded;

    internal StoryChronicleRecordStatus TryRecordIfAbsent(string eventId, int year, string? season, int dayOfMonth)
    {
        string? normalized = WeddingDateRecord.NormalizeSeason(season);
        if (string.IsNullOrWhiteSpace(eventId) || normalized is null || year < 1 || dayOfMonth < 1)
            return StoryChronicleRecordStatus.InvalidInput;
        var current = Load();
        string id = eventId.Trim();
        if (current.ContainsKey(id)) return StoryChronicleRecordStatus.AlreadyRecorded;
        if (readOnly) return StoryChronicleRecordStatus.ReadOnly;
        int last = current.Count == 0 ? 0 : current.Values.Max(d => d.Order);
        if (last == int.MaxValue) { warn("Chronicle order limit reached."); return StoryChronicleRecordStatus.ReadOnly; }
        var next = new Dictionary<string, StoryDateRecord>(current, StringComparer.Ordinal)
            { [id] = new(year, normalized, dayOfMonth, last + 1) };
        string pending = Path.Combine(folder, Guid.NewGuid().ToString("N") + ".pending");
        try
        {
            fs.CreateDirectory(folder);
            fs.WriteNewFlushed(pending, JsonSerializer.SerializeToUtf8Bytes(new Document(1,
                next.Select(p => new Entry(p.Key, p.Value)).ToList())));
            if (fs.FileExists(FilePath))
            {
                fs.CreateDirectory(Archive);
                fs.ReplaceFile(pending, FilePath, Path.Combine(Archive, $"chronicle-{DateTime.UtcNow:yyyyMMddHHmmssfffffff}-{Guid.NewGuid():N}.json"));
            }
            else fs.MoveFile(pending, FilePath);
            records = next;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            warn("Could not save chronicle: " + ex.Message);
            try { if (fs.FileExists(pending)) fs.DeleteFile(pending); }
            catch (Exception cleanup) when (cleanup is IOException or UnauthorizedAccessException) { warn(cleanup.Message); }
            return StoryChronicleRecordStatus.Failed;
        }
        try { foreach (string old in Backups().Skip(MaxBackups)) fs.DeleteFile(old); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { warn(ex.Message); }
        return StoryChronicleRecordStatus.Recorded;
    }

    private IEnumerable<string> Backups() => fs.EnumerateFiles(Archive, "chronicle-*.json")
        .OrderByDescending(fs.GetLastWriteTimeUtc).ThenByDescending(Path.GetFileName, StringComparer.Ordinal);

    private Dictionary<string, StoryDateRecord> Load()
    {
        if (records is not null) return records;
        records = new(StringComparer.Ordinal);
        try
        {
            if (!fs.FileExists(FilePath)) return records;
            try { return records = Read(FilePath); }
            catch (Exception ex) when (ex is InvalidDataException or JsonException or IOException or UnauthorizedAccessException)
            {
                warn("Unreadable chronicle: " + ex.Message);
                foreach (string backup in Backups())
                {
                    try { return records = Read(backup); }
                    catch (Exception bad) when (bad is InvalidDataException or JsonException or IOException or UnauthorizedAccessException or NotSupportedException) { }
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException) { warn(ex.Message); }
        readOnly = true;
        warn("Chronicle is read-only.");
        return records;
    }

    private Dictionary<string, StoryDateRecord> Read(string path)
    {
        if (fs.GetFileLength(path) > 4 * 1024 * 1024) throw new InvalidDataException("Chronicle is too large.");
        using JsonDocument json = JsonDocument.Parse(fs.ReadAllBytes(path));
        var root = json.RootElement;
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("Version", out var version)
            || version.ValueKind != JsonValueKind.Number || !version.TryGetInt32(out int number))
            throw new InvalidDataException("Missing chronicle version.");
        if (number != 1) throw new NotSupportedException($"Unsupported chronicle version {number}.");
        Document doc = root.Deserialize<Document>()!;
        if (doc.Records is null) throw new InvalidDataException("Missing chronicle records.");
        Dictionary<string, StoryDateRecord> result = new(StringComparer.Ordinal);
        foreach (var item in doc.Records)
        {
            if (string.IsNullOrWhiteSpace(item?.EventId) || item.Date is not { IsValid: true, Order: >= 0 } date
                || !result.TryAdd(item.EventId.Trim(), date with { Season = WeddingDateRecord.NormalizeSeason(date.Season)! }))
                throw new InvalidDataException("Invalid chronicle record.");
        }
        return result;
    }
}

internal static class StoryChronicleTimeline
{
    internal sealed record Memory(EventIdentity Identity, StoryDateRecord? Date, bool IsWedding);
    internal static IEnumerable<Memory> Build(IEnumerable<EventIdentity> visibleStories, IReadOnlySet<string> seen,
        IEnumerable<(EventIdentity Identity, WeddingDateRecord? Date)> weddings, Func<string, StoryDateRecord?> dateFor)
        => visibleStories.Where(id => seen.Contains(id.EventId)).Select(id => new Memory(id, dateFor(id.EventId), false))
            .Concat(weddings.Select(w => new Memory(w.Identity, w.Date is { } d ? new(d.Year, d.Season, d.DayOfMonth) : null, true)))
            .OrderBy(m => m.Date is not null).ThenBy(m => m.Date?.Year)
            .ThenBy(m => StoryDateRecord.SeasonOrder(m.Date?.Season)).ThenBy(m => m.Date?.DayOfMonth)
            .ThenByDescending(m => m.IsWedding).ThenBy(m => m.Date?.Order)
            .ThenBy(m => m.Identity.EventId, StringComparer.Ordinal).ThenBy(m => m.Identity.AssetName, StringComparer.OrdinalIgnoreCase);
}
