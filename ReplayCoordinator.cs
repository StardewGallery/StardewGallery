using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewValley;

namespace StardewGallery;

internal sealed partial class ReplayCoordinator(IMonitor monitor, IModHelper helper,
    Func<bool> autoAdvanceDialogue, Func<bool> debugDiagnostics)
{
    private const int StartTimeoutTicks = 900;
    private readonly EventLauncher eventLauncher = new();
    private readonly ConditionParser conditionParser = new(Event.SplitPreconditions, ArgUtility.SplitBySpaceQuoteAware);
    private ReplaySnapshot? snapshot;
    private Action? reopen;
    private ReplaySaveBackup? backup;
    private string? eventId;
    private int ticks;
    private int quietTicks;
    private bool observed;
    private bool restoring;
    private int restoreStableTicks;
    private string? targetLocationName;
    private bool restorePlayerApplied;
    private int speedMultiplier = 1;
    internal bool AutoRead => director?.Mode == DirectorMode.Cinema || autoAdvanceDialogue?.Invoke() == true;
    internal string? AnswerReason => cinema?.Waiting == true ? cinema.Reason : null;
    private Event? activeReplayEvent;
    private GameLocation? replayEventLocation;
    private ReplaySceneEnvironmentScope? environmentScope;
    internal Func<ExploredBranchStore?>? ExploredBranches { get; init; }
    private EventIdentity? activeIdentity;
    private DialogueChoiceInspector? choices;
    private HashSet<string> originalDialogueAnswers = new(StringComparer.Ordinal);
    private HashSet<string> postMaskAnswers = new(StringComparer.Ordinal);
    private readonly HashSet<string> sessionExploredTokens = new(StringComparer.Ordinal);
    private bool skipped;
    internal IReadOnlySet<string> OriginalDialogueAnswers => originalDialogueAnswers;
    internal int? TryGetStaticChoiceFriendship(string? id) => id is null ? null : choices?.Friendship.GetValueOrDefault(id);

    internal void ObserveFork(ReplayForkEdge edge)
    {
        if (choices?.Forks.Any(option => option.ActiveEdges.Contains(edge)) == true)
            sessionExploredTokens.Add(DialogueChoiceInspector.ForkToken(edge));
    }

    internal void ObserveSkip()
    {
        skipped = true;
        snapshot?.RestoreDialogueState();
        CollectAnswers();
    }

    private void CollectAnswers()
    {
        if (choices is null || Game1.player is null) return;
        foreach (string id in Game1.player.dialogueQuestionsAnswered)
            if (!postMaskAnswers.Contains(id) && choices.Friendship.ContainsKey(id))
                sessionExploredTokens.Add("r:" + id);
    }

    private void RestorePlayerAndSaveBranches(ReplaySnapshot activeSnapshot)
    {
        if (observed || skipped) CollectAnswers();
        activeSnapshot.RestorePlayer();
        if (activeIdentity is not { } id || sessionExploredTokens.Count == 0) return;
        try { ExploredBranches?.Invoke()?.Record(id, sessionExploredTokens); }
        catch (Exception error) { SafeLog($"Branch history could not be saved: {error.Message}", LogLevel.Warn); }
    }

    private ReplayForkOption? forkOverride;
    private string? staticMusicCue;
    private bool scenePaused;
    private bool failSafeRunning;
    private int lastGameTick;

    internal bool IsActive => snapshot is not null;
    // Normal mutation patches must be off while a fresh world is being loaded, but saving stays blocked.
    internal bool BlocksSaving => IsActive || failSafeRunning;
    internal Func<bool> UseVanillaPortraits { get; init; } = () => false;
    internal ReplayPortraits Portraits { get; } = new(monitor);
    internal CinemaPresentation? Presentation { get; set; }
    internal bool CinemaEnabled => IsActive && !restoring && Presentation?.Settings.Enabled(IsDirector) == true;
    internal bool CinemaCanSkip => CinemaEnabled && !IsDirector && !skipped && !scenePaused
        && PlayingEvent is { skippable: true };
    internal bool OwnsEvent(Event? value) => IsActive && value is not null && ReferenceEquals(value, activeReplayEvent);
    internal Event? PlayingEvent => IsActive && observed && !restoring && ReferenceEquals(Game1.CurrentEvent, activeReplayEvent) ? activeReplayEvent : null;
    internal ReplayForkOption? ForkOverride => forkOverride;
    internal string? StaticMusicCue => staticMusicCue;
    internal bool IsScenePaused => scenePaused;
    internal bool ShouldFreezeDialogue => scenePaused && PlayingEvent is not null;
    internal bool ShouldHideSceneUi => scenePaused && PlayingEvent is not null;
    internal int SpeedMultiplier => speedMultiplier;
    internal int EffectiveSpeedMultiplier => !IsActive || restoring || !observed || scenePaused || Game1.CurrentEvent is null
        || ReplayLifecycleRules.BlocksReplaySpeed(
            ReplayLifecycleRules.IsTransitionBlocking(Game1.fadeToBlackAlpha, Game1.globalFade, Game1.nonWarpFade, Game1.locationRequest is not null),
            Game1.activeClickableMenu is StardewValley.Menus.DialogueBox)
        || Game1.activeClickableMenu is not null && Game1.activeClickableMenu is not StardewValley.Menus.DialogueBox
        || Game1.activeClickableMenu is StardewValley.Menus.DialogueBox dialogue && ReplaySpeedPatches.IsChoice(dialogue)
        ? 1 : speedMultiplier;

    internal bool TryStart(GalleryEvent entry, Action reopenMenu, out string error, ReplayForkOption? selectedFork = null)
    {
        error = string.Empty;
        if (WeddingMemento.IsWeddingIdentity(entry.Resolved.Identity))
        {
            error = helper.Translation.Get("replay.wedding-unavailable");
            return false;
        }
        if (entry.Kind == StoryKind.Internal || Context.IsMultiplayer)
        {
            error = helper.Translation.Get(entry.Kind == StoryKind.Internal ? "replay.internal" : "replay.multiplayer");
            return false;
        }
        if (entry.IsControllerEvent)
        {
            error = helper.Translation.Get("replay.controller-unavailable");
            return false;
        }
        if (Game1.currentLocation is StardewValley.Locations.MineShaft)
        {
            error = helper.Translation.Get("replay.leave-mine");
            return false;
        }
        if (!ReplaySaveGuard.IsReady)
        {
            error = helper.Translation.Get("replay.protection-failed");
            return false;
        }
        if (BlocksSaving || Game1.eventUp || Game1.CurrentEvent is not null)
        {
            error = helper.Translation.Get("replay.already-running");
            return false;
        }

        EventPlayback playback = EventPlayback.ForCurrent(entry.Resolved);

        try
        {
            Portraits?.Reset();
            Trace($"回放请求：地点={playback.LocationName}，事件={playback.EventId}。");
            backup = ReplayBackup.Create();
            Trace($"回放备份完成：{backup.DirectoryPath}");
            snapshot = ReplaySnapshot.Capture(Game1.getLocationFromName(playback.LocationName));
            forkOverride = selectedFork is { Mode: not ReplayForkMode.FollowSave } ? selectedFork : null;
            scenePaused = false;
            staticMusicCue = EventMusicExtractor.ExtractCueId(
                entry.Resolved,
                raw => Event.ParseCommands(raw),
                cmd => ArgUtility.SplitBySpaceQuoteAware(cmd),
                Game1.player?.dialogueQuestionsAnswered?.ToHashSet(StringComparer.Ordinal));
            MaskCurrentEventQuestions(entry.Resolved);
            lastGameTick = Game1.ticks;
            reopen = reopenMenu;
            eventId = playback.EventId;
            targetLocationName = playback.LocationName;
            speedMultiplier = 1;
            WriteDiagnostics("requested");
            if (Game1.activeClickableMenu is not null)
                Game1.activeClickableMenu = null;
            Event? scheduledEvent = null;
            EventLaunchResult launch = eventLauncher.TryLaunch(playback, location =>
                {
                    replayEventLocation = location;
                    PrepareEnvironment(entry, location);
                },
                value => activeReplayEvent = scheduledEvent = value,
                () => snapshot is not null && !restoring && ReferenceEquals(activeReplayEvent, scheduledEvent), FailPlayback);
            if (launch.Accepted && snapshot is not null)
            {
                Trace($"事件回放已接受：地点={playback.LocationName}，事件={playback.EventId}。");
                WriteDiagnostics("accepted");
                return true;
            }
            error = MapLaunchFailure(launch.Failure, playback.LocationName);
            monitor.Log($"回放无法启动：地点={playback.LocationName}，事件={playback.EventId}，原因={launch.Failure?.Detail ?? error}", LogLevel.Error);
        }
        catch (Exception ex)
        {
            monitor.Log($"回放启动失败：地点={playback.LocationName}，事件={playback.EventId}。\n{ex}", LogLevel.Error);
            error = helper.Translation.Get("replay.failed");
        }

        if (snapshot is null)
        {
            // Capture failed before the replay touched the world. No recovery copy is needed.
            if (backup is not null && !ReplayBackup.Delete(backup.DirectoryPath))
                SafeLog($"Could not remove unused replay backup: {backup.DirectoryPath}", LogLevel.Warn);
            backup = null;
        }
        else
            Restore(error);
        return false;
    }

    private string MapLaunchFailure(EventLaunchFailure? failure, string locationName)
    {
        return failure?.Kind switch
        {
            EventLaunchFailureKind.InvalidPlayback => helper.Translation.Get("replay.not-found"),
            EventLaunchFailureKind.LocationMissing => helper.Translation.Get("replay.location-missing", new { location = locationName }),
            EventLaunchFailureKind.ConstructionFailed => helper.Translation.Get("replay.failed"),
            EventLaunchFailureKind.SchedulingFailed => helper.Translation.Get("replay.not-started"),
            _ => helper.Translation.Get("replay.not-started")
        };
    }

    private void PrepareEnvironment(GalleryEvent entry, GameLocation location)
    {
        try
        {
            ReplaySceneEnvironment environment = ReplaySceneEnvironmentResolver.Resolve(
                conditionParser.ParseRawKey(entry.EventKey).Conditions,
                Game1.timeOfDay,
                location.GetWeather().Weather,
                Game1.currentSeason,
                location.Name,
                location.IsRainingHere());
            if (environment.Warning is not null)
                monitor.Log($"回放演出环境不完整；事件仍会继续播放。{environment.Warning}", LogLevel.Warn);
            environmentScope = ReplaySceneEnvironmentScope.Apply(location, environment, monitor);
        }
        catch (Exception error)
        {
            monitor.Log($"回放演出环境无法准备；事件仍会继续播放。\n{error}", LogLevel.Warn);
        }
    }

    internal void Update()
    {
        if (snapshot is null)
            return;

        try
        {
            UpdateCore();
        }
        catch (Exception error)
        {
            // Only a failure while restoring player state justifies rolling back to the last save.
            if (restoring) FailSafe(error);
            else FailPlayback(error);
        }
    }

    private void FailPlayback(Exception error)
    {
        SafeLog($"回放演出失败，将按正常流程恢复回放前状态：事件={eventId}。\n{error}", LogLevel.Error);
        Restore(helper.Translation.Get("replay.interrupted"));
    }

    private void UpdateCore()
    {
        ReplaySnapshot activeSnapshot = snapshot!;
        // Count only frames the game actually advanced. A paused or unfocused game freezes fades and
        // warps while SMAPI keeps raising UpdateTicked, which must never look like a stuck replay.
        if (Game1.ticks == lastGameTick)
            return;
        lastGameTick = Game1.ticks;

        if (restoring)
        {
            bool transitionPending = Game1.locationRequest is not null;
            bool fading = ReplayLifecycleRules.IsTransitionBlocking(Game1.fadeToBlackAlpha, Game1.globalFade, Game1.nonWarpFade, false);
            bool eventActive = HasActiveOrAttachedEvent(activeSnapshot);
            if (!restorePlayerApplied)
            {
                if (ReplayLifecycleRules.CanApplyRestore(transitionPending, fading, eventActive))
                {
                    RestorePlayerAndSaveBranches(activeSnapshot);
                    restorePlayerApplied = true;
                    bool alreadyThere = ReferenceEquals(Game1.currentLocation, activeSnapshot.Location);
                    if (!alreadyThere)
                    {
                        Game1.warpFarmer(EventLauncher.RequestFor(activeSnapshot.Location), (int)activeSnapshot.Tile.X,
                            (int)activeSnapshot.Tile.Y, Game1.player.FacingDirection);
                    }
                }
                if (++ticks >= StartTimeoutTicks)
                    FailSafe(new TimeoutException(eventActive ? "等待回放事件退出超时。" : "等待事件换图结束超时。"));
                return;
            }

            bool locationMatches = ReferenceEquals(Game1.currentLocation, activeSnapshot.Location);
            restoreStableTicks = locationMatches && !transitionPending && !fading && !eventActive ? restoreStableTicks + 1 : 0;
            if (ReplayLifecycleRules.CanFinishRestore(locationMatches, transitionPending, fading, restoreStableTicks, eventActive))
            {
                // Warping home may itself enqueue quest/dialogue notifications or new event marks.
                activeSnapshot.RestorePlayer();
                activeSnapshot.RestorePositionAndPresentation();
                FinishRestore();
            }
            else if (++ticks >= StartTimeoutTicks)
                FailSafe(new TimeoutException(eventActive ? "等待回放事件退出超时。" : "恢复原地点超时。"));
            return;
        }

        if (director != null && UpdateDirector(activeSnapshot)) return;

        bool playing = Game1.CurrentEvent is not null || Game1.eventUp;
        if (scenePaused)
        {
            if (playing && observed && ReferenceEquals(activeReplayEvent, Game1.CurrentEvent))
            {
                // Scenic pause freezes event/dialogue progression and must never count toward timeouts.
                quietTicks = 0;
                return;
            }
            scenePaused = false;
        }

        ticks++;
        if (playing)
        {
            if (ReplayLifecycleRules.IsSecondaryEvent(observed, activeReplayEvent, Game1.CurrentEvent))
            {
                Event secondary = Game1.CurrentEvent!;
                Trace($"阻止回放结束后自动触发的独立事件：回放={eventId}，后续={secondary.id}。");
                secondary.markEventSeen = false;
                secondary.exitEvent();
                if (director != null) EndAct(DirectorExit.Failed);
                else Restore(null);
                return;
            }
            if (!observed)
            {
                if (activeReplayEvent is not null && !ReferenceEquals(activeReplayEvent, Game1.CurrentEvent))
                {
                    Game1.CurrentEvent?.exitEvent();
                    Restore(helper.Translation.Get("replay.not-started"));
                    return;
                }
                Trace($"已观察到事件实际开始：地点={Game1.currentLocation?.NameOrUniqueName}，事件={eventId}。");
                if (Game1.currentLocation is GameLocation current)
                    Trace($"回放地图诊断：实际地点={current.NameOrUniqueName}，地图={current.mapPath.Value}，尺寸={current.Map.Layers[0].LayerWidth}x{current.Map.Layers[0].LayerHeight}，玩家地块={Game1.player.Tile}，房屋等级={Game1.player.HouseUpgradeLevel}。");
                Presentation?.Begin(Game1.CurrentEvent);
                WriteDiagnostics("started");
            }
            observed = true;
            Presentation?.Tick();
            if (Presentation?.TakeDiagnosticRequest() == true) WriteDiagnostics("cinema");
            if (activeReplayEvent is not null && Game1.currentLocation is GameLocation activeLocation
                && ReferenceEquals(activeLocation.currentEvent, activeReplayEvent))
                replayEventLocation = activeLocation;
            CollectAnswers();
            quietTicks = 0;
            UpdateCinema();
            if (ticks is 120 or 300 or 600)
                LogPlaybackProgress();
            return;
        }

        if (observed)
            quietTicks++;
        if (ReplayLifecycleRules.ShouldRestore(observed, quietTicks, ticks, StartTimeoutTicks))
        {
            if (!observed)
                monitor.Log($"回放未在超时前实际启动：地点={targetLocationName}，事件={eventId}。", LogLevel.Error);
            if (observed && director != null) EndAct(skipped ? DirectorExit.Skip : DirectorExit.Natural);
            else Restore(observed ? null : helper.Translation.Get("replay.start-timeout").ToString());
        }
    }

    private void Restore(string? message)
    {
        if (snapshot is null || restoring)
            return;
        try
        {
            Trace($"开始恢复回放前状态：事件={eventId}，实际开始={observed}。");
            scenePaused = false;
            if (observed || skipped)
            {
                CollectAnswers();
                if (observed && !skipped && message is null && choices?.Forks.Count > 0
                    && !sessionExploredTokens.Any(t => t.StartsWith("f:", StringComparison.Ordinal)))
                    sessionExploredTokens.Add("f:main");
            }
            restoring = true;
            ticks = 0;
            restoreStableTicks = 0;
            restorePlayerApplied = false;
            StopAttachedReplayEvent();
            if (!string.IsNullOrWhiteSpace(message))
                Game1.addHUDMessage(new HUDMessage(message, HUDMessage.error_type));
        }
        catch (Exception ex)
        {
            FailSafe(ex);
        }
    }

    private void StopAttachedReplayEvent()
    {
        if (activeReplayEvent is not { } owned)
            return;
        if (ReferenceEquals(Game1.CurrentEvent, owned))
        {
            if (owned.playerControlSequence)
                owned.EndPlayerControlSequence();
            if (owned.actors is not null)
                foreach (NPC actor in owned.actors)
                    if (actor?.Sprite is not null)
                        actor.Halt();
            if (Game1.player?.Sprite is not null)
                Game1.player.Halt();
            if (Game1.activeClickableMenu is not null)
                Game1.activeClickableMenu = null;
            Game1.dialogueUp = false;
            Game1.dialogueTyping = false;
            snapshot?.RestoreDialogueState();
            Game1.pauseTime = 0;
            owned.exitEvent();
        }
        // Event.exitEvent() only clears Game1.currentLocation.currentEvent; detach stale references on other maps.
        DetachFromOtherLocation(snapshot?.Location, owned);
        DetachFromOtherLocation(replayEventLocation, owned);
        if (Game1.game1 is not null)
        {
            if (targetLocationName is not null)
                DetachFromOtherLocation(Game1.getLocationFromName(targetLocationName), owned);
            if (Game1.locations is not null)
                foreach (GameLocation loc in Game1.locations)
                    DetachFromOtherLocation(loc, owned);
        }
    }

    private static void DetachFromOtherLocation(GameLocation? location, Event owned)
    {
        if (location is not null && !ReferenceEquals(location, Game1.currentLocation)
            && ReferenceEquals(location.currentEvent, owned))
            location.currentEvent = null;
    }

    private bool HasActiveOrAttachedEvent(ReplaySnapshot activeSnapshot)
    {
        if (Game1.CurrentEvent is not null || Game1.eventUp)
            return true;
        if (activeReplayEvent is null)
            return false;
        if (ReferenceEquals(Game1.currentLocation?.currentEvent, activeReplayEvent)
            || ReferenceEquals(activeSnapshot.Location?.currentEvent, activeReplayEvent)
            || ReferenceEquals(replayEventLocation?.currentEvent, activeReplayEvent))
            return true;
        if (Game1.game1 is not null)
        {
            if (targetLocationName is not null
                && ReferenceEquals(Game1.getLocationFromName(targetLocationName)?.currentEvent, activeReplayEvent))
                return true;
            if (Game1.locations is not null)
            {
                foreach (GameLocation loc in Game1.locations)
                    if (ReferenceEquals(loc?.currentEvent, activeReplayEvent))
                        return true;
            }
        }
        return false;
    }

    private void FinishRestore()
    {
        try
        {
            environmentScope?.Restore();
            if (director != null)
            {
                snapshot!.VerifyDirectorState(position: true);
                VerifyDirectorFiles();
            }
        }
        catch (Exception error)
        {
            FailSafe(error);
            return;
        }
        Trace($"回放状态恢复完成：事件={eventId}。");
        string? completedBackup = backup?.DirectoryPath;
        if (completedBackup is not null && !ReplayBackup.Delete(completedBackup))
            monitor.Log($"回放成功后清理临时备份失败（保留为 stale）：{completedBackup}", LogLevel.Warn);
        Action? open = reopen;
        Clear();
        try { open?.Invoke(); }
        catch (Exception error) { SafeLog($"Replay restored, but the completion callback failed: {error}", LogLevel.Error); }
    }

    private void FailSafe(Exception error)
    {
        if (failSafeRunning)
            return;
        failSafeRunning = true;
        ReplaySaveBackup? failedBackup = backup;
        SafeLog($"回放状态恢复失败：事件={eventId}，备份={failedBackup?.DirectoryPath}。\n{error}", LogLevel.Error);
        try
        {
            if (Game1.activeClickableMenu is not null)
                Game1.activeClickableMenu = null;
        }
        catch (Exception menuError)
        {
            SafeLog($"清理回放菜单失败：{menuError}", LogLevel.Error);
        }

        // Keep the save guard armed until SMAPI reports a fresh save or the title screen.
        Clear();
        try
        {
            string? reason = null;
            if (failedBackup is not null && Game1.player is { } player
                && failedBackup.TryReload(Constants.CurrentSavePath, Constants.SaveFolderName,
                    new(Game1.uniqueIDForThisGame, player.UniqueMultiplayerID), name => SaveGame.Load(name), out reason))
                return;
            SafeLog($"Automatic reload cancelled. {reason}", LogLevel.Error);
        }
        catch (Exception reloadError)
        {
            SafeLog($"Could not verify the active save: {reloadError}", LogLevel.Error);
        }
        Game1.exitToTitle = true;
        string path = failedBackup?.DirectoryPath ?? "?";
        try { SafeLog(helper.Translation.Get("replay.recovery-title", new { path }), LogLevel.Error); }
        catch (Exception) { SafeLog($"Returning to title. Replay backup retained at {path}", LogLevel.Error); }
    }

    private void Clear(bool restoreScopes = true)
    {
        Presentation?.Reset();
        ResetDirector();
        ReplaySceneEnvironmentScope? environment = environmentScope;
        environmentScope = null;
        snapshot = null;
        reopen = null;
        backup = null;
        eventId = null;
        ticks = 0;
        quietTicks = 0;
        observed = false;
        restoring = false;
        restoreStableTicks = 0;
        targetLocationName = null;
        restorePlayerApplied = false;
        speedMultiplier = 1;
        activeReplayEvent = null;
        replayEventLocation = null;
        forkOverride = null;
        activeIdentity = null;
        choices = null;
        originalDialogueAnswers?.Clear();
        postMaskAnswers?.Clear();
        sessionExploredTokens?.Clear();
        skipped = false;
        staticMusicCue = null;
        scenePaused = false;
        try
        {
            Portraits?.Reset();
        }
        catch (Exception error)
        {
            SafeLog($"清理回放立绘资源失败：{error}", LogLevel.Warn);
        }
        try
        {
            if (restoreScopes)
                environment?.Dispose();
        }
        catch (Exception error)
        {
            SafeLog($"清理回放演出环境失败：{error}", LogLevel.Warn);
        }
    }

    internal void OnSaveLoaded() => failSafeRunning = false;

    internal void OnReturnedToTitle()
    {
        Clear(restoreScopes: false);
        failSafeRunning = false;
    }

    private void SafeLog(string message, LogLevel level)
    {
        try { monitor.Log(message, level); }
        catch { }
    }

    internal void CycleSpeed()
    {
        if (!IsActive || restoring)
            return;
        speedMultiplier = ReplayLifecycleRules.NextSpeed(speedMultiplier);
        Presentation?.Decision("speed-" + speedMultiplier);
        lastDecision = null;
        Game1.playSound("smallSelect");
        Trace($"回放速度切换为 {speedMultiplier}x：事件={eventId}，当前有效={EffectiveSpeedMultiplier}x，遮罩={Game1.fadeToBlackAlpha:0.00}，换图={Game1.locationRequest is not null}，菜单={Game1.activeClickableMenu?.GetType().Name ?? "无"}。");
    }

    internal bool ToggleScenePause()
        => SetScenePaused(!scenePaused);

    internal bool SetScenePaused(bool paused)
    {
        if (!paused)
        {
            if (!scenePaused)
                return false;
            scenePaused = false;
            pauseReason = lastDecision = null;
            Presentation?.Decision("resume");
            Game1.playSound("smallSelect");
            Trace($"退出定格观景模式：事件={eventId}。");
            return true;
        }

        if (PlayingEvent is null || restoring
            || ReplayLifecycleRules.IsTransitionBlocking(Game1.fadeToBlackAlpha, Game1.globalFade, Game1.nonWarpFade, Game1.locationRequest is not null))
            return false;

        scenePaused = true;
        cinema?.Suspend();
        pauseReason = "freeze";
        Presentation?.Decision("paused-freeze");
        WriteDiagnostics("freeze");
        Game1.playSound("smallSelect");
        Trace($"进入定格观景模式：事件={eventId}。");
        return true;
    }

    private void MaskCurrentEventQuestions(ResolvedEvent resolved)
    {
        if (Game1.player?.dialogueQuestionsAnswered is not { } liveAnswers)
            return;
        activeIdentity = resolved.Identity;
        originalDialogueAnswers = (director?.Original.Answers ?? liveAnswers.AsEnumerable()).ToHashSet(StringComparer.Ordinal);
        choices = new(resolved, raw => Event.ParseCommands(raw), cmd => ArgUtility.SplitBySpaceQuoteAware(cmd),
            key => SafeTranslationLoader.TryLoad(Game1.content, key));
        HashSet<string> inlineIds = ReplayBranchControl.CollectInlineQuestionIds(
            resolved,
            raw => Event.ParseCommands(raw),
            cmd => ArgUtility.SplitBySpaceQuoteAware(cmd),
            key => SafeTranslationLoader.TryLoad(Game1.content, key));
        int masked = ReplayBranchControl.MaskCurrentEventAnswers(liveAnswers, inlineIds);
        postMaskAnswers = liveAnswers.ToHashSet(StringComparer.Ordinal);
        if (masked > 0)
            Trace($"已临时移除本事件内联 $q/$r 回答记录 {masked} 项（回放结束由快照恢复）。");
    }

    private void LogPlaybackProgress()
    {
        Event? current = Game1.CurrentEvent;
        int commandIndex = current?.CurrentCommand ?? -1;
        string command = current is not null && commandIndex >= 0 && commandIndex < current.eventCommands.Length
            ? current.eventCommands[commandIndex]
            : "<none>";
        // Commands may contain the full line, response text, tokens or player data.
        int separator = command.IndexOfAny([' ', '\t', '\r', '\n']);
        if (separator >= 0) command = command[..separator];
        Trace($"回放进度诊断：目标地点={targetLocationName}，实际地点={Game1.currentLocation?.NameOrUniqueName}，事件={eventId}，帧={ticks}，命令={commandIndex}:{command}，玩家地块={Game1.player.Tile}，镜头=({Game1.viewport.X},{Game1.viewport.Y})，淡出={Game1.fadeToBlack || Game1.globalFade}。");
        WriteDiagnostics("progress", commandIndex, command);
    }

    private void Trace(string message)
    {
        if (debugDiagnostics())
            monitor.Log(message, LogLevel.Debug);
    }

    private void WriteDiagnostics(string stage, int commandIndex = -1, string? command = null)
    {
        if (!debugDiagnostics())
            return;
        if (commandIndex < 0 && PlayingEvent is { } playing)
        {
            commandIndex = playing.CurrentCommand;
            if ((uint)commandIndex < playing.eventCommands.Length)
            {
                var raw = playing.eventCommands[commandIndex];
                int end = raw.IndexOfAny([' ', '\t', '\r', '\n']);
                command = end >= 0 ? raw[..end] : raw;
            }
        }
        GalleryDiagnostics.Write("replay-latest.json", new
        {
            Timestamp = DateTimeOffset.Now,
            Stage = stage,
            EventId = eventId,
            TargetLocation = targetLocationName,
            ActualLocation = Game1.currentLocation?.NameOrUniqueName,
            Map = Game1.currentLocation?.mapPath.Value,
            PlayerTile = Game1.player is null ? null : new { Game1.player.Tile.X, Game1.player.Tile.Y },
            Viewport = new { Game1.viewport.X, Game1.viewport.Y },
            FadeAlpha = Game1.fadeToBlackAlpha,
            LocationPending = Game1.locationRequest is not null,
            SelectedSpeed = speedMultiplier, Mode = director?.Mode.ToString() ?? "Single",
            AutoRead, AutoAdvanceDialogue = autoAdvanceDialogue?.Invoke(), Automation = cinema?.Diagnostics,
            Pause = pauseReason,
            EffectiveSpeed = EffectiveSpeedMultiplier,
            Menu = Game1.activeClickableMenu?.GetType().Name,
            Cinema = Presentation?.Diagnostics,
            CommandIndex = commandIndex,
            Command = command
        }, monitor);
    }
}

