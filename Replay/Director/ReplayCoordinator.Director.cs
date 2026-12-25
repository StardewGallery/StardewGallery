using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;

namespace StardewGallery;

internal sealed partial class ReplayCoordinator
{
    private enum DirectorStage { Idle, Interlude, Launching, Playing, Draining }
    private DirectorStage directorStage;
    private DirectorRequest? directorRequest;
    private DirectorSession? director;
    private DirectorAutoResponder? cinema;
    private DirectorExit endCause;
    private int cardTicks;
    private int estimatedTotal;
    private string? wedding;

    internal Func<string, bool>? HasWeddingPhoto { get; init; }
    internal bool IsDirector => director != null;
    internal bool HoldDirectorClock => IsDirector && Game1.CurrentEvent == null;
    internal bool DirectorCard => directorStage == DirectorStage.Interlude && !restoring;
    internal bool DirectorControls => director != null && !restoring && directorStage == DirectorStage.Playing;
    internal EventIdentity? DirectorIdentity => directorStage is DirectorStage.Playing or DirectorStage.Launching
        && !restoring ? activeIdentity : null;
    internal string? WeddingPhoto => DirectorCard ? wedding : null;
    internal DirectorSession? Show => !restoring ? director : null;
    internal int EstimatedTotal => estimatedTotal;
    internal bool WaitingForAnswer => cinema?.Waiting == true;
    internal bool HighlightingAnswer => cinema?.Highlighting == true;
    internal int DirectorHighlight(DialogueBox dialogue) =>
        DirectorControls ? cinema?.HighlightFor(dialogue) ?? -1 : -1;
    internal void ObserveDirectorChoices(DialogueBox dialogue) => cinema?.ObserveDraw(dialogue);
    private int CardLength => CinemaEnabled ? (wedding == null ? 96 : 168)
        : wedding == null ? DirectorTiming.InterludeTicks : DirectorTiming.WeddingTicks;

    internal float InterludeOpacity
    {
        get
        {
            int fade = CinemaEnabled ? (wedding == null ? 21 : 30) : 10;
            return Math.Clamp(Math.Min(cardTicks, CardLength - cardTicks + 1) / (float)fade, 0f, 1f);
        }
    }

    internal bool TryStartDirector(DirectorRequest request, Action reopenMenu, out string error)
    {
        error = helper.Translation.Get("replay.failed");
        if (BlocksSaving || Game1.eventUp || Game1.CurrentEvent != null || Context.IsMultiplayer
            || Game1.currentLocation is StardewValley.Locations.MineShaft || !ReplaySaveGuard.IsReady || !request.Authorized())
            return false;
        try
        {
            backup = ReplayBackup.Create();
            VerifyDirectorFiles();
            snapshot = ReplaySnapshot.Capture(Game1.currentLocation);
            reopen = reopenMenu;
            snapshot.VerifyDirectorState(position: true);
            directorRequest = request;
            director = new DirectorSession(request.Script, request.Graph, snapshot.OriginalFlags);
            cinema = new DirectorAutoResponder();
            lastGameTick = Game1.ticks;
            speedMultiplier = 1;
            Game1.activeClickableMenu = null;
            if (!director.Move(DirectorExit.Natural, ReadFlag, node => request.Access(node).Allowed))
            {
                error = helper.Translation.Get("director.empty");
                Restore(error);
                return false;
            }
            BeginInterlude();
            return true;
        }
        catch (Exception ex)
        {
            SafeLog($"Could not start director mode. Backup retained if created: {backup?.DirectoryPath}.\n{ex}", LogLevel.Error);
            if (snapshot != null) Restore(error);
            else Clear();
            return false;
        }
    }

    private void VerifyDirectorFiles()
    {
        if (backup == null) throw new InvalidDataException("No director backup.");
        if (!backup.TryVerify(Constants.CurrentSavePath, Constants.SaveFolderName,
            new(Game1.uniqueIDForThisGame, Game1.player.UniqueMultiplayerID), out string? error))
            throw new InvalidDataException(error);
    }

