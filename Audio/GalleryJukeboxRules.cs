namespace StardewGallery;

internal static class GalleryJukeboxRules
{
    internal static bool CanAccessBgm(StoryKind kind, bool seen, bool unlockAll, bool parallelBranchUnlocked, string? cueId)
        => !string.IsNullOrWhiteSpace(cueId) && ReplayAccessPolicy.IsUnlockedForViewing(kind, seen, unlockAll, parallelBranchUnlocked);

    internal static string? NormalizeFilterCue(string? cue) => string.IsNullOrWhiteSpace(cue) ? null : cue.Trim();

    internal static bool SameCue(string? a, string? b)
        => NormalizeFilterCue(a) is { } cue && string.Equals(cue, NormalizeFilterCue(b), StringComparison.OrdinalIgnoreCase);
}