internal static class ReplayBackup
{
    private const string RootName = "backups";
    private const string ArchiveRootName = "backups-archive";

    internal static string DataRoot()
        => Path.Combine(Constants.DataPath, "StardewGallery");

    internal static string RootFor(string save)
        => Path.Combine(DataRoot(), RootName, save);

    internal static string ArchiveRootFor(string save)
        => Path.Combine(DataRoot(), ArchiveRootName, save);

    internal static ReplaySaveBackup Create()
    {
        string source = Constants.CurrentSavePath ?? throw new InvalidOperationException("当前存档目录不存在。");
        string save = Constants.SaveFolderName ?? throw new InvalidOperationException("当前存档名称不存在。");
        string root = RootFor(save);
        Directory.CreateDirectory(root);
        Prune(save);
        string destination = Path.Combine(root, $"{DateTime.Now:yyyyMMdd-HHmmss-fff}-{Guid.NewGuid():N}");
        try
        {
            return ReplaySaveBackup.Create(source, destination, save,
                new(Game1.uniqueIDForThisGame, Game1.player.UniqueMultiplayerID));
        }
        catch
        {
            Delete(destination);
            throw;
        }
    }

    internal static bool Delete(string backupPath)
    {
        if (string.IsNullOrWhiteSpace(backupPath) || !IsUnderDataRoot(backupPath))
            return false;
        try
        {
            if (Directory.Exists(backupPath))
                Directory.Delete(backupPath, recursive: true);
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    internal static void Prune(string save)
    {
        string root = RootFor(save);
        string archive = ArchiveRootFor(save);
        try
        {
            IEnumerable<string> activeDirs = Directory.Exists(root) ? Directory.EnumerateDirectories(root) : [];
            IEnumerable<string> archiveDirs = Directory.Exists(archive) ? Directory.EnumerateDirectories(archive) : [];
            List<string> names = activeDirs
                .Concat(archiveDirs)
                .Select(Path.GetFileName)
                .Where(name => !string.IsNullOrWhiteSpace(name))
                .Select(name => name!)
                .ToList();
            IReadOnlyList<string> retain = ReplayBackupRetention.Retain(names);
            foreach (string name in names.Where(name => !retain.Contains(name)))
            {
                string activePath = Path.Combine(root, name);
                string archivePath = Path.Combine(archive, name);
                if (Directory.Exists(activePath))
                    Directory.Delete(activePath, recursive: true);
                else if (Directory.Exists(archivePath))
                    Directory.Delete(archivePath, recursive: true);
            }
            // migrate retained archive dirs back into active root; drop empty archive/save dir
            foreach (string name in retain)
            {
                string activePath = Path.Combine(root, name);
                string archivePath = Path.Combine(archive, name);
                if (!Directory.Exists(activePath) && Directory.Exists(archivePath))
                    Directory.Move(archivePath, activePath);
            }
            if (Directory.Exists(archive) && !Directory.EnumerateDirectories(archive).Any())
                Directory.Delete(archive, recursive: false);
        }
        catch (Exception)
        {
            // cleanup failure must not affect gameplay/replay
        }
    }

    private static bool IsUnderDataRoot(string path)
    {
        string root = Path.GetFullPath(DataRoot()).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            + Path.DirectorySeparatorChar;
        string full = Path.GetFullPath(path);
        return full.StartsWith(root, StringComparison.OrdinalIgnoreCase);
    }

}
