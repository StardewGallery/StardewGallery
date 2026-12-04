namespace StardewGallery;

internal sealed record StorySearchRow(GalleryEvent? Event, string Location, string Characters)
{
    internal PrerequisiteEvent? Prerequisite { get; init; }
    internal EventIdentity Identity => Event?.Resolved.Identity ?? Prerequisite!.Identity;
    internal string EventId => Event?.EventId ?? Prerequisite!.EventId;
    internal string? BgmCue { get; init; }
    internal string BgmTitle { get; init; } = "";
    internal string Title { get; init; } = "";
    internal string DisplayTitle { get; init; } = "";
    internal EncounterClue Clue { get; init; }
    internal StoryQuerySource Source { get; init; } = StoryQuerySource.Unknown;
    internal string SourceLabel { get; init; } = "";
    internal IReadOnlyList<string> Npcs { get; init; } = [];
    internal string LocationKey { get; init; } = "";
}

internal sealed class StorySearchIndex
{
    private readonly IReadOnlyList<StorySearchRow> rows;
    private readonly IReadOnlySet<string> completed;
    private readonly PinyinTable? pinyin;
    internal IReadOnlyList<StorySearchRow> Rows => rows;

    /// <param name="pinyin">With a table, Latin letters also find Chinese titles, locations and characters by pinyin.</param>
    internal StorySearchIndex(GalleryCatalog catalog, Func<GalleryEvent, string> locationName, Func<string, string> characterName,
        Func<EventIdentity, string?>? names = null, IReadOnlySet<string>? completed = null,
        Func<GalleryEvent?, string, string?>? characterKey = null, Func<GalleryEvent, string>? locationKey = null,
        Func<string, string>? sourceText = null, PinyinTable? pinyin = null,
        Func<GalleryEvent, string>? defaultStoryTitle = null,
        Func<GalleryEvent, EncounterClue>? clueFor = null,
        bool includeControllerEvents = false, Func<GalleryEvent, string?>? bgmCueFor = null,
        Func<string, string>? bgmTitleFor = null, Func<GalleryEvent, bool>? isUnlocked = null)
    {
        this.completed = completed ?? new HashSet<string>();
        this.pinyin = pinyin;
        string? CanonicalNpc(GalleryEvent? entry, string id) => characterKey is null ? id : characterKey(entry, id);
        string[] Npcs(GalleryEvent? entry, IEnumerable<string> ids) => ids.Select(id => CanonicalNpc(entry, id))
            .Where(id => id is not null).Cast<string>().Distinct(StringComparer.Ordinal).ToArray();
        HashSet<string> duplicateVolumeNames = catalog.EventVolumes.Values.Concat(catalog.RuleVolumes.Values)
            .Where(v => !v.IsVanilla)
            .DistinctBy(v => v.Key, StringComparer.OrdinalIgnoreCase)
            .GroupBy(v => v.DisplayName, StringComparer.OrdinalIgnoreCase)
            .Where(g => g.Count() > 1)
            .Select(g => g.Key)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var projected = catalog.SearchableEntries(includeControllerEvents).DistinctBy(entry => entry.Resolved.Identity)
            .Select(entry =>
            {
                string? customOrNamed = names?.Invoke(entry.Resolved.Identity);
                bool hasCustomTitle = !string.IsNullOrWhiteSpace(customOrNamed) && customOrNamed != entry.EventId;
                string rawTitle = customOrNamed ?? entry.EventId;
                string displayTitle = hasCustomTitle
                    ? customOrNamed!
                    : defaultStoryTitle?.Invoke(entry) ?? rawTitle;
                string? cue = isUnlocked?.Invoke(entry) == true ? GalleryJukeboxRules.NormalizeFilterCue(bgmCueFor?.Invoke(entry)) : null;
                return new StorySearchRow(entry, locationName(entry), string.Join(", ", Npcs(entry, entry.RelatedNpcNames).Select(characterName)))
                {
                    BgmCue = cue,
                    BgmTitle = cue is null ? "" : bgmTitleFor?.Invoke(cue) ?? cue,
                    Title = rawTitle,
                    DisplayTitle = displayTitle,
                    Clue = clueFor?.Invoke(entry) ?? EncounterClue.None,
                    Npcs = Npcs(entry, entry.RelatedNpcNames),
                    LocationKey = locationKey?.Invoke(entry) ?? entry.AssetName
                };
            })
            .Concat(catalog.Prerequisites.Select(entry =>
            {
                IReadOnlyList<string> npcs = Npcs(null, entry.RelatedNpcNames);
                string prereqTitle = names?.Invoke(entry.Identity) ?? entry.EventId;
                return new StorySearchRow(null, "-", string.Join(", ", npcs.Select(characterName)))
                {
                    Prerequisite = entry,
                    Npcs = npcs,
                    Title = prereqTitle,
                    DisplayTitle = prereqTitle
                };
            }))
            .OrderBy(row => row.EventId, StringComparer.Ordinal).ThenBy(row => row.Identity.AssetName, StringComparer.OrdinalIgnoreCase).ToArray();
        var locationGroups = projected.Where(row => row.Event is not null && !GalleryNameText.IsMissing(row.Location) && row.Location != "-")
            .GroupBy(row => row.Location.Trim(), StringComparer.CurrentCulture)
            .ToDictionary(group => group.Key, group => group.Select(row => row.LocationKey).OrderBy(key => key, StringComparer.OrdinalIgnoreCase).First(), StringComparer.CurrentCulture);
        rows = projected.Select(row =>
        {
            StoryQuerySource source;
            if (row.Prerequisite is { } prerequisite)
                source = PrerequisiteSource(prerequisite, catalog.RuleOrigins, catalog.RuleVolumes, duplicateVolumeNames);
            else if (catalog.EventVolumes.TryGetValue(row.Identity, out ShelfVolume? volume))
                source = StoryQuerySource.FromVolume(volume, duplicateVolumeNames.Contains(volume.DisplayName));
            else
            {
                catalog.Origins.TryGetValue(row.Identity, out EventOriginMatch? origin);
                source = StoryQuerySource.From(origin);
            }
            return row with { Source = source, SourceLabel = source.Label(sourceText) };
        }).Select(row => row.Event is not null && locationGroups.TryGetValue(row.Location.Trim(), out string? groupKey)
            ? row with { LocationKey = groupKey } : row).ToArray();
    }