    internal void TrackDirectorCommand(string[] args)
    {
        if (director != null && args.Length >= 2 && args[0].Equals("changeLocation", StringComparison.OrdinalIgnoreCase))
            snapshot?.TrackScene(Game1.getLocationFromName(args[1]));
    }

    private static bool ReadFlag(DirectorFlag flag) => flag.Kind switch
    {
        DirectorFlagKind.Mail => Game1.player.mailReceived.Contains(flag.Id),
        DirectorFlagKind.Answer => Game1.player.dialogueQuestionsAnswered.Contains(flag.Id),
        DirectorFlagKind.Topic => Game1.player.activeDialogueEvents.ContainsKey(flag.Id),
        _ => Game1.player.eventsSeen.Contains(flag.Id)
    };

    private static void ProjectFlags(Dictionary<DirectorFlag, bool> flags)
    {
        foreach (var (flag, on) in flags)
        {
            void Put(ICollection<string> set)
            {
                if (!on) set.Remove(flag.Id);
                else if (!set.Contains(flag.Id)) set.Add(flag.Id);
            }
            switch (flag.Kind)
            {
                case DirectorFlagKind.Answer: Put(Game1.player.dialogueQuestionsAnswered); break;
                case DirectorFlagKind.Mail: Put(Game1.player.mailReceived); break;
                case DirectorFlagKind.Seen: Put(Game1.player.eventsSeen); break;
                case DirectorFlagKind.Topic:
                    if (!on) Game1.player.activeDialogueEvents.Remove(flag.Id);
                    else if (!Game1.player.activeDialogueEvents.ContainsKey(flag.Id))
                        Game1.player.activeDialogueEvents[flag.Id] = 1;
                    break;
            }
        }
    }

    private void BeginInterlude()
    {
        DirectorSession show = director!;
        ticks = quietTicks = 0;
        activeIdentity = null;
        activeReplayEvent = null;
        replayEventLocation = null;
        choices = null;
        forkOverride = null;
        eventId = null;
        targetLocationName = null;
        staticMusicCue = null;
        sessionExploredTokens.Clear();
        scenePaused = skipped = observed = false;
        cinema?.Reset();
        Portraits.Reset();
        estimatedTotal = show.Total;
        wedding = show.WeddingCharacter();
        if (wedding != null && HasWeddingPhoto?.Invoke(wedding) != true) wedding = null;
        cardTicks = CardLength;
        directorStage = DirectorStage.Interlude;
        Game1.freezeControls = true;
        Game1.player.Halt();
        Game1.player.CanMove = false;
    }

    internal void SkipCard()
    {
        if (!DirectorCard) return;
        wedding = null;
        cardTicks = 0;
    }

    internal void ChangeDirectorMode()
    {
        if (Show is not { } show) return;
        show.Mode = show.Mode == DirectorMode.Interactive ? DirectorMode.Cinema : DirectorMode.Interactive;
        cinema?.Restart();
        lastDecision = null;
        Presentation?.Decision("mode-" + show.Mode);
        Game1.playSound("smallSelect");
    }

    internal void InvalidateHighlight() => cinema?.Suspend();

    internal void PlayerTakesOver()
    {
        if (Game1.activeClickableMenu is DialogueBox dialogue)
        {
            if (dialogue is CinemaDialogueBox screen && !screen.TakeControl()) return;
            cinema?.Cancel(dialogue);
        }
    }

    internal bool ControlDirector(DirectorExit cause)
    {
        if (Show is not { } show || cause is DirectorExit.Failed or DirectorExit.Natural) return false;
        if (cause == DirectorExit.Stop)
        {
            skipped = true;
            cinema?.Reset();
            Restore(null);
            return true;
        }
        if (!DirectorControls || cause == DirectorExit.Previous && !show.CanGoBack) return false;
        try { EndAct(cause); }
        catch (Exception error) { FailPlayback(error); }
        return true;
    }

