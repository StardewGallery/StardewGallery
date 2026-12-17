using System.Text.Json;

namespace StardewGallery;

internal sealed class ScenicPinStore
{
    internal const int MaxBackups = 5;

    private sealed record PinRecord(string CharacterName, string VariantId);
    private sealed record Document(int Version, List<PinRecord> Pins);

    private readonly string directory;
    private readonly Action<string> warn;
    private readonly IStorageFileSystem fs;
    private Dictionary<string, string>? pins;
    private bool readOnly;

    internal ScenicPinStore(string directory, Action<string> warn)
        : this(directory, warn, PhysicalStorageFileSystem.Instance) { }

    internal ScenicPinStore(string directory, Action<string> warn, IStorageFileSystem fileSystem)
    {
        this.directory = directory;
        this.warn = warn;
        fs = fileSystem;
    }

    private string FilePath => Path.Combine(directory, "scenic-pins.json");
    private string ArchivePath => Path.Combine(directory, "archive");

    internal int Revision { get; private set; }
    internal bool IsReadOnly { get { Load(); return readOnly; } }

    internal string? Get(string name)
    {
        Load();
        return pins!.GetValueOrDefault(name.Trim());
    }

    internal bool Set(string name, string? variant)
    {
        Load(forWrite: true);
        name = name.Trim();
        if (readOnly || name.Length == 0 || variant is not null && string.IsNullOrWhiteSpace(variant))
            return false;
        var next = new Dictionary<string, string>(pins!, StringComparer.OrdinalIgnoreCase);
        if (variant is null)
            next.Remove(name);
        else
            next[name] = variant.Trim();
        return Write(next);
    }

    private bool Write(Dictionary<string, string> next)
    {
        string pending = Path.Combine(directory, "scenic-pins-" + Guid.NewGuid().ToString("N") + ".pending");
        try
        {
            fs.CreateDirectory(directory);
            var records = next.OrderBy(pair => pair.Key, StringComparer.OrdinalIgnoreCase)
                .Select(pair => new PinRecord(pair.Key, pair.Value)).ToList();
            byte[] payload = JsonSerializer.SerializeToUtf8Bytes(new Document(1, records));
            StorageDocument.WriteNew(fs, pending, payload);

            if (fs.FileExists(FilePath))
            {
                fs.CreateDirectory(ArchivePath);
                string backup = Path.Combine(ArchivePath, $"scenic-pins-{DateTime.UtcNow:yyyyMMddHHmmssfffffff}-{Guid.NewGuid():N}.json");
                fs.ReplaceFile(pending, FilePath, backup);
                TrimBackups();
            }
            else
            {
                fs.MoveFile(pending, FilePath);
            }

            pins = next;
            Revision++;
            return true;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            try { if (fs.FileExists(pending)) fs.DeleteFile(pending); }
            catch (Exception cleanup) when (cleanup is IOException or UnauthorizedAccessException) { }
            warn("Scenic pins could not be saved: " + error.Message);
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
            warn("Old scenic pin backups could not be removed: " + error.Message);
        }
    }

    private IEnumerable<string> Backups()
        => fs.EnumerateFiles(ArchivePath, "scenic-pins-*.json")
            .OrderByDescending(path => fs.GetLastWriteTimeUtc(path))
            .ThenByDescending(Path.GetFileName, StringComparer.Ordinal);

    private void Load(bool forWrite = false)
    {
        if (pins is not null && (!forWrite || readOnly)) return;
        var result = StorageDocument.Load(FilePath, Read, Backups, warn);
        readOnly = result.Status != StorageReadStatus.Writable;
        pins = result.Value ?? new(StringComparer.OrdinalIgnoreCase);
    }

    private Dictionary<string, string> Read(string path)
    {
        Document doc = StorageDocument.ReadV1<Document>(fs, path);
        if (doc.Pins is null)
            throw new InvalidDataException("Scenic pins document has no Pins list.");

        Dictionary<string, string> result = new(StringComparer.OrdinalIgnoreCase);
        foreach (PinRecord record in doc.Pins)
        {
            if (record is null || string.IsNullOrWhiteSpace(record.CharacterName) || string.IsNullOrWhiteSpace(record.VariantId))
                throw new InvalidDataException("Scenic pins document contains an invalid identity.");
            result[record.CharacterName.Trim()] = record.VariantId.Trim();
        }
        return result;
    }
}
