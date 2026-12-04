namespace StardewGallery;

internal static class ReplayBackupRetention
{
    internal const int MaxStale = 2;

    internal static IReadOnlyList<string> Retain(IEnumerable<string>? names)
        => names is null ? [] : Sorted(names).Take(MaxStale).ToArray();

    internal static IReadOnlyList<string> Discard(IEnumerable<string>? names)
        => names is null ? [] : Sorted(names).Skip(MaxStale).ToArray();

    private static IEnumerable<string> Sorted(IEnumerable<string> names)
        => names.Where(name => !string.IsNullOrWhiteSpace(name))
            .Distinct(StringComparer.Ordinal)
            .OrderByDescending(name => name, StringComparer.Ordinal);
}