    private void EndAct(DirectorExit cause)
    {
        if (directorStage == DirectorStage.Draining || restoring) return;
        cinema?.Reset();
        scenePaused = false;
        if (cause == DirectorExit.Failed)
        {
            Restore(helper.Translation.Get("replay.interrupted"));
            return;
        }
        if (observed || skipped) CollectAnswers();
        if (cause == DirectorExit.Natural && observed && !skipped && choices?.Forks.Count > 0
            && !sessionExploredTokens.Any(t => t.StartsWith("f:", StringComparison.Ordinal)))
            sessionExploredTokens.Add("f:main");
        endCause = cause;
        skipped = cause != DirectorExit.Natural;
        directorStage = DirectorStage.Draining;
        ticks = quietTicks = 0;
        StopAttachedReplayEvent();
    }

    private bool UpdateDirector(ReplaySnapshot original)
    {
        var show = director!;
        var request = directorRequest!;
        if (!request.Authorized())
        {
            Restore(helper.Translation.Get("replay.interrupted"));
            return true;
        }
        switch (directorStage)
        {
            case DirectorStage.Draining:
                if (++ticks >= StartTimeoutTicks)
                {
                    Restore(helper.Translation.Get("replay.interrupted"));
                    return true;
                }
                if (ReplayLifecycleRules.IsTransitionBlocking(Game1.fadeToBlackAlpha, Game1.globalFade, Game1.nonWarpFade,
                    Game1.locationRequest != null) || HasActiveOrAttachedEvent(original) || Game1.activeClickableMenu != null)
                {
                    quietTicks = 0;
                    return true;
                }
                if (++quietTicks < 2) return true;
                HandOff(original, show, request);
                return true;
            case DirectorStage.Interlude:
                if (Game1.CurrentEvent != null || Game1.eventUp || Game1.activeClickableMenu != null)
                {
                    Restore(helper.Translation.Get("replay.interrupted"));
                    return true;
                }
                if (--cardTicks > 0) return true;
                if (wedding != null)
                {
                    wedding = null;
                    cardTicks = CardLength;
                    return true;
                }
                if (request.Refresh() is { } updated)
                {
                    int before = show.Index;
                    if (!show.Refresh(updated, n => request.Access(n).Allowed))
                    {
                        Restore(helper.Translation.Get("replay.not-found"));
                        return true;
                    }
                    if (before != show.Index)
                    {
                        BeginInterlude();
                        return true;
                    }
                    estimatedTotal = show.Total;
                }
                LaunchAct(show, request);
                return true;
            case DirectorStage.Launching:
                if (activeReplayEvent != null && ReferenceEquals(Game1.CurrentEvent, activeReplayEvent))
                    directorStage = DirectorStage.Playing;
                break;
        }
        return false;
    }

    private void HandOff(ReplaySnapshot original, DirectorSession show, DirectorRequest request)
    {
        var live = show.Node.Outputs.Concat(show.Node.Choices.Removals).Where(ReadFlag).ToHashSet();
        try
        {
            environmentScope?.Restore();
            environmentScope = null;
            RestorePlayerAndSaveBranches(original);
            original.RestorePresentation();
            original.VerifyDirectorState(position: false);
        }
        catch (Exception error)
        {
            FailSafe(error);
            return;
        }
        // End the previous observation before inspecting the current catalog or a subsequent event.
        activeIdentity = null;
        sessionExploredTokens.Clear();
        observed = skipped = false;
        choices = null;
        activeReplayEvent = null;
        if (!show.Move(endCause, live.Contains, n => request.Access(n).Allowed))
        {
            Restore(null);
            return;
        }
        if (request.Refresh() is { } refreshed && !show.Refresh(refreshed, n => request.Access(n).Allowed))
        {
            Restore(helper.Translation.Get("replay.not-found"));
            return;
        }
        BeginInterlude();
    }

