using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;

namespace StardewGallery;

internal sealed class ReplayService(IModHelper helper, IMonitor monitor, ReplayCoordinator coordinator,
    Func<bool> protectionReady, Func<bool> ordinaryEnabled, Func<bool> unlockAll, Func<bool> showWarning,
    Func<GalleryEvent, bool>? parallelBranchUnlocked = null)
{
    internal GalleryCatalogCache? Catalog { private get; init; }
    private bool warningShown;
    private bool confirmationPending;
    private EventIdentity? activeIdentity;
    private (ulong Game, uint Day, bool SaveReady, string? Festival)? today;
    internal bool IsBusy => coordinator.BlocksSaving || confirmationPending;

    internal EventIdentity? ActiveIdentity
    {
        get
        {
            if (!coordinator.IsActive) activeIdentity = null;
            return coordinator.IsDirector ? coordinator.DirectorIdentity : activeIdentity;
        }
    }

    internal ReplayAccess Access(GalleryEvent entry) => Access(entry, null);

    internal ReplayAccess Access(GalleryEvent entry, GalleryCatalog? knownCatalog)
    {
        (bool saveReady, string? festival) = Today();
        bool seen = Game1.player?.eventsSeen.Contains(entry.EventId) == true;
        bool unlocked = unlockAll();
        bool parallelUnlocked = entry.Kind == StoryKind.Heart && !seen && !unlocked
            && (knownCatalog is not null
                ? knownCatalog.IsParallelBranchUnlocked(entry, Game1.player?.eventsSeen)
                : parallelBranchUnlocked?.Invoke(entry) == true);
        return ReplayAccessPolicy.Evaluate(entry.Kind, seen,
            unlocked, ordinaryEnabled(), protectionReady(), Context.IsMultiplayer,
            coordinator.BlocksSaving || confirmationPending || Game1.eventUp || Game1.CurrentEvent is not null,
            saveFileReady: saveReady,
            festivalLocation: festival is not null && festival.Equals(entry.LocationName, StringComparison.OrdinalIgnoreCase),
            parallelBranchUnlocked: parallelUnlocked,
            isWedding: WeddingMemento.IsWeddingIdentity(entry.Resolved.Identity),
            isControllerEvent: entry.IsControllerEvent,
            inMine: Game1.currentLocation is StardewValley.Locations.MineShaft);
    }

    /// <summary>
    /// The save-folder check reads the disk and the festival check loads festival data. Pages evaluate access for every
    /// visible entry each frame, so read both once per day; the save folder can only appear when the day ends.
    /// </summary>
    private (bool SaveReady, string? Festival) Today()
    {
        (ulong game, uint day) = (Game1.uniqueIDForThisGame, Game1.stats.DaysPlayed);
        if (today is { } known && known.Game == game && known.Day == day)
            return (known.SaveReady, known.Festival);
        bool saveReady = Constants.CurrentSavePath is not null;
        string? festival = Utility.isFestivalDay() ? Game1.whereIsTodaysFest : null;
        today = (game, day, saveReady, festival);
        return (saveReady, festival);
    }

    internal ReplayAccess DirectorEntry => ReplayAccessPolicy.DirectorEntry(unlockAll(), Context.IsMultiplayer);

    internal ReplayAccess DirectorAccess(DirectorNode node, bool ongoing = false)
    {
        var (ready, festival) = Today();
        GalleryEvent entry = node.Entry;
        return ReplayAccessPolicy.DirectorAct(entry.Kind, unlockAll(), protectionReady(), Context.IsMultiplayer,
            !ongoing && (IsBusy || Game1.eventUp || Game1.CurrentEvent != null), ready,
            festival != null && node.Choices.Locations.Contains(festival), WeddingMemento.IsWeddingIdentity(node.Identity),
            entry.IsControllerEvent, !ongoing && Game1.currentLocation is StardewValley.Locations.MineShaft);
    }

    internal void RequestDirector(DirectorScript script, Action completed)
    {
        bool finished = false;
        void Complete()
        {
            if (finished) return;
            finished = true;
            completed();
        }
        void Report(string message)
        {
            Game1.addHUDMessage(new HUDMessage(message, HUDMessage.error_type));
            Complete();
        }
        void Start()
        {
            try
            {
                if (!DirectorEntry.Allowed || Catalog == null)
                {
                    Report(helper.Translation.Get(DirectorEntry.ReasonKey ?? "replay.failed"));
                    return;
                }
                var catalog = Catalog.Get();
                var graph = DirectorPlanning.Build(catalog, script.Character);
                int revision = Catalog.Generation;
                DirectorStoryGraph? Refresh()
                {
                    if (revision == Catalog.Generation) return null;
                    var updated = DirectorPlanning.Build(Catalog.Get(), script.Character);
                    revision = Catalog.Generation;
                    return updated;
                }
                ReplayAccess? denial = null;
                bool any = script.Acts.Any(a => a.Enabled && graph.Find(a.Identity) is { } node
                    && (denial = DirectorAccess(node)).Allowed);
                if (!any)
                {
                    Report(helper.Translation.Get(denial?.ReasonKey ?? "director.empty"));
                    return;
                }
                DirectorRequest request = new(script, graph, n => DirectorAccess(n, ongoing: true), Refresh,
                    () => DirectorEntry.Allowed && protectionReady());
                if (!coordinator.TryStartDirector(request, Complete, out string error) && !coordinator.BlocksSaving)
                    Report(error);
            }
            catch (Exception error)
            {
                monitor.Log($"Director request failed.\n{error}", LogLevel.Error);
                if (!coordinator.BlocksSaving) Report(helper.Translation.Get("replay.failed"));
            }
        }
        if (IsBusy || !DirectorEntry.Allowed)
        {
            Report(helper.Translation.Get(DirectorEntry.ReasonKey ?? "replay.already-running"));
            return;
        }
        confirmationPending = true;
        string message = helper.Translation.Get("director.confirm");
        Game1.activeClickableMenu = new GalleryReplayConfirmationDialog(message, _ =>
        {
            confirmationPending = false;
            Game1.activeClickableMenu = null;
            Start();
        }, _ =>
        {
            confirmationPending = false;
            Game1.activeClickableMenu = null;
            Complete();
        });
    }

    internal void Request(GalleryEvent entry, Action completed, ReplayForkOption? forkOverride = null)
    {
        bool finished = false;
        void Complete()
        {
            if (finished) return;
            finished = true;
            activeIdentity = null;
            completed();
        }

        void Report(string message) => Game1.addHUDMessage(new HUDMessage(message, HUDMessage.error_type));

        void Start()
        {
            // Settings and world state can change while the confirmation is open.
            ReplayAccess access = Access(entry);
            if (!access.Allowed)
            {
                Report(helper.Translation.Get(access.ReasonKey ?? "replay.failed"));
                Complete();
                return;
            }
            try
            {
                if (coordinator.TryStart(entry, Complete, out string error, forkOverride))
                    activeIdentity = entry.Resolved.Identity;
                else
                {
                    activeIdentity = null;
                    if (!coordinator.BlocksSaving)
                    {
                        Report(error);
                        Complete();
                    }
                }
            }
            catch (Exception error)
            {
                activeIdentity = null;
                monitor.Log($"Replay request failed: {entry.Identity}.\n{error}", LogLevel.Error);
                Report(helper.Translation.Get("replay.failed"));
                if (!coordinator.BlocksSaving) Complete();
            }
        }

        ReplayAccess initial = Access(entry);
        if (!initial.Allowed)
        {
            Report(helper.Translation.Get(initial.ReasonKey ?? "replay.failed"));
            return;
        }
        if (showWarning() && !warningShown)
        {
            confirmationPending = true;
            Game1.activeClickableMenu = new GalleryReplayConfirmationDialog(helper.Translation.Get("replay.warning"), _ =>
            {
                confirmationPending = false;
                warningShown = true;
                Game1.activeClickableMenu = null;
                Start();
            }, _ =>
            {
                confirmationPending = false;
                Game1.activeClickableMenu = null;
                Complete();
            });
            return;
        }
        Start();
    }

    internal void ResetWarnings()
    {
        today = null;
        warningShown = false;
        confirmationPending = false;
        activeIdentity = null;
    }
}
