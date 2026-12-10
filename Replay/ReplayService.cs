using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;

namespace StardewGallery;

internal sealed class ReplayService(IModHelper helper, IMonitor monitor, ReplayCoordinator coordinator,
    Func<bool> protectionReady, Func<bool> ordinaryEnabled, Func<bool> unlockAll, Func<bool> showWarning,
    Func<GalleryEvent, bool>? parallelBranchUnlocked = null)
{
    private bool warningShown;
    private bool confirmationPending;
    private EventIdentity? activeIdentity;
    private (ulong Game, uint Day, bool SaveReady, string? Festival)? today;
    internal bool IsBusy => coordinator.IsActive || confirmationPending;

    internal EventIdentity? ActiveIdentity
    {
        get
        {
            if (!coordinator.IsActive) activeIdentity = null;
            return activeIdentity;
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
            coordinator.IsActive || confirmationPending || Game1.eventUp || Game1.CurrentEvent is not null,
            saveFileReady: saveReady,
            festivalLocation: festival is not null && festival.Equals(entry.LocationName, StringComparison.OrdinalIgnoreCase),
            parallelBranchUnlocked: parallelUnlocked,
            isWedding: WeddingMemento.IsWeddingIdentity(entry.Resolved.Identity),
            isControllerEvent: entry.IsControllerEvent);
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
                    if (!coordinator.IsActive)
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
                if (!coordinator.IsActive) Complete();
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