    private void LaunchAct(DirectorSession show, DirectorRequest request)
    {
        var node = show.Node;
        ReplayAccess access = request.Access(node);
        if (!access.Allowed)
        {
            Restore(helper.Translation.Get(access.ReasonKey ?? "replay.failed"));
            return;
        }
        snapshot!.RestorePresentation();
        snapshot.TrackScene(Game1.getLocationFromName(node.Entry.LocationName));
        ProjectFlags(show.Project());
        MaskCurrentEventQuestions(node.Entry.Resolved);
        forkOverride = show.Version?.Fork;
        staticMusicCue = EventMusicExtractor.ExtractCueId(node.Entry.Resolved, raw => Event.ParseCommands(raw),
            ArgUtility.SplitBySpaceQuoteAware, Game1.player.dialogueQuestionsAnswered.ToHashSet(StringComparer.Ordinal));
        EventPlayback playback = EventPlayback.ForCurrent(node.Entry.Resolved);
        eventId = playback.EventId;
        targetLocationName = playback.LocationName;
        directorStage = DirectorStage.Launching;
        ticks = quietTicks = 0;
        int generation = show.Generation;
        Event? scheduled = null;
        bool Owner() => !restoring && ReferenceEquals(director, show) && show.Generation == generation
            && directorStage == DirectorStage.Launching && ReferenceEquals(activeReplayEvent, scheduled);
        var result = eventLauncher.TryLaunch(playback, location =>
        {
            replayEventLocation = location;
            snapshot.TrackScene(location);
            PrepareEnvironment(node.Entry, location);
        }, value => activeReplayEvent = scheduled = value, Owner, ex => { if (Owner()) FailPlayback(ex); });
        if (!result.Accepted)
        {
            SafeLog($"Director launch failed: {playback.EventId}, {result.Failure}", LogLevel.Error);
            Restore(MapLaunchFailure(result.Failure, playback.LocationName));
        }
    }

    private string? pauseReason, lastDecision;
    private void UpdateCinema()
    {
        if (PlayingEvent is not { } playing || Game1.activeClickableMenu == null)
        {
            cinema?.Reset();
            pauseReason = lastDecision = null;
            return;
        }
        if (Game1.activeClickableMenu is not DialogueBox dialogue)
        {
            // A temporary covering menu must not turn a manual decision back into a preset.
            cinema?.Suspend();
            if (pauseReason != "menu") Presentation?.Decision("paused-menu");
            pauseReason = "menu";
            lastDecision = null;
            return;
        }
        cinema ??= new DirectorAutoResponder();
        string? blocked = playing.playerControlSequence ? "player-control" : scenePaused ? "freeze"
            : Game1.locationRequest != null ? "warp" : Game1.globalFade || Game1.nonWarpFade || Game1.fadeToBlackAlpha > 0 ? "fade"
            : Game1.game1?.IsActive == false ? "focus" : dialogue.GetChildMenu() != null ? "child" : null;
        if (blocked != null)
        {
            cinema.Suspend();
            if (blocked != pauseReason) Presentation?.Decision("paused-" + blocked);
            pauseReason = blocked;
            lastDecision = null;
            return;
        }
        pauseReason = null;
        if (Presentation != null) cinema.Settings = Presentation.Settings;
        cinema.AutoRead = AutoRead;
        cinema.Update(director, playing, dialogue, speedMultiplier);
        if (lastDecision != cinema.Reason)
        {
            lastDecision = cinema.Reason;
            Presentation?.Decision(lastDecision);
        }
    }

    private void ResetDirector()
    {
        directorStage = DirectorStage.Idle;
        directorRequest = null;
        director = null;
        cinema = null;
        pauseReason = lastDecision = null;
        wedding = null;
        estimatedTotal = cardTicks = 0;
    }
}
