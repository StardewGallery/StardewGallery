using System.Text.Json;

namespace StardewGallery;

/// <summary>A local library shared by saves. It deliberately contains neither the player's choices nor cached dialogue.</summary>
internal sealed class DirectorScriptStore(string directory, Action<string> warn, IStorageFileSystem fs)
{
    internal DirectorScriptStore(string directory, Action<string> warn) : this(directory, warn, PhysicalStorageFileSystem.Instance) { }

    private const string Stem = "director-scripts";
    private sealed record Library(int Version, Guid? Active, DirectorScript[] Scripts);
    private Library library = new(1, null, []);
    private string PathName => Path.Combine(directory, Stem + ".json");
    private string Archive => Path.Combine(directory, "archive");
    internal StorageReadStatus Status { get; private set; }
    internal IReadOnlyList<DirectorScript> Scripts => library.Scripts;
    internal DirectorScript? Active => Scripts.FirstOrDefault(s => s.Id == library.Active) ?? Scripts.FirstOrDefault();

    internal void Refresh()
    {
        var result = StorageDocument.Load(PathName, Read, Backups, warn);
        Status = result.Status;
        if (Status != StorageReadStatus.Unavailable)
            library = result.Value ?? new(1, null, []);
    }

    internal bool Save(DirectorScript draft)
    {
        Refresh();
        if (Status != StorageReadStatus.Writable) return false;
        var saved = draft with { Name = EventNameStore.Clean(draft.Name), UpdatedUtc = DateTimeOffset.UtcNow };
        if (!Valid(saved)) return false;
        return Commit(new(1, saved.Id, [saved, .. Scripts.Where(s => s.Id != saved.Id)]));
    }

    internal bool Delete(Guid id)
    {
        Refresh();
        if (Status != StorageReadStatus.Writable) return false;
        var next = Scripts.Where(s => s.Id != id).ToArray();
        if (next.Length == Scripts.Count) return false;
        return Commit(new(1, library.Active == id ? next.FirstOrDefault()?.Id : library.Active, next));
    }

    internal bool Adopt(EventIdentity current, EventIdentity former)
    {
        if (current == former || !Scripts.Any(s => s.Acts.Any(a => a.Identity == former))) return false;
        Refresh();
        if (Status != StorageReadStatus.Writable || !Scripts.Any(s => s.Acts.Any(a => a.Identity == former))) return false;
        return Commit(library with
        {
            Scripts = Scripts.Select(s => s with
            {
                Acts = s.Acts.Select(a => a.Identity == former
                    ? a with { Asset = current.AssetName, EventId = current.StorageEventId } : a).ToArray()
            }).ToArray()
        });
    }

    private static bool Valid(DirectorScript script) =>
        script != null && script.Id != Guid.Empty && !string.IsNullOrWhiteSpace(script.Name)
        && script.Name == EventNameStore.Clean(script.Name)
        && Enum.IsDefined(script.Order) && Enum.IsDefined(script.Mode) && Enum.IsDefined(script.Fallback)
        && script.Acts != null && script.Acts.All(a => a != null && a.Id != Guid.Empty
            && !string.IsNullOrWhiteSpace(a.Asset) && !string.IsNullOrWhiteSpace(a.EventId)
            && a.Choices != null && a.Choices.All(c => c != null && !string.IsNullOrWhiteSpace(c.Prompt)
                && !string.IsNullOrWhiteSpace(c.Signature) && c.Option >= 0)
            && a.Choices.DistinctBy(c => c.Prompt).Count() == a.Choices.Length)
        && script.Acts.DistinctBy(a => a.Id).Count() == script.Acts.Length;

    private Library Read(string path)
    {
        Library data = StorageDocument.ReadV1<Library>(fs, path);
        if (data.Scripts == null || !data.Scripts.All(Valid) || data.Scripts.DistinctBy(s => s.Id).Count() != data.Scripts.Length)
            throw new InvalidDataException("Invalid director script library.");
        return data;
    }

    private string[] Backups() => fs.EnumerateFiles(Archive, Stem + "-*.json")
        .OrderByDescending(fs.GetLastWriteTimeUtc).ThenByDescending(Path.GetFileName, StringComparer.Ordinal).ToArray();

    private bool Commit(Library next)
    {
        string pending = Path.Combine(directory, $"{Stem}-{Guid.NewGuid():N}.pending");
        try
        {
            fs.CreateDirectory(directory);
            StorageDocument.WriteNew(fs, pending, JsonSerializer.SerializeToUtf8Bytes(next));
            if (fs.FileExists(PathName))
            {
                fs.CreateDirectory(Archive);
                fs.ReplaceFile(pending, PathName, Path.Combine(Archive, $"{Stem}-{DateTime.UtcNow:yyyyMMddHHmmssfffffff}-{Guid.NewGuid():N}.json"));
            }
            else fs.MoveFile(pending, PathName);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
        {
            try { if (fs.FileExists(pending)) fs.DeleteFile(pending); }
            catch (Exception cleanup) when (cleanup is IOException or UnauthorizedAccessException) { }
            warn("Director scripts could not be saved: " + error.Message);
            return false;
        }
        library = next;
        try
        {
            foreach (var old in Backups().Skip(5)) fs.DeleteFile(old);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            warn("Old director script backups could not be removed: " + ex.Message);
        }
        return true;
    }
}