    /// <summary>
    /// A prerequisite's source follows the Data/TriggerActions rules that set or remove it. All rules must agree on
    /// one confirmed provider; any unresolved rule keeps it unknown, and conflicting confirmed providers are ambiguous.
    /// Without rules (internal event flows only) the source is unknown rather than guessed from related stories.
    /// </summary>
    internal static StoryQuerySource PrerequisiteSource(PrerequisiteEvent prerequisite, IReadOnlyDictionary<string, EventOriginMatch> ruleOrigins)
        => PrerequisiteSource(prerequisite, ruleOrigins, null, null);

    internal static StoryQuerySource PrerequisiteSource(
        PrerequisiteEvent prerequisite,
        IReadOnlyDictionary<string, EventOriginMatch> ruleOrigins,
        IReadOnlyDictionary<string, ShelfVolume>? ruleVolumes,
        IReadOnlySet<string>? duplicateVolumeNames)
    {
        StoryQuerySource[] sources = prerequisite.Sources.Select(source => source.RuleId).Distinct(StringComparer.Ordinal)
            .Select(id => ruleVolumes is not null && ruleVolumes.TryGetValue(id, out ShelfVolume? volume)
                ? StoryQuerySource.FromVolume(volume, duplicateVolumeNames?.Contains(volume.DisplayName) == true)
                : StoryQuerySource.From(ruleOrigins.GetValueOrDefault(id))).ToArray();
        if (sources.Length == 0 || sources.Any(source => source.Key == StoryQuerySource.UnknownKey)) return StoryQuerySource.Unknown;
        if (sources.Any(source => source.Key == StoryQuerySource.AmbiguousKey)
            || sources.Select(source => source.Key).Distinct(StringComparer.OrdinalIgnoreCase).Count() > 1)
            return StoryQuerySource.From(new EventOriginMatch(null, [], EventOriginMatchStatus.Ambiguous));
        return sources[0];
    }

