using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Characters;
using StardewValley.GameData.Characters;

namespace StardewGallery;

internal sealed class GalleryCatalogCache(IMonitor monitor, Func<bool> debugDiagnostics,
    Func<EventIdentity, EventOriginMatch> originFor)
{
    internal Func<string, EventOriginMatch>? CharacterOriginFor { get; init; }
    internal Func<ModProvenanceService?>? ProvenanceFor { get; init; }

    private sealed record IdentityConflict(string Location, string EventId, string SelectedKey, IReadOnlyList<string> CandidateKeys);

    /// <summary>Everything the final catalog is built from that can change without an asset invalidation.</summary>
    private sealed record CatalogInputs(IReadOnlyList<ResolvedEvent> Events, IReadOnlyList<GalleryCharacter> Characters, string? Spouse)
    {
        internal bool Matches(CatalogInputs other) => Spouse == other.Spouse
            && Events.SequenceEqual(other.Events, ReferenceEqualityComparer.Instance) && Characters.SequenceEqual(other.Characters);
    }

    private readonly IEventAssetSourceCatalog eventAssets = new EventAssetCatalog();
    private readonly ResolvedEventReader eventReader = new(
        (key, script) => GameLocation.IsValidLocationEvent(key, script),
        raw => Event.ParseCommands(raw),
        command => ArgUtility.SplitBySpaceQuoteAware(command),
        translationKey => SafeTranslationLoader.TryLoad(Game1.content, translationKey)
    );
    private readonly GalleryCatalogBuilder galleryBuilder = new(
        key => Event.SplitPreconditions(key),
        raw => Event.ParseCommands(raw),
        command => ArgUtility.SplitBySpaceQuoteAware(command),
        positions => ArgUtility.SplitBySpace(positions),
        () => Game1.player.spouse,
        translationKey => SafeTranslationLoader.TryLoad(Game1.content, translationKey)
    );
    private ResolvedEventCandidateCache? eventCandidates;
    private bool? candidatesForUpgradedTrailer;
    private (CatalogInputs Inputs, GalleryCatalog Catalog)? latest;

    private int dirtyVersion;
    private readonly Dictionary<string, bool> socialAssetCache = new(StringComparer.Ordinal);
    private readonly record struct LiveState(int Version, bool Upgraded, Farmer Player, Event? Event, int Friends, ulong Checksum);
    private LiveState? verifiedState;
    internal GalleryCatalog? Current => candidatesForUpgradedTrailer == EventAssetCatalog.PamHouseUpgraded ? latest?.Catalog : null;

    private LiveState ReadLiveState(bool upgraded)
    {
        ulong sum = 0;
        int count = 0;
        foreach (var pair in Game1.player.friendshipData.Pairs)
        {
            // Sum independent per-name hashes so dictionary iteration order is irrelevant.
            ulong hash = 14695981039346656037UL;
            foreach (char c in pair.Key)
                hash = unchecked((hash ^ c) * 1099511628211UL);
            hash = unchecked((hash ^ (uint)pair.Value.Points) * 1099511628211UL);
            hash = unchecked((hash ^ (uint)pair.Value.Status) * 1099511628211UL);
            // Mix each row before summing so swapping two villagers' points changes the result.
            hash = unchecked((hash ^ (hash >> 33)) * 0xff51afd7ed558ccdUL);
            sum = unchecked(sum + (hash ^ (hash >> 33)));
            count++;
        }
        return new(dirtyVersion, upgraded, Game1.player, Game1.currentLocation?.currentEvent, count, sum);
    }

    internal void Invalidate()
    {
        eventCandidates?.Invalidate();
        dirtyVersion++;
        socialAssetCache.Clear();
        verifiedState = null;
        latest = null;
    }

    /// <summary>
    /// Resolves a natural-play <see cref="Event"/> to its capturable story identity without triggering full catalog
    /// scans, content-pack disk walks, or scan summary logging. Reuses <c>latest</c> when already built (ignoring
    /// live friendship/spouse fluctuations that never change <see cref="StoryKind.Internal"/> vs story identity).
    /// </summary>
    internal EventIdentity? ResolveCapturableStoryIdentity(
        string? fromAssetName,
        string? currentLocationName,
        string? eventId)
    {
        bool upgraded = EventAssetCatalog.PamHouseUpgraded;
        if (latest is { } cached && candidatesForUpgradedTrailer == upgraded)
            return AutoMementoRules.ResolveLiveStoryIdentity(cached.Catalog, fromAssetName, currentLocationName, eventId);

        return AutoMementoRules.ResolveSingleAssetStoryIdentity(
            fromAssetName,
            currentLocationName,
            eventId,
            upgraded,
            LoadSingleEventAsset,
            (key, script) => GameLocation.IsValidLocationEvent(key, script),
            resolved => galleryBuilder.IsInternalFlow(resolved) || galleryBuilder.IsControllerEvent(resolved),
            raw => Event.ParseCommands(raw),
            command => ArgUtility.SplitBySpaceQuoteAware(command),
            translationKey => SafeTranslationLoader.TryLoad(Game1.content, translationKey));
    }

    private static IReadOnlyDictionary<string, string>? LoadSingleEventAsset(string assetName)
    {
        if (string.IsNullOrWhiteSpace(assetName))
            return null;
        try
        {
            if (Game1.content is not null && Game1.content.DoesAssetExist<Dictionary<string, string>>(assetName))
                return Game1.content.Load<Dictionary<string, string>>(assetName);
        }
        catch (Exception) { /* Try the current location below. */ }
        try
        {
            if (Game1.currentLocation is { } currentLoc
                && currentLoc.TryGetLocationEvents(out string locAsset, out Dictionary<string, string> locEvents)
                && locAsset.Replace('\\', '/').Equals(assetName.Replace('\\', '/'), StringComparison.OrdinalIgnoreCase))
            {
                return locEvents;
            }
        }
        catch (Exception) { /* Both sources are unavailable. */ }
        return null;
    }

    internal GalleryCatalog Get()
    {
        // Merged trailer events move from Trailer to Trailer_Big when Pam's house is upgraded.
        if (candidatesForUpgradedTrailer != EventAssetCatalog.PamHouseUpgraded)
        {
            eventCandidates?.Invalidate();
            candidatesForUpgradedTrailer = EventAssetCatalog.PamHouseUpgraded;
        }
        ResolvedEventIndex index = (eventCandidates ??= new(
            () => ResolvedEventIndex.ReadCurrentCandidates(eventAssets, eventReader))).GetCurrent();
        // GetCurrent reselects live variants and returns a fresh list even when all selections are identical.
        IReadOnlyList<ResolvedEvent> eventsNow = index.CurrentEvents;
        if (latest is { } previous && previous.Inputs.Events.SequenceEqual(eventsNow, ReferenceEqualityComparer.Instance))
            eventsNow = previous.Inputs.Events;
        LiveState state = ReadLiveState(candidatesForUpgradedTrailer.Value);
        if (latest is { } hit && verifiedState == state && hit.Inputs.Spouse == Game1.player.spouse
            && ReferenceEquals(hit.Inputs.Events, eventsNow))
            return hit.Catalog;
        IReadOnlyList<GalleryCharacter> characters = ScanCharacters();
        CatalogInputs inputs = new(eventsNow, characters, Game1.player.spouse);
        // Variant selection and characters follow the live game, so compare them; asset changes call Invalidate.
        if (latest is { } cached && cached.Inputs.Matches(inputs))
        {
            latest = (inputs, cached.Catalog);
            verifiedState = state;
            return cached.Catalog;
        }
        GalleryCatalogBuildResult build = galleryBuilder.Build(characters, index.CurrentEvents);
        // Origins are display/query metadata only; they never change classification, unlocks or replay.
        GalleryCatalog built = build.Catalog with
        {
            Origins = build.Catalog.AllEntries.Select(entry => entry.Resolved.Identity).Distinct()
                .ToDictionary(identity => identity, originFor)
        };
        IReadOnlyList<GalleryEvent> events = built.AllEntries.ToArray();
        GalleryCatalog catalog = built with { Prerequisites = PrerequisiteAssetReader.Read(built, monitor) };
        // Rule providers come from the same static index; like event origins they never affect permissions.
        catalog = catalog with
        {
            RuleOrigins = catalog.Prerequisites.SelectMany(entry => entry.Sources).Select(source => source.RuleId)
                .Distinct(StringComparer.OrdinalIgnoreCase).ToDictionary(id => id,
                    id => originFor(new EventIdentity(EventDefinitionIndex.TriggerActionAsset, id)), StringComparer.OrdinalIgnoreCase)
        };
        if (ProvenanceFor?.Invoke() is { } provenance)
        {
            HashSet<string> charSet = characters.Select(c => c.Name).ToHashSet(StringComparer.Ordinal);
            Dictionary<string, EventOriginMatch> charOrigins = new(StringComparer.Ordinal);
            EventOriginMatch LookupCharacterOrigin(string npc)
            {
                if (!charOrigins.TryGetValue(npc, out EventOriginMatch? found))
                    charOrigins[npc] = found = CharacterOriginFor?.Invoke(npc) ?? EventOriginMatch.Unknown;
                return found;
            }
            string? CanonicalNpcName(string raw)
            {
                string trimmed = raw.TrimEnd('?', '·');
                return trimmed switch
                {
                    "ClaireJoja" or "ClaireTheater" => "Claire",
                    "Marlon" when charSet.Contains("MarlonFay") => "MarlonFay",
                    "Gunther" when charSet.Contains("GuntherSilvian") => "GuntherSilvian",
                    "Morris" when charSet.Contains("MorrisTod") => "MorrisTod",
                    _ => trimmed
                };
            }

            Dictionary<EventIdentity, ShelfVolume> eventVolumes = new();
            foreach (GalleryEvent entry in catalog.AllEntries)
            {
                if (provenance.ResolveEventVolume(entry, catalog.Origins.GetValueOrDefault(entry.Resolved.Identity),
                    LookupCharacterOrigin, CanonicalNpcName) is { } vol)
                {
                    eventVolumes[entry.Resolved.Identity] = vol;
                }
            }

            Dictionary<string, ShelfVolume> characterVolumes = new(StringComparer.Ordinal);
            foreach (GalleryCharacter character in catalog.Characters)
            {
                IEnumerable<ShelfVolume?> heartVols = catalog.HeartEventsFor(character.Name)
                    .Select(entry => eventVolumes.GetValueOrDefault(entry.Resolved.Identity));
                if (provenance.ResolveCharacterVolume(character.Name, LookupCharacterOrigin(character.Name), heartVols) is { } vol)
                    characterVolumes[character.Name] = vol;
            }

            Dictionary<string, ShelfVolume> ruleVolumes = new(StringComparer.OrdinalIgnoreCase);
            foreach ((string ruleId, EventOriginMatch ruleOrigin) in catalog.RuleOrigins)
            {
                if (ruleOrigin.Status == EventOriginMatchStatus.Identified && provenance.ResolveRuleVolume(ruleOrigin) is { } vol)
                    ruleVolumes[ruleId] = vol;
            }

            catalog = catalog with
            {
                CharacterVolumes = characterVolumes,
                EventVolumes = eventVolumes,
                RuleVolumes = ruleVolumes
            };
        }
        List<IdentityConflict> conflicts = index.Groups
            .Where(group => group.Candidates.Count > 1)
            .Select(group => new IdentityConflict(
                group.Current.LocationName,
                group.Current.EventId,
                group.Current.RawEventKey,
                group.Candidates.Select(candidate => candidate.RawEventKey).ToList()
            ))
            .ToList();

        monitor.Log(
            $"画廊扫描完成：角色候选 {characters.Count}，相册角色 {catalog.Characters.Count}，当前事件 {events.Count}，好感剧情 {catalog.Events.Count}，普通剧情 {events.Count(entry => entry.Kind == StoryKind.Ordinary)}，内部流程 {events.Count(entry => entry.Kind == StoryKind.Internal)}，前置事件资料 {catalog.Prerequisites.Count}。",
            LogLevel.Info
        );
        if (debugDiagnostics())
        {
            GalleryDiagnostics.Write("catalog-latest.json", new
            {
                Timestamp = DateTimeOffset.Now,
                Summary = new
                {
                    CharacterCandidates = characters.Count,
                    GalleryCharacters = catalog.Characters.Count,
                    CurrentEvents = events.Count,
                    IncludedEvents = catalog.Events.Count,
                    ExcludedEvents = catalog.ExcludedEvents.Count,
                    HeartEvents = catalog.Events.Count,
                    OrdinaryEvents = events.Count(entry => entry.Kind == StoryKind.Ordinary),
                    InternalEvents = events.Count(entry => entry.Kind == StoryKind.Internal),
                    PrerequisiteEvents = catalog.Prerequisites.Count,
                    IdentityConflicts = conflicts.Count,
                    MissingFragments = events.Count(entry => entry.Fragments.MissingKeys.Count > 0)
                },
                Conflicts = conflicts,
                OmittedCharacters = characters.Where(character => !catalog.Characters.Any(included => included.Name == character.Name)),
                MissingFragments = events.Where(entry => entry.Fragments.MissingKeys.Count > 0).Select(entry => new
                {
                    entry.LocationName,
                    entry.EventId,
                    entry.Fragments.MissingKeys
                }),
                Catalog = catalog
            }, monitor);
            monitor.Log($"详细扫描诊断已写入 {Path.Combine(GalleryDiagnostics.DirectoryPath, "catalog-latest.json")}。", LogLevel.Info);
        }
        verifiedState = state;
        latest = (inputs, catalog);
        return catalog;
    }

    private IReadOnlyList<GalleryCharacter> ScanCharacters()
    {
        Dictionary<string, NPC> found = new(StringComparer.Ordinal);
        HashSet<string> nonSocial = new(StringComparer.Ordinal);

        Utility.ForEachCharacter(npc =>
        {
            if (npc is Child)
            {
                found.TryAdd(npc.Name + "$$child", npc);
            }
            else if (npc.IsVillager)
            {
                if (!npc.CanSocialize)
                    nonSocial.Add(npc.Name);
                else if (!found.TryAdd(npc.Name, npc) && found[npc.Name] != npc)
                    monitor.Log($"发现重名社交角色 {npc.Name}；与原版社交页一致，仅保留第一个。", LogLevel.Warn);
            }
            return true;
        });

        Event? currentEvent = Game1.currentLocation?.currentEvent;
        if (currentEvent is not null)
        {
            foreach (NPC actor in currentEvent.actors)
            {
                if (actor.IsVillager && actor.CanSocialize)
                    found[actor.Name] = actor;
            }
        }

        foreach (string name in Game1.player.friendshipData.Keys)
        {
            if (nonSocial.Contains(name) || found.ContainsKey(name) || !HasSocialAssets(name))
                continue;

            found[name] = null!;
        }

        List<GalleryCharacter> result = [];
        foreach ((string key, NPC? npc) in found)
        {
            string name = npc is Child ? npc.Name : key;
            bool hasFriendship = Game1.player.friendshipData.TryGetValue(name, out Friendship? friendship);

            if (npc is Child)
            {
                result.Add(new GalleryCharacter(name, npc.displayName, true, friendship?.Points ?? 0));
                continue;
            }

            if (!NPC.TryGetData(name, out CharacterData? data))
                continue;

            string displayName = npc?.displayName ?? NPC.GetDisplayName(name);
            switch (data.SocialTab)
            {
                case SocialTabBehavior.HiddenUntilMet when !hasFriendship:
                case SocialTabBehavior.HiddenAlways:
                    continue;
                case SocialTabBehavior.UnknownUntilMet when !hasFriendship:
                    break;
            }

            result.Add(new GalleryCharacter(name, displayName, hasFriendship || data.SocialTab == SocialTabBehavior.AlwaysShown, friendship?.Points ?? 0));
        }

        return result;
    }

    private bool HasSocialAssets(string name)
    {
        if (!NPC.TryGetData(name, out _) || !NPC.CanSocializePerData(name, Game1.getLocationFromName("Town")))
            return false;

        string textureName = NPC.getTextureNameForCharacter(name);
        if (socialAssetCache.TryGetValue(textureName, out bool exists)) return exists;
        return socialAssetCache[textureName] = Game1.content.DoesAssetExist<Texture2D>($"Characters\\{textureName}")
            && Game1.content.DoesAssetExist<Texture2D>($"Portraits\\{textureName}");
    }
}
