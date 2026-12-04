using System.Buffers.Binary;

namespace StardewGallery;

public sealed class CustomBackdropManifestEntry
{
    public string DisplayName { get; set; } = "";
    public string Season { get; set; } = "";
    public string DayAsset { get; set; } = "";
    public string DuskAsset { get; set; } = "";
    public string NightAsset { get; set; } = "";
    public string[] PreferredVillagers { get; set; } = [];
}

internal sealed class CustomBackdropCatalog
{
    internal const string Manifest = "Mods/Ayulog.StardewGallery/BackdropsManifest";
    internal static bool ValidSize(int w, int h) => (w, h) is (96, 68) or (192, 136) or (384, 272);

    internal static bool ValidHeader(Stream stream)
    {
        using var reader = new BinaryReader(stream, System.Text.Encoding.UTF8, true);
        byte[] header = reader.ReadBytes(29);
        return header.Length == 29 && header.AsSpan(0, 16).SequenceEqual(new byte[] {137,80,78,71,13,10,26,10,0,0,0,13,73,72,68,82})
            && ValidSize(BinaryPrimitives.ReadInt32BigEndian(header.AsSpan(16)), BinaryPrimitives.ReadInt32BigEndian(header.AsSpan(20)))
            && header[28] == 0;
    }

    internal static Dictionary<string, CustomBackdropManifestEntry> Build(string root, string season,
        IReadOnlyDictionary<string, CustomBackdropManifestEntry> manifest, Action<string> warn)
    {
        var groups = new Dictionary<string, CustomBackdropManifestEntry>(StringComparer.OrdinalIgnoreCase);
        foreach (var (key, entry) in manifest)
            if (!string.IsNullOrWhiteSpace(key) && entry != null && season.Equals(entry.Season?.Trim(), StringComparison.OrdinalIgnoreCase)
                && new[] { entry.DayAsset, entry.DuskAsset, entry.NightAsset }.Any(s => !string.IsNullOrWhiteSpace(s)))
                groups["cp:" + key] = entry;

        string folder = Path.Combine(root, season);
        try
        {
            if (!Directory.Exists(folder)) return groups;
            foreach (string path in Directory.GetFiles(folder).OrderBy(p => p, StringComparer.Ordinal))
            {
                if (!Path.GetExtension(path).Equals(".png", StringComparison.OrdinalIgnoreCase)) continue;
                try
                {
                    using var stream = File.OpenRead(path);
                    if (!ValidHeader(stream)) throw new InvalidDataException("Unsupported PNG header.");
                }
                catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException)
                {
                    warn($"Skipping {Path.GetFileName(path)}: {error.Message}");
                    continue;
                }
                string stem = Path.GetFileNameWithoutExtension(path);
                string? suffix = new[] { "Day", "Dusk", "Night" }.FirstOrDefault(p => stem.EndsWith("-" + p, StringComparison.OrdinalIgnoreCase));
                if (suffix != null) stem = stem[..^(suffix.Length + 1)];
                if (string.IsNullOrWhiteSpace(stem)) continue;
                string id = "local:" + stem;
                if (!groups.TryGetValue(id, out var entry))
                    groups[id] = entry = new() { DisplayName = stem, Season = season };
                if (suffix == "Night") entry.NightAsset = path;
                else if (suffix == "Dusk") entry.DuskAsset = path;
                else if (suffix == "Day" || entry.DayAsset.Length == 0) entry.DayAsset = path;
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { warn(error.Message); }
        return groups;
    }
}
