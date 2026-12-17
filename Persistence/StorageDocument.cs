using System.Text.Json;

namespace StardewGallery;

internal enum StorageReadStatus { Writable, ReadOnly, Unavailable }

/// <summary>Reads a bounded document once. Check its version before interpreting any version-specific fields.</summary>
internal static class StorageDocument
{
    private const int MaxBytes = 4 * 1024 * 1024;

    // Never produce a primary file this version could not read on the next launch.
    internal static void WriteNew(IStorageFileSystem fs, string path, byte[] payload)
    {
        if (payload.Length > MaxBytes)
            throw new IOException("The updated document exceeds the supported size.");
        fs.WriteNewFlushed(path, payload);
    }

    internal static T ReadV1<T>(IStorageFileSystem fs, string path, bool allowLegacyPhotoIndex = false) where T : class
    {
        if (fs.GetFileLength(path) > MaxBytes)
        {
            // The size limit alone cannot distinguish a newer document from a damaged one.
            // Only a prefix that rules out a JSON object (e.g. a zero-filled file) permits recovery.
            using var prefix = new StreamReader(fs.OpenRead(path));
            if (prefix.Read() is '{' or ' ' or '\r' or '\n' or '\t')
                throw new NotSupportedException("Document too large to verify its version safely.");
            throw new InvalidDataException("Invalid oversized document.");
        }
        using JsonDocument document = JsonDocument.Parse(fs.ReadAllText(path));
        JsonElement root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
            throw new InvalidDataException("Expected a JSON object.");
        if (root.TryGetProperty("Version", out JsonElement version))
        {
            if (version.ValueKind != JsonValueKind.Number || !version.TryGetInt32(out int number))
                throw new NotSupportedException("Unrecognized document version.");
            if (number != 1)
                throw new NotSupportedException($"Unsupported document version {number}.");
        }
        else if (!allowLegacyPhotoIndex)
            throw new InvalidDataException("Missing document version.");
        return root.Deserialize<T>() ?? throw new InvalidDataException("Empty document.");
    }

    /// <summary>Only confirmed format errors allow fallback. Do not skip an inaccessible file in favor of older data.</summary>
    internal static (T? Value, StorageReadStatus Status) Load<T>(string path, Func<string, T> read,
        Func<IEnumerable<string>> backups, Action<string> warn, Func<T, T>? recover = null) where T : class
    {
        try
        {
            try { return (read(path), StorageReadStatus.Writable); }
            catch (Exception missing) when (missing is FileNotFoundException or DirectoryNotFoundException)
            {
                return (null, StorageReadStatus.Writable);
            }
            catch (Exception damage) when (damage is JsonException or InvalidDataException)
            {
                // Enumerate and sort inside the protected scope, before publishing a writable cache.
                foreach (string backup in backups())
                {
                    T value;
                    try { value = read(backup); }
                    catch (Exception invalid) when (invalid is JsonException or InvalidDataException or NotSupportedException)
                    {
                        continue;
                    }
                    if (recover is not null) value = recover(value);
                    warn($"{Path.GetFileName(path)} was damaged ({damage.Message}); restored the backup {Path.GetFileName(backup)}.");
                    return (value, StorageReadStatus.Writable);
                }
                warn($"{Path.GetFileName(path)} is read-only. No usable backup: {damage.Message}");
                return (null, StorageReadStatus.ReadOnly);
            }
        }
        catch (NotSupportedException future)
        {
            warn($"{Path.GetFileName(path)} is read-only. {future.Message}");
            return (null, StorageReadStatus.ReadOnly);
        }
        catch (Exception unavailable) when (unavailable is IOException or UnauthorizedAccessException)
        {
            warn($"{Path.GetFileName(path)} could not be read. Writes are blocked: {unavailable.Message}");
            return (null, StorageReadStatus.Unavailable);
        }
    }
}
