namespace StardewGallery;

internal enum QueryKind { All, Heart, Ordinary, Prerequisite, Controller }
internal enum QueryCompletion { Any, Complete, Incomplete }

internal sealed record QueryFilter
{
    internal QueryKind Kind { get; init; }
    internal string? Bgm { get; init; }
    internal string? Npc { get; init; }
    internal string? Location { get; init; }
    internal string? Source { get; init; }
    internal QueryCompletion Completion { get; init; }
    internal bool EncounterOnly { get; init; }
}

/// <summary>A confirmed original provider, or an explicit unresolved category; candidate mods are never treated as confirmed.</summary>
internal sealed record StoryQuerySource(string Key, string Name, string? ModId = null, bool ShowModIdInLabel = true)
{
    internal const string GameKey = "game", UnknownKey = "unknown", AmbiguousKey = "ambiguous";
    internal static StoryQuerySource Unknown { get; } = new(UnknownKey, "Unknown");
    internal static string ModKey(string id) => "mod:" + id;

    internal static StoryQuerySource From(EventOriginMatch? origin)
    {
        if (origin?.Status == EventOriginMatchStatus.Ambiguous)
            return new(AmbiguousKey, "Multiple possible sources");
        if (origin is not { Status: EventOriginMatchStatus.Identified, Provider: { } provider }) return Unknown;
        return provider.IsGameBase ? new(GameKey, provider.Name)
            : new(ModKey(provider.UniqueId), string.IsNullOrWhiteSpace(provider.Name) ? provider.UniqueId : provider.Name, provider.UniqueId);
    }

    internal static StoryQuerySource FromVolume(ShelfVolume volume, bool disambiguate = false)
    {
        if (volume.IsVanilla)
            return new(GameKey, volume.DisplayName);
        string? modId = volume.Key.StartsWith("mod:", StringComparison.OrdinalIgnoreCase) ? volume.Key[4..] : null;
        return new(volume.Key, volume.DisplayName, modId, disambiguate);
    }

    internal string Label(Func<string, string>? translate = null)
        => ModId is not null
            ? (ShowModIdInLabel ? $"{Name} ({ModId})" : Name)
            : translate?.Invoke(Key switch
            {
                GameKey => "source.game",
                AmbiguousKey => "source.origin-ambiguous",
                _ => "source.unknown"
            }) ?? Name;
}