    internal IReadOnlyList<StorySearchRow> Search(string text, StoryKind? kind = null, string? location = null)
        => Search(text, new QueryFilter { Kind = kind switch { StoryKind.Heart => QueryKind.Heart, StoryKind.Ordinary => QueryKind.Ordinary,
            _ => QueryKind.All } }).Where(row => location is null || string.Equals(row.Event?.AssetName, location, StringComparison.OrdinalIgnoreCase)).ToArray();

    internal IReadOnlyList<StorySearchRow> Search(string text, QueryFilter filter)
    {
        string query = text.Trim();
        string? spelling = pinyin is null ? null : PinyinTable.Spelling(query);
        return rows.Where(row => (filter.Kind switch
            {
                QueryKind.Heart => row.Event is { Kind: StoryKind.Heart, IsControllerEvent: false },
                QueryKind.Ordinary => row.Event is { Kind: StoryKind.Ordinary, IsControllerEvent: false },
                QueryKind.Prerequisite => row.Prerequisite is not null,
                QueryKind.Controller => row.Event is { IsControllerEvent: true },
                _ => true
            })
            && (filter.Bgm is null || GalleryJukeboxRules.SameCue(row.BgmCue, filter.Bgm))
            && (filter.Location is null || string.Equals(row.LocationKey, filter.Location, StringComparison.OrdinalIgnoreCase))
            && (filter.Npc is null || row.Npcs.Contains(filter.Npc, StringComparer.Ordinal))
            && (filter.Source is null || string.Equals(row.Source.Key, filter.Source, StringComparison.OrdinalIgnoreCase))
            && (filter.Completion == QueryCompletion.Any || completed.Contains(row.EventId) == (filter.Completion == QueryCompletion.Complete))
            && (!filter.EncounterOnly || row.Clue is EncounterClue.AvailableToday or EncounterClue.ReadyForTiming)
            && (query.Length == 0 || row.EventId.Contains(query, StringComparison.OrdinalIgnoreCase)
                || row.BgmTitle.Contains(query, StringComparison.CurrentCultureIgnoreCase)
                || row.Title.Contains(query, StringComparison.CurrentCultureIgnoreCase)
                || row.DisplayTitle.Contains(query, StringComparison.CurrentCultureIgnoreCase)
                || row.Identity.AssetName.Contains(query, StringComparison.OrdinalIgnoreCase)
                || row.Location.Contains(query, StringComparison.CurrentCultureIgnoreCase)
                || row.Characters.Contains(query, StringComparison.CurrentCultureIgnoreCase)
                || row.SourceLabel.Contains(query, StringComparison.CurrentCultureIgnoreCase)
                || row.Source.ModId?.Contains(query, StringComparison.OrdinalIgnoreCase) == true
                || row.Npcs.Any(name => name.Contains(query, StringComparison.OrdinalIgnoreCase))
                || spelling is not null && (pinyin!.Matches(row.Title, spelling)
                    || pinyin.Matches(row.BgmTitle, spelling)
                    || pinyin.Matches(row.DisplayTitle, spelling)
                    || pinyin.Matches(row.Location, spelling)
                    || pinyin.Matches(row.Characters, spelling))))
            .OrderByDescending(row => query.Length > 0 && (row.EventId == query
                || row.Title.Equals(query, StringComparison.CurrentCultureIgnoreCase)
                || row.DisplayTitle.Equals(query, StringComparison.CurrentCultureIgnoreCase))).ToArray();
    }
}
