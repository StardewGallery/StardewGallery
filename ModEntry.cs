using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewModdingAPI.Utilities;
using StardewValley;
using StardewValley.Menus;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewGallery.Appearance;

namespace StardewGallery;

internal sealed partial class ModEntry : Mod
{
    private readonly PerScreen<ExploredBranchStore?> branches = new(() => null);
    private PerScreen<StoryChronicleObserver> chronicles = null!;
    private readonly GalleryJukeboxController jukebox = new();
    private const int CollectionsGalleryComponentId = 7099;
    private const string SaveDataKey = "gallery-state";
    private GalleryCatalogCache catalog = null!;
    // Split-screen players each have their own gallery pages, photos and unlock choice.
    private readonly PerScreen<bool> unlockAll = new();
    private readonly PerScreen<Action?> pendingOpen = new(() => null);
    private readonly PerScreen<GalleryTypingKeys> typingKeys = new(() => new GalleryTypingKeys());
    private readonly PerScreen<TheaterHudState> theaterHud = new(() => new TheaterHudState());
    private readonly PerScreen<SocialClueCache> socialClueCache = new(() => new SocialClueCache());
    private PerScreen<AutoMementoTracker> autoMemento = null!;
    private PerScreen<GalleryApplication> application = null!;
    private PerScreen<GalleryPhotos> photos = null!;
    private Event? ActiveCapturableEvent => replay.IsActive ? replay.PlayingEvent : Game1.CurrentEvent;
    private Texture2D tabIcon = null!;
    private ReplayCoordinator replay = null!;
    private ReplayService replayService = null!;
    private bool replayProtectionReady;
    private CharacterAppearance appearance = null!;
    private EventDefinitionSources eventDefinitions = null!;
    private ScenicBackdropRenderer scenicRenderer = null!;

    internal ModConfig Config { get; private set; } = new();

    public override void Entry(IModHelper helper)
    {
        try
        {
            Config = helper.ReadConfig<ModConfig>();
            Config.NormalizeCinema();
        }
        catch (Exception error)
        {
            Monitor.Log(helper.Translation.Get("log.config-invalid", new { error = error.Message }), LogLevel.Error);
        }
        scenicRenderer = new ScenicBackdropRenderer(helper.ModContent, Monitor, helper.GameContent,
            Path.Combine(helper.DirectoryPath, "user-data", "custom-backdrops"), () => Config.ScenicRotationMode);
        helper.Events.Content.AssetRequested += (_, e) =>
        {
            if (e.NameWithoutLocale.IsEquivalentTo(CustomBackdropCatalog.Manifest))
                e.LoadFrom(() => new Dictionary<string, CustomBackdropManifestEntry>(StringComparer.OrdinalIgnoreCase), AssetLoadPriority.Exclusive);
        };

        eventDefinitions = new EventDefinitionSources(helper, Monitor);
        helper.ConsoleCommands.Add("gallery_event_source", "Inspect event definition sources: gallery_event_source <location> <event-id> | status | rescan",
            new EventSourceDiagnostics(eventDefinitions, Monitor, () => catalog.Invalidate()).Run);
        helper.Events.Content.AssetsInvalidated += (_, e) =>
        {
            // CP config/reload can change referenced files, targets and event, character or trigger-action IDs during a save.
            if (e.NamesWithoutLocale.Any(name => name.StartsWith("Data/Events")
                || name.IsEquivalentTo("Data/TriggerActions")
                || name.IsEquivalentTo("Data/Characters")))
                eventDefinitions.Reset();
        };
        helper.Events.GameLoop.ReturnedToTitle += (_, _) => eventDefinitions.Reset();

        catalog = new GalleryCatalogCache(Monitor, () => Config.DebugDiagnostics,
            identity => eventDefinitions.Read(identity.AssetName, identity.EventId))
        {
            CharacterOriginFor = eventDefinitions.ReadCharacter,
            ProvenanceFor = () => eventDefinitions.Provenance
        };
        photos = new(() => new GalleryPhotos(helper, Monitor, (key, error) =>
            Game1.addHUDMessage(new HUDMessage(helper.Translation.Get(key), error ? HUDMessage.error_type : HUDMessage.newQuest_type))));
        SteamTextInput.Log = Monitor.Log;
        try
        {
            PhotoCapturePatches.Apply(helper, () => photos.Value.Pending);
        }
        catch (Exception error)
        {
            Monitor.Log($"Replay photos at 100% zoom are unavailable: {error}", LogLevel.Warn);
        }
        replay = new ReplayCoordinator(Monitor, helper, () => Config.AutoAdvanceDialogue, () => Config.DebugDiagnostics)
            { UseVanillaPortraits = () => Config.ReplayPortraitMode == ReplayPortraitRules.Vanilla,
                ExploredBranches = () => branches.Value, HasWeddingPhoto = name =>
                photos.Value.Read(WeddingMemento.IdentityFor(name)).Photos.Count > 0 };
        try
        {
            ReplaySaveGuard.Apply(helper, Monitor, replay);
            ReplaySpeedPatches.Apply(helper, replay);
            replayProtectionReady = true;
        }
        catch (Exception error)
        {
            replayProtectionReady = false;
            ReplaySpeedPatches.Unpatch(ModManifest.UniqueID);
            ReplaySaveGuard.Unpatch(ModManifest.UniqueID);
            Monitor.Log(helper.Translation.Get("log.replay-guard-failed", new { error = error.Message }), LogLevel.Error);
        }
        // Pre-scaled copies of the tab art (tools/Optimize-Assets.ps1): 2x the Collections button, and a portrait placeholder.
        tabIcon = helper.ModContent.Load<Texture2D>("assets/GalleryTabIcon-104x80.png");
        replayService = new ReplayService(helper, Monitor, replay, () => replayProtectionReady,
            () => Config.EnableOrdinaryEventReplay, () => unlockAll.Value, () => Config.ShowRollbackWarning,
            entry => Game1.player is not null && (catalog.Current ?? catalog.Get()).IsParallelBranchUnlocked(entry, Game1.player.eventsSeen)) { Catalog = catalog };
        appearance = new CharacterAppearance(helper.GameContent, helper.ModRegistry, Monitor, helper.ModContent.Load<Texture2D>("assets/GalleryTabIcon-640x490.png"));
        replay.Presentation = new CinemaPresentation(helper, Monitor, replay, () => Config, appearance, eventDefinitions);
        CinemaMenuFactory.Install(helper.ModRegistry.ModID, replay.Presentation, Monitor);
        // Custom names and favorites are shared by every save and screen on this computer, so all pages use one store.
        string userDataPath = Path.Combine(helper.DirectoryPath, "user-data");
        chronicles = new(() => new StoryChronicleObserver(Path.Combine(userDataPath, "chronicles"),
            warning => Monitor.Log(warning, LogLevel.Warn), PhysicalStorageFileSystem.Instance));
        var scripts = new DirectorScriptStore(userDataPath, warning => Monitor.Log(warning, LogLevel.Warn));
        var names = new EventNameStore(userDataPath, warning => Monitor.Log(warning, LogLevel.Warn));
        var scenicPins = new ScenicPinStore(userDataPath, warning => Monitor.Log(warning, LogLevel.Warn));
        var favorites = new FavoriteEventStore(userDataPath, warning => Monitor.Log(warning, LogLevel.Warn));
        autoMemento = new(() => new AutoMementoTracker(Monitor, catalog, replay, replayService, () => Config.AutoCaptureMemories));
        Func<ResolvedEvent, EventSourceDisplay> sourceDetails = new EventSourceDetails(eventDefinitions, helper.Translation).Read;
        application = new(() => new GalleryApplication(helper, Monitor, catalog, photos.Value, replayService, () => unlockAll.Value, ToggleUnlock,
            appearance, sourceDetails, names, favorites)
        {
            Scripts = scripts,
            ShowControllerEvents = () => Config.ShowControllerEvents,
            ExploredBranches = () => branches.Value,
            ChronicleFor = () => chronicles.Value.Store,
            Jukebox = jukebox,
            ScenicPins = scenicPins,
            ScenicRenderer = scenicRenderer
        });
        helper.Events.GameLoop.SaveLoaded += OnSaveLoaded;
        helper.Events.GameLoop.DayStarted += (_, _) =>
        {
            appearance.Invalidate();
            socialClueCache.Value.Invalidate();
            ShowMorningEncounterHintIfAny();
        };
        helper.Events.GameLoop.GameLaunched += (_, _) => RegisterGmcm();
        helper.Events.GameLoop.ReturnedToTitle += (_, _) =>
        {
            jukebox.StopAndRestore();
            replay.OnReturnedToTitle();
            catalog.Invalidate();
            replayService.ResetWarnings();
            // Returning to the title ends every split-screen session too.
            foreach ((_, GalleryApplication screen) in application.GetActiveValues()) screen.Reset();
            foreach ((_, GalleryPhotos screen) in photos.GetActiveValues()) screen.Dispose();
            foreach ((_, AutoMementoTracker tracker) in autoMemento.GetActiveValues()) tracker.Reset();
            unlockAll.ResetAllScreens();
            pendingOpen.ResetAllScreens();
            theaterHud.ResetAllScreens();
            socialClueCache.ResetAllScreens();
            autoMemento.ResetAllScreens();
            chronicles.ResetAllScreens();
            foreach ((_, ExploredBranchStore? store) in branches.GetActiveValues())
                store?.RetryPending(immediately: true);
            branches.ResetAllScreens();
            appearance.Invalidate();
            scenicRenderer.Invalidate();
        };
        helper.Events.Content.LocaleChanged += (_, _) =>
        {
            jukebox.StopAndRestore();
            catalog.Invalidate();
            appearance.Invalidate();
            scenicRenderer.Invalidate();
            GalleryConditionPresentation.InvalidateCache();
            foreach ((_, SocialClueCache clue) in socialClueCache.GetActiveValues())
                clue.Invalidate();
            int currentScreen = Context.ScreenId;
            bool galleryOpen = GalleryApplication.OwnsMenu(Game1.activeClickableMenu);
            foreach ((int screenId, GalleryApplication screen) in application.GetActiveValues())
                screen.OnLocaleChanged(screenId == currentScreen && galleryOpen);
        };
        helper.Events.Content.AssetsInvalidated += (_, e) =>
        {
            if (e.NamesWithoutLocale.Any(scenicRenderer.UsesAsset)) scenicRenderer.Invalidate();
            if (e.NamesWithoutLocale.Any(appearance.UsesAsset)) appearance.Invalidate();
            // Prerequisite records come from Data/TriggerActions.
            if (e.NamesWithoutLocale.Any(name => name.IsEquivalentTo("Data/Characters") || name.IsEquivalentTo("Data/TriggerActions")
                || name.Name.StartsWith("Data/Events/", StringComparison.OrdinalIgnoreCase)
                || name.Name.StartsWith("Strings/Events", StringComparison.OrdinalIgnoreCase)
                || name.Name.StartsWith("Characters/", StringComparison.OrdinalIgnoreCase)
                || name.Name.StartsWith("Portraits/", StringComparison.OrdinalIgnoreCase)))
                catalog.Invalidate();
            if (e.NamesWithoutLocale.Any(name =>
                name.IsEquivalentTo("Data/mail")
                || name.IsEquivalentTo("Data/Buildings")
                || name.IsEquivalentTo("Data/Monsters")
                || name.IsEquivalentTo("Data/Quests")
                || name.IsEquivalentTo("Data/CraftingRecipes")
                || name.IsEquivalentTo("Data/CookingRecipes")
                || name.IsEquivalentTo("Data/Objects")
                || name.IsEquivalentTo("Data/BigCraftables")
                || name.Name.StartsWith("Strings/", StringComparison.OrdinalIgnoreCase)))
                GalleryConditionPresentation.InvalidateCache();
            if (e.NamesWithoutLocale.Any(name =>
                name.Name.StartsWith("Maps/", StringComparison.OrdinalIgnoreCase)
                || name.IsEquivalentTo("Data/Locations")
                || name.IsEquivalentTo("Data/Characters")))
                scenicRenderer.Invalidate();
        };
        helper.Events.Input.ButtonPressed += OnButtonPressed;
        helper.Events.Input.MouseWheelScrolled += (_, e) =>
        {
            if (e.Delta != 0 && replay.DirectorControls && !replay.IsScenePaused
                && Game1.activeClickableMenu is DialogueBox { isQuestion: true } box && box.GetChildMenu() == null)
                replay.PlayerTakesOver();
        };
        helper.Events.GameLoop.UpdateTicking += (_, _) => GalleryTyping.Update(typingKeys.Value,
            Game1.activeClickableMenu as IGallerySearchMenu, GalleryTyping.PressedKeys, GalleryTyping.Clipboard);
        var frames = new GalleryFrameProbe(Monitor, () => Config.DebugDiagnostics);
        helper.Events.GameLoop.UpdateTicking += (_, _) => frames.BeginUpdate();
        helper.Events.GameLoop.UpdateTicked += (_, _) => frames.EndUpdate();
        helper.Events.Display.RenderingActiveMenu += (_, _) => frames.BeginDraw();
        helper.Events.Display.RenderedActiveMenu += (_, _) => frames.EndDraw();
        helper.Events.Display.RenderedActiveMenu += OnRenderedActiveMenu;
        helper.Events.Display.RenderedStep += OnTheaterOverlay;
        helper.Events.Display.RenderingStep += (_, e) =>
        {
            if (e.Step == StardewValley.Mods.RenderSteps.HUD && !photos.Value.Pending)
                replay.Presentation?.DrawBars(e.SpriteBatch);
        };
        helper.Events.Display.RenderingWorld += (_, _) => photos.Value.PrepareCapture(ActiveCapturableEvent);
        helper.Events.Display.RenderedWorld += (_, e) => photos.Value.Capture(e.SpriteBatch, ActiveCapturableEvent);
        helper.Events.Display.WindowResized += (_, _) =>
        {
            scenicRenderer.Invalidate();
            foreach ((_, GalleryPhotos screen) in photos.GetActiveValues()) screen.ClearTextures();
        };
        helper.Events.Display.MenuChanged += (_, e) =>
        {
            if (e.OldMenu is GalleryEventDetailMenu && !ReferenceEquals(e.OldMenu, e.NewMenu))
                jukebox.StopForScreen();
            if (e.OldMenu is GalleryPhotoMenu)
                photos.Value.ReleasePreviews();
            if (!GalleryApplication.OwnsMenu(e.NewMenu))
            {
                photos.Value.ClearTextures();
            }
        };
        Func<SButton, bool> buttonDown = helper.Input.IsDown;
        helper.Events.GameLoop.UpdateTicked += (_, _) =>
        {
            jukebox.UpdateTick(!replay.IsActive && Game1.activeClickableMenu is GalleryEventDetailMenu detail ? detail.Identity : null);
            SteamTextInput.Update(buttonDown);
            if (Context.IsWorldReady && Game1.player is { } player)
            {
                chronicles.Value.Update(player, replay.BlocksSaving);
                if (!replay.BlocksSaving) branches.Value?.RetryPending();
            }
            replay.Update();
            photos.Value.Update(ActiveCapturableEvent);
            autoMemento.Value.Update(photos.Value);
            UpdateTheaterHud();
            if (pendingOpen.Value is not { } restoreCollections)
                return;
            pendingOpen.Value = null;
            application.Value.OpenWithReturn(restoreCollections);
        };

        Monitor.Log(helper.Translation.Get("log.loaded", new { version = ModManifest.Version }), LogLevel.Info);
    }

    private void OnSaveLoaded(object? sender, SaveLoadedEventArgs e)
    {
        replay.OnSaveLoaded();
        branches.Value?.RetryPending(immediately: true);
        branches.Value = new(Path.Combine(Helper.DirectoryPath, "user-data", "explored-branches"),
            new(Game1.uniqueIDForThisGame, Game1.player.UniqueMultiplayerID), warning => Monitor.Log(warning, LogLevel.Warn));
        chronicles.Value.OnSaveLoaded(Game1.player);
        appearance.Invalidate();
        scenicRenderer.Invalidate();
        catalog.Invalidate();
        socialClueCache.Value.Invalidate();
        replayService.ResetWarnings();
        application.Value.Reset();
        photos.Value.Load(new SaveProfileKey(Game1.uniqueIDForThisGame, Game1.player.UniqueMultiplayerID));
        unlockAll.Value = ReadUnlock();
    }

    private void OnButtonPressed(object? sender, ButtonPressedEventArgs e)
    {
        // The game's on-screen keyboard owns all input while it is open.
        if (Game1.textEntry is not null)
            return;
        if (Game1.activeClickableMenu is GalleryCharacterMenu album
            && e.Button is SButton.ControllerY or SButton.LeftTrigger or SButton.RightTrigger)
        {
            Helper.Input.Suppress(e.Button);
            if (e.Button == SButton.ControllerY)
                album.ToggleScenicPin();
            else
                album.CycleScenic(e.Button == SButton.LeftTrigger ? -1 : 1);
            return;
        }
        if (Game1.activeClickableMenu is GalleryMomentsMenu moments
            && (e.Button == SButton.ControllerY || e.Button == SButton.ControllerA && moments.ToggleFocused))
        {
            Helper.Input.Suppress(e.Button);
            moments.ToggleView();
            return;
        }
        if (replay.IsDirector && !replay.ShouldHideSceneUi && HandleDirectorButton(e.Button)) return;
        if (replay.ShouldHideSceneUi)
        {
            if (replayService.ActiveIdentity is { } pausedIdentity && replay.PlayingEvent is Event pausedPlaying
                && Config.ScreenshotKeys.JustPressed())
            {
                Helper.Input.SuppressActiveKeybinds(Config.ScreenshotKeys);
                Helper.Input.Suppress(e.Button);
                photos.Value.Request(pausedIdentity, pausedPlaying);
                return;
            }
            if (Config.PauseSceneKeys.JustPressed()
                || e.Button is SButton.MouseLeft or SButton.MouseRight or SButton.ControllerA or SButton.ControllerB or SButton.Escape
                || IsMenuButton(e.Button))
            {
                if (Config.PauseSceneKeys.JustPressed())
                    Helper.Input.SuppressActiveKeybinds(Config.PauseSceneKeys);
                Helper.Input.Suppress(e.Button);
                replay.SetScenePaused(false);
                theaterHud.Value.NotifyActivity();
                return;
            }
            if (!IsPendingChordModifier(e.Button))
                Helper.Input.Suppress(e.Button);
            return;
        }
        bool galleryPressed = Config.GalleryKeys.JustPressed();
        bool hudVisible = TheaterControlsVisible;
        if (e.Button == SButton.MouseLeft && hudVisible && replay.CinemaCanSkip
            && CinemaHud.Skip.Contains(Game1.getMouseX(true), Game1.getMouseY(true)))
        {
            Helper.Input.Suppress(e.Button);
            replay.PlayingEvent!.skipEvent();
            return;
        }
        if (replayService.ActiveIdentity is { } identity && replay.PlayingEvent is Event playing
            && (Config.ScreenshotKeys.JustPressed()
                || e.Button == SButton.MouseLeft && hudVisible && CameraBounds.Contains(Game1.getMouseX(true), Game1.getMouseY(true))))
        {
            theaterHud.Value.NotifyActivity();
            Helper.Input.SuppressActiveKeybinds(Config.ScreenshotKeys);
            Helper.Input.Suppress(e.Button);
            photos.Value.Request(identity, playing);
            return;
        }
        if (replay.PlayingEvent is not null
            && (Config.PauseSceneKeys.JustPressed()
                || e.Button == SButton.MouseLeft && hudVisible && PauseBounds.Contains(Game1.getMouseX(true), Game1.getMouseY(true))))
        {
            theaterHud.Value.NotifyActivity();
            if (Config.PauseSceneKeys.JustPressed())
                Helper.Input.SuppressActiveKeybinds(Config.PauseSceneKeys);
            Helper.Input.Suppress(e.Button);
            replay.ToggleScenePause();
            return;
        }
        if (Config.ReplaySpeedKeys.JustPressed() && replay.IsActive)
        {
            theaterHud.Value.NotifyActivity();
            Helper.Input.SuppressActiveKeybinds(Config.ReplaySpeedKeys);
            replay.CycleSpeed();
            return;
        }
        if (e.Button == SButton.MouseLeft && replay.IsActive && hudVisible && SpeedBounds.Contains(Game1.getMouseX(true), Game1.getMouseY(true)))
        {
            theaterHud.Value.NotifyActivity();
            Helper.Input.Suppress(e.Button);
            replay.CycleSpeed();
            return;
        }
        if (Game1.activeClickableMenu is CinemaDialogueBox cinema && cinema.HandleButton(e.Button))
        {
            Helper.Input.Suppress(e.Button);
            return;
        }
        if (replay.IsDirector && e.Button is SButton.MouseLeft or SButton.MouseRight or SButton.ControllerA
            or SButton.ControllerB or SButton.DPadUp or SButton.DPadDown or SButton.LeftThumbstickUp or SButton.LeftThumbstickDown
            or SButton.Up or SButton.Down
            or SButton.Enter or SButton.Space or SButton.Escape)
            replay.PlayerTakesOver();
        bool searchSelected = Game1.activeClickableMenu is IGallerySearchMenu { IsSearchSelected: true };
        if (GalleryUiRules.ShouldCloseFromShortcut(galleryPressed, searchSelected)
            && GalleryApplication.OwnsMenu(Game1.activeClickableMenu))
        {
            Helper.Input.SuppressActiveKeybinds(Config.GalleryKeys);
            application.Value.Close();
            Game1.playSound("bigDeSelect");
            return;
        }
        if (e.Button == SButton.ControllerB && Game1.activeClickableMenu is IGallerySearchMenu homeMenu)
        {
            Helper.Input.Suppress(e.Button);
            homeMenu.HandleControllerBack();
            return;
        }
        if (e.Button == SButton.ControllerB && GalleryApplication.OwnsMenu(Game1.activeClickableMenu))
        {
            Helper.Input.Suppress(e.Button);
            application.Value.Back();
            return;
        }
        // Keys typed into the field are hidden before they get here (GalleryTyping); this covers the rest, such as a
        // controller, or a key pressed in the same tick the field was selected.
        if (Game1.activeClickableMenu is IGallerySearchMenu { IsSearchSelected: true } home)
        {
            if (e.Button == SButton.Escape)
                home.DeselectSearch();
            else if (IsControllerNavigation(e.Button))
            {
                home.DeselectSearch();
                return;
            }
            if (e.Button is not SButton.MouseLeft and not SButton.MouseRight)
            {
                Helper.Input.Suppress(e.Button);
                return;
            }
        }
        if (e.Button is SButton.MouseLeft or SButton.ControllerA && Game1.activeClickableMenu is GameMenu gameMenu
            && gameMenu.GetCurrentPage() is CollectionsPage { letterviewerSubMenu: null } page)
        {
            Vector2 cursor = new(Game1.getMouseX(true), Game1.getMouseY(true));
            if (GetCollectionsButton().Contains(cursor))
            {
                Helper.Input.Suppress(e.Button);
                pendingOpen.Value = () =>
                {
                    gameMenu.currentTab = GameMenu.collectionsTab;
                    Game1.activeClickableMenu = gameMenu;
                    EnsureCollectionsControllerEntry();
                    page.currentlySnappedComponent = page.getComponentWithID(CollectionsGalleryComponentId);
                    if (Game1.options.snappyMenus && Game1.options.gamepadControls && page.currentlySnappedComponent is not null)
                        page.snapCursorToCurrentSnappedComponent();
                };
                return;
            }
        }
        if (e.Button == SButton.MouseLeft && Config.ShowSocialPageClueBadges && Context.IsWorldReady && !replay.IsActive
            && SocialPageBridge.TryInspectActiveMenu(out GameMenu badgeGameMenu, out SocialPage badgeSocialPage, out _)
            && SocialPageBridge.TryHitBadge(badgeSocialPage, GetSocialClues(badgeSocialPage), Game1.getMouseX(true), Game1.getMouseY(true), out string? badgeVillager))
        {
            Helper.Input.Suppress(e.Button);
            application.Value.OpenFromSocialPage(badgeVillager, SocialPageBridge.CreateRestoreCallback(badgeGameMenu, badgeSocialPage));
            return;
        }
        if (galleryPressed && Context.IsWorldReady && !replay.IsActive
            && SocialPageBridge.TryInspectActiveMenu(out GameMenu socialGameMenu, out SocialPage socialPage, out string? pointedVillager))
        {
            Helper.Input.SuppressActiveKeybinds(Config.GalleryKeys);
            Helper.Input.Suppress(e.Button);
            application.Value.OpenFromSocialPage(pointedVillager, SocialPageBridge.CreateRestoreCallback(socialGameMenu, socialPage));
            return;
        }
        if (!galleryPressed || !Context.IsWorldReady || !Context.IsPlayerFree || Game1.activeClickableMenu is not null)
            return;

        Helper.Input.SuppressActiveKeybinds(Config.GalleryKeys);
        application.Value.Open();
    }

    private void DrawChoiceHints(SpriteBatch batch, DialogueBox dialogue)
    {
        if (dialogue.responses is null || dialogue.responseCC is null) return;
        bool drawn = false;
        for (int i = 0; i < dialogue.responses.Length && i < dialogue.responseCC.Count; i++)
        {
            var response = dialogue.responses[i];
            if (response is null || dialogue.responseCC[i] is not { } component) continue;
            var npc = response as NPCDialogueResponse;
            string? id = npc?.id ?? response.responseKey;
            Rectangle row = component.bounds;
            if (!DirectorAutoResponder.IsVisibleRow(row)) continue;
            Point anchor = new(row.Right - 16, row.Center.Y - 13);
            if (!string.IsNullOrWhiteSpace(id) && id != "-1" && replay.OriginalDialogueAnswers.Contains(id))
            {
                var stamp = GalleryUiSkin.DrawPill(batch, anchor, 26, Helper.Translation.Get("replay.choice-original"),
                    UiPill.Wood, alignRight: true);
                anchor.X = stamp.Left - 8;
                drawn = true;
            }
            if (Config.ShowChoiceFriendshipHints && (npc?.friendshipChange ?? replay.TryGetStaticChoiceFriendship(id)) is int points && points != 0)
            {
                string key = points > 0 ? "replay.choice-friendship-gain" : "replay.choice-friendship-loss";
                GalleryUiSkin.DrawPill(batch, anchor, 26, Helper.Translation.Get(key, new { points }),
                    points > 0 ? UiPill.Amber : UiPill.Wood, alignRight: true);
                drawn = true;
            }
        }
        if (drawn) dialogue.drawMouse(batch);
    }

    private void OnRenderedActiveMenu(object? sender, RenderedActiveMenuEventArgs e)
    {
        if (replay.PlayingEvent is not null && !replay.ShouldHideSceneUi && !photos.Value.Pending
            && Game1.activeClickableMenu is DialogueBox dialogue && dialogue.GetChildMenu() == null
            && dialogue is not CinemaDialogueBox { Presenting: true }
            && !dialogue.transitioning && dialogue.safetyTimer <= 0
            && dialogue.characterIndexInDialogue >= (dialogue.getCurrentString()?.Length ?? 0) - 1)
        {
            replay.ObserveDirectorChoices(dialogue);
            if (dialogue.isQuestion) DrawChoiceHints(e.SpriteBatch, dialogue);
        }
        if (IsCollectionsPageOpen())
        {
            EnsureCollectionsControllerEntry();
            Rectangle button = GetCollectionsButton();
            Vector2 cursor = new(Game1.getMouseX(true), Game1.getMouseY(true));
            Color tint = button.Contains(cursor) ? new Color(255, 244, 207) : Color.White;
            e.SpriteBatch.Draw(Game1.mouseCursors, new Vector2(button.X, button.Bottom), new Rectangle(16, 368, 16, 16), tint,
                -MathHelper.PiOver2, Vector2.Zero, 4f, SpriteEffects.None, 1f);
            e.SpriteBatch.Draw(tabIcon, new Rectangle(button.Center.X - 24, button.Center.Y - 20, 52, 40), tint);
            if (button.Contains(cursor))
                GalleryDrawing.DrawHoverTextSafe(e.SpriteBatch, Helper.Translation.Get("menu.open"), Game1.smallFont);
            return;
        }

        if (Config.ShowSocialPageClueBadges && Context.IsWorldReady && !replay.IsActive
            && SocialPageBridge.TryInspectActiveMenu(out _, out SocialPage socialPage, out _))
        {
            DrawSocialPageClueBadges(e.SpriteBatch, socialPage);
        }
    }

    private void ShowMorningEncounterHintIfAny()
    {
        if (!Config.ShowMorningEncounterHint || !Context.IsWorldReady || Game1.player is null || replay.IsActive)
            return;
        try
        {
            GalleryCatalog cat = catalog.Get();
            CurrentStateSnapshot shared = RuntimeStateReader.Capture();
            var charNames = new GalleryCharacterNames(cat, Helper.Translation);
            List<string> availableVillagers = [];

            foreach (GalleryCharacter character in cat.Characters)
            {
                if (!character.IsMet && Game1.player.friendshipData?.ContainsKey(character.Name) != true)
                    continue;
                bool hasAvailable = false;
                foreach (GalleryEvent story in cat.HeartEventsFor(character.Name))
                {
                    if (GalleryConditionPresentation.Clue(story, cat, shared) == EncounterClue.AvailableToday)
                    {
                        hasAvailable = true;
                        break;
                    }
                }
                if (hasAvailable)
                    availableVillagers.Add(charNames.Get(character.Name));
            }

            string? message = SocialPageBridge.FormatMorningEncounterHint(
                availableVillagers,
                Helper.Translation.Get("clue.name-separator"),
                (key, args) => Helper.Translation.Get(key, args));
            if (!string.IsNullOrWhiteSpace(message))
                Game1.addHUDMessage(new HUDMessage(message, HUDMessage.newQuest_type));
        }
        catch (Exception error)
        {
            Monitor.Log($"Skipped morning encounter hint: {error.Message}", LogLevel.Debug);
        }
    }

    private IReadOnlyDictionary<string, EncounterClue> GetSocialClues(SocialPage socialPage)
    {
        SocialClueCache cache = socialClueCache.Value;
        int totalDays = Game1.Date?.TotalDays ?? -1;
        int timeBucket = Game1.timeOfDay / 10;
        string locationName = Game1.currentLocation?.NameOrUniqueName ?? "";
        int seenCount = Game1.player?.eventsSeen?.Count ?? 0;

        if (ReferenceEquals(cache.Page, socialPage)
            && cache.TotalDays == totalDays
            && cache.TimeBucket == timeBucket
            && cache.LocationName == locationName
            && cache.SeenCount == seenCount
            && cache.Clues is not null)
        {
            return cache.Clues;
        }

        Dictionary<string, EncounterClue> computed = new(StringComparer.Ordinal);
        try
        {
            GalleryCatalog cat = catalog.Get();
            CurrentStateSnapshot shared = RuntimeStateReader.Capture();
            foreach (GalleryCharacter character in cat.Characters)
            {
                if (!character.IsMet && Game1.player?.friendshipData?.ContainsKey(character.Name) != true)
                    continue;
                EncounterClue best = EncounterClue.None;
                foreach (GalleryEvent story in cat.HeartEventsFor(character.Name))
                {
                    EncounterClue c = GalleryConditionPresentation.Clue(story, cat, shared);
                    if (c > best)
                        best = c;
                    if (best == EncounterClue.AvailableToday)
                        break;
                }
                if (best != EncounterClue.None)
                    computed[character.Name] = best;
            }
        }
        catch (Exception error)
        {
            Monitor.Log($"Skipped SocialPage clue badge scan: {error.Message}", LogLevel.Debug);
        }

        cache.Page = socialPage;
        cache.TotalDays = totalDays;
        cache.TimeBucket = timeBucket;
        cache.LocationName = locationName;
        cache.SeenCount = seenCount;
        cache.Clues = computed;
        return computed;
    }

    private void DrawSocialPageClueBadges(SpriteBatch b, SocialPage socialPage)
    {
        IReadOnlyDictionary<string, EncounterClue> clues = GetSocialClues(socialPage);
        if (clues.Count == 0)
            return;
        if (!GalleryUiSkin.IsLoaded)
            GalleryUiSkin.Load(path => Helper.ModContent.Load<Texture2D>(path), msg => Monitor.Log(msg, LogLevel.Warn));

        IReadOnlyList<SocialPageBridge.VisibleSlotBadge> visible = SocialPageBridge.CollectVisibleBadges(socialPage, clues);
        if (visible.Count == 0)
            return;

        int mx = Game1.getMouseX(true), my = Game1.getMouseY(true);
        SocialPageBridge.VisibleSlotBadge? hovered = null;
        foreach (SocialPageBridge.VisibleSlotBadge item in visible)
        {
            bool isHover = item.BadgeBounds.Contains(mx, my);
            Rectangle drawRect = isHover ? GalleryDrawing.Inset(item.BadgeBounds, -2, -2) : item.BadgeBounds;
            GalleryUiSkin.DrawBadge(b,
                item.Clue == EncounterClue.AvailableToday ? UiBadge.AvailableToday : UiBadge.ClueReady,
                drawRect);
            if (isHover)
                hovered = item;
        }

        if (hovered is { } hit)
        {
            string keyLabel = Config.GalleryKeys.ToString();
            string tipKey = hit.Clue == EncounterClue.AvailableToday ? "clue.social-badge-available" : "clue.social-badge-ready";
            string tip = Helper.Translation.Get(tipKey, new { name = hit.DisplayName, key = keyLabel });
            GalleryDrawing.DrawHoverTextSafe(b,
                GalleryDrawing.ParseTextSafe(tip, Game1.smallFont, Math.Max(200, Math.Min(520, Game1.uiViewport.Width - 80))),
                Game1.smallFont);
            socialPage.drawMouse(b);
        }
    }

    private static bool IsCollectionsPageOpen()
        => Game1.activeClickableMenu is GameMenu menu
            && menu.GetCurrentPage() is CollectionsPage { letterviewerSubMenu: null };

    private static Rectangle GetCollectionsButton()
    {
        if (Game1.activeClickableMenu is not GameMenu menu || menu.GetCurrentPage() is not CollectionsPage page || page.sideTabs.Count == 0)
            return Rectangle.Empty;
        int x = page.sideTabs.Values.Min(tab => tab.bounds.X);
        int y = page.sideTabs.Values.Max(tab => tab.bounds.Bottom);
        return new Rectangle(x, y, 64, 64);
    }

    private static void EnsureCollectionsControllerEntry()
    {
        if (Game1.activeClickableMenu is not GameMenu menu || menu.GetCurrentPage() is not CollectionsPage page
            || page.sideTabs.Count == 0 || page.allClickableComponents is null)
            return;
        Rectangle bounds = GetCollectionsButton();
        ClickableComponent? component = page.allClickableComponents.FirstOrDefault(value => value.myID == CollectionsGalleryComponentId);
        ClickableTextureComponent previous = page.sideTabs.Values.MaxBy(value => value.bounds.Y)!;
        previous.downNeighborID = CollectionsGalleryComponentId;
        if (component is null)
        {
            component = new ClickableComponent(bounds, "gallery")
            {
                myID = CollectionsGalleryComponentId,
                upNeighborID = previous.myID,
                rightNeighborID = 0
            };
            page.allClickableComponents.Add(component);
        }
        else
            component.bounds = bounds;
    }

    private static bool IsControllerNavigation(SButton button) => button is
        SButton.DPadUp or SButton.DPadDown or SButton.DPadLeft or SButton.DPadRight
        or SButton.LeftThumbstickUp or SButton.LeftThumbstickDown or SButton.LeftThumbstickLeft or SButton.LeftThumbstickRight;

    private static bool IsMenuButton(SButton button)
        => button is SButton.ControllerStart or SButton.ControllerY
            || Game1.options?.menuButton?.Any(binding => binding.ToSButton() == button) == true;

    private bool IsPendingChordModifier(SButton button)
        => button is SButton.LeftShift or SButton.RightShift or SButton.LeftControl or SButton.RightControl or SButton.LeftAlt or SButton.RightAlt
            && (Config.ScreenshotKeys.Keybinds.Any(kb => kb.Buttons.Length > 1 && kb.Buttons.Contains(button))
                || Config.PauseSceneKeys.Keybinds.Any(kb => kb.Buttons.Length > 1 && kb.Buttons.Contains(button)));

    private void DrawReplayControls(SpriteBatch b, float alpha)
    {
        Rectangle speedButton = GetReplaySpeedButton();
        int mouseX = Game1.getMouseX(true), mouseY = Game1.getMouseY(true);
        bool speedHot = speedButton.Contains(mouseX, mouseY);
        DrawHudSpeedButton(b, speedButton, Helper.Translation.Get("replay.speed", new { speed = replay.SpeedMultiplier }), speedHot, alpha);
        string? hoverText = null;
        if (replay.PlayingEvent is not null)
        {
            Rectangle pause = GetPauseSceneButton();
            bool pauseHot = pause.Contains(mouseX, mouseY);
            GalleryUiSkin.DrawWoodButton(b, pause, "", pauseHot ? UiButtonState.Hover : UiButtonState.Normal, alpha);
            if (GalleryUiSkin.HasHudIcons)
            {
                GalleryUiSkin.DrawHudIcon(b, UiHudIcon.Pause, new Rectangle(pause.Center.X - 15, pause.Center.Y - 15, 30, 30), Color.White * alpha);
            }
            else
            {
                Color barColor = Game1.textColor * alpha;
                b.Draw(Game1.staminaRect, new Rectangle(pause.X + 19, pause.Y + 14, 6, 20), barColor);
                b.Draw(Game1.staminaRect, new Rectangle(pause.X + 31, pause.Y + 14, 6, 20), barColor);
            }
            if (pauseHot)
                hoverText = Helper.Translation.Get("replay.pause-scene");

            if (replayService.ActiveIdentity is not null)
            {
                Rectangle camera = GetScreenshotButton();
                bool camHot = camera.Contains(mouseX, mouseY);
                bool pending = photos.Value.Pending;
                GalleryUiSkin.DrawWoodButton(b, camera, "",
                    pending ? UiButtonState.Disabled : camHot ? UiButtonState.Hover : UiButtonState.Normal, alpha);
                GalleryUiSkin.DrawHudIcon(b, UiHudIcon.Camera, new Rectangle(camera.Center.X - 15, camera.Center.Y - 15, 30, 30),
                    (pending ? Color.LightGray : Color.White) * alpha);
                if (camHot)
                    hoverText = Helper.Translation.Get("photo.capture");
            }
        }
        DrawReplayBgmPill(b, speedButton.Right, speedButton.Bottom + 8, alpha);
        if (hoverText is not null && alpha > 0.5f)
            GalleryDrawing.DrawHoverTextSafe(b, hoverText, Game1.smallFont);
    }

    private void DrawReplayBgmPill(SpriteBatch b, int rightX, int topY, float alpha)
    {
        if (GalleryMusicNames.ResolveActiveReplayTitle(replay.StaticMusicCue) is not { Length: > 0 } bgmTitle)
            return;

        string rawLabel = Helper.Translation.Get("replay.bgm", new { bgm = bgmTitle });
        bool hasNoteIcon = GalleryUiSkin.HasHudIcons;
        string cleanLabel = rawLabel.Trim();
        if (!hasNoteIcon && !cleanLabel.StartsWith("BGM:", StringComparison.OrdinalIgnoreCase))
            cleanLabel = "BGM: " + cleanLabel;
        int iconSpace = hasNoteIcon ? 26 : 0;
        int maxLabelWidth = Math.Max(180, Math.Min(420, Game1.uiViewport.Width - 80));
        string safeLabel = GalleryDrawing.SanitizeForFont(Game1.smallFont, cleanLabel);
        string fitted = GalleryTextFit.Ellipsize(safeLabel, maxLabelWidth - 28 - iconSpace, value => GalleryDrawing.MeasureStringSafe(Game1.smallFont, value).X);
        Vector2 textSize = GalleryDrawing.MeasureStringSafe(Game1.smallFont, fitted);
        int pillWidth = Math.Min(maxLabelWidth, (int)Math.Ceiling(textSize.X) + 28 + iconSpace);
        Rectangle bgmBounds = new(rightX - pillWidth, topY, pillWidth, 38);
        b.Draw(Game1.fadeToBlackRect, bgmBounds, new Color(36, 24, 16) * (0.76f * alpha));
        int textX = bgmBounds.X + 12;
        if (hasNoteIcon)
        {
            GalleryUiSkin.DrawHudIcon(b, UiHudIcon.Music, new Rectangle(textX, bgmBounds.Center.Y - 11, 22, 22), Color.Wheat * alpha);
            textX += 26;
        }
        GalleryDrawing.DrawStringSafe(b, Game1.smallFont, fitted,
            new Vector2(textX, bgmBounds.Center.Y - textSize.Y / 2f), Color.Wheat * alpha);
    }

    private static void DrawHudSpeedButton(SpriteBatch b, Rectangle bounds, string text, bool hot, float alpha)
    {
        GalleryUiSkin.DrawWoodButton(b, bounds, "", hot ? UiButtonState.Hover : UiButtonState.Normal, alpha);
        bool hasIcon = GalleryUiSkin.HasHudIcons;
        int iconSize = hasIcon ? 24 : 0;
        float scale = Math.Min(0.86f, (bounds.Height - 14f) / Game1.smallFont.LineSpacing);
        int innerWidth = bounds.Width - 32;
        string safeText = GalleryDrawing.SanitizeForFont(Game1.smallFont, text);
        string fitted = GalleryTextFit.Ellipsize(safeText, Math.Max(24, innerWidth - (hasIcon ? iconSize + 6 : 0)) / scale, s => GalleryDrawing.MeasureStringSafe(Game1.smallFont, s).X);
        Vector2 size = GalleryDrawing.MeasureStringSafe(Game1.smallFont, fitted) * scale;
        int totalW = (hasIcon ? iconSize + 6 : 0) + (int)Math.Ceiling(size.X);
        int startX = bounds.Center.X - totalW / 2;
        if (hasIcon)
        {
            GalleryUiSkin.DrawHudIcon(b, UiHudIcon.FastForward, new Rectangle(startX, bounds.Center.Y - iconSize / 2, iconSize, iconSize), Color.White * alpha);
            startX += iconSize + 6;
        }
        GalleryDrawing.DrawStringSafe(b, Game1.smallFont, fitted, new Vector2(startX, bounds.Center.Y - size.Y / 2f),
            new Color(62, 32, 12) * alpha, 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
    }

    private static Rectangle GetReplaySpeedButton() => new(Game1.uiViewport.Width - 212, 24, 172, 48);
    private static Rectangle GetPauseSceneButton() => new(Game1.uiViewport.Width - 280, 24, 56, 48);
    private static Rectangle GetScreenshotButton() => new(Game1.uiViewport.Width - 348, 24, 56, 48);

    // Split-screen players share the host's save data; the main player keeps the original key.
    private static string UnlockKey => Context.IsMainPlayer ? SaveDataKey : SaveDataKey + "-" + Game1.player.UniqueMultiplayerID;

    private bool ReadUnlock()
    {
        // A remote farmhand can't read the host's save data (SMAPI throws), so its unlock lasts for this session only.
        if (!Context.IsOnHostComputer) return false;
        try { return Helper.Data.ReadSaveData<GallerySaveData>(UnlockKey)?.UnlockAll == true; }
        catch (InvalidOperationException error)
        {
            Monitor.Log($"The unlock choice can't be read from this save; it applies to this session only. {error.Message}", LogLevel.Debug);
            return false;
        }
    }

    private void ToggleUnlock()
    {
        if (!Context.IsWorldReady || replay.IsActive) return;
        unlockAll.Value = !unlockAll.Value;
        if (!Context.IsOnHostComputer) return;
        try { Helper.Data.WriteSaveData(UnlockKey, new GallerySaveData { UnlockAll = unlockAll.Value }); }
        catch (InvalidOperationException error)
        {
            Monitor.Log($"The unlock choice can't be saved to this save; it applies to this session only. {error.Message}", LogLevel.Debug);
        }
    }

    private void RegisterGmcm()
    {
        IGenericModConfigMenuApi? gmcm = Helper.ModRegistry.GetApi<IGenericModConfigMenuApi>("spacechase0.GenericModConfigMenu");
        if (gmcm is null)
        {
            Monitor.Log("未检测到 Generic Mod Config Menu；仍可直接编辑 config.json。", LogLevel.Debug);
            return;
        }

        gmcm.Register(ModManifest, () => Config = new ModConfig(), () =>
        {
            Config.NormalizeCinema();
            Helper.WriteConfig(Config);
        });
        gmcm.AddTextOption(ModManifest, () => Config.ScenicRotationMode, value => Config.ScenicRotationMode = value,
            () => Helper.Translation.Get("config.scenic-mode.name"), () => Helper.Translation.Get("config.scenic-mode.tooltip"),
            ScenicWindowRules.Modes, value => Helper.Translation.Get("config.scenic-mode." + (value switch
            {
                "SmartAffinity" => "smart-affinity", "NatureOnly" => "nature-only", "FestivalOnly" => "festival-only",
                "CustomOnly" => "custom-only", _ => "random"
            })));
        gmcm.AddBoolOption(ModManifest, () => Config.AutoCaptureMemories, value => Config.AutoCaptureMemories = value,
            () => Helper.Translation.Get("config.auto-photo.name"), () => Helper.Translation.Get("config.auto-photo.tooltip"));
        gmcm.AddBoolOption(ModManifest, () => Config.ShowMorningEncounterHint, value => Config.ShowMorningEncounterHint = value,
            () => Helper.Translation.Get("config.morning-hint.name"), () => Helper.Translation.Get("config.morning-hint.tooltip"));
        gmcm.AddBoolOption(ModManifest, () => Config.ShowSocialPageClueBadges, value => Config.ShowSocialPageClueBadges = value,
            () => Helper.Translation.Get("config.social-badge.name"), () => Helper.Translation.Get("config.social-badge.tooltip"));
        gmcm.AddBoolOption(ModManifest, () => Config.AutoAdvanceDialogue, value => Config.AutoAdvanceDialogue = value,
            () => Helper.Translation.Get("config.auto-dialogue.name"), () => Helper.Translation.Get("config.auto-dialogue.tooltip"));
        gmcm.AddBoolOption(ModManifest, () => Config.EnableOrdinaryEventReplay, value => Config.EnableOrdinaryEventReplay = value,
            () => Helper.Translation.Get("config.ordinary-replay.name"), () => Helper.Translation.Get("config.ordinary-replay.tooltip"));
        gmcm.AddBoolOption(ModManifest, () => Config.ShowControllerEvents, value => Config.ShowControllerEvents = value,
            () => Helper.Translation.Get("config.show-controller.name"), () => Helper.Translation.Get("config.show-controller.tooltip"));
        gmcm.AddKeybindList(ModManifest, () => Config.GalleryKeys, value => Config.GalleryKeys = value,
            () => Helper.Translation.Get("config.key.name"), () => Helper.Translation.Get("config.key.tooltip"));
        gmcm.AddKeybindList(ModManifest, () => Config.ReplaySpeedKeys, value => Config.ReplaySpeedKeys = value,
            () => Helper.Translation.Get("config.speed-key.name"), () => Helper.Translation.Get("config.speed-key.tooltip"));
        gmcm.AddKeybindList(ModManifest, () => Config.ScreenshotKeys, value => Config.ScreenshotKeys = value,
            () => Helper.Translation.Get("config.photo-key.name"), () => Helper.Translation.Get("config.photo-key.tooltip"));
        gmcm.AddKeybindList(ModManifest, () => Config.PauseSceneKeys, value => Config.PauseSceneKeys = value,
            () => Helper.Translation.Get("config.pause-key.name"), () => Helper.Translation.Get("config.pause-key.tooltip"));
        gmcm.AddTextOption(ModManifest, () => Config.ReplayPortraitMode, value => Config.ReplayPortraitMode = value,
            () => Helper.Translation.Get("config.replay-portrait.name"), () => Helper.Translation.Get("config.replay-portrait.tooltip"),
            [ReplayPortraitRules.Modded, ReplayPortraitRules.Vanilla],
            value => Helper.Translation.Get(value == ReplayPortraitRules.Vanilla ? "config.replay-portrait.vanilla" : "config.replay-portrait.modded"));
        gmcm.AddBoolOption(ModManifest, () => Config.HideReplayControlsOnStart, value => Config.HideReplayControlsOnStart = value,
            () => Helper.Translation.Get("config.hide-replay-controls.name"), () => Helper.Translation.Get("config.hide-replay-controls.tooltip"));
        gmcm.AddBoolOption(ModManifest, () => Config.ShowChoiceFriendshipHints, value => Config.ShowChoiceFriendshipHints = value,
            () => Helper.Translation.Get("config.choice-hints.name"), () => Helper.Translation.Get("config.choice-hints.tooltip"));
        gmcm.AddBoolOption(ModManifest, () => Config.ShowRollbackWarning, value => Config.ShowRollbackWarning = value,
            () => Helper.Translation.Get("config.warning.name"), () => Helper.Translation.Get("config.warning.tooltip"));
        gmcm.AddBoolOption(ModManifest, () => Config.DebugDiagnostics, value => { Config.DebugDiagnostics = value; catalog.Invalidate(); },
            () => Helper.Translation.Get("config.debug.name"),
            () => Helper.Translation.Get("config.debug.tooltip", new { path = GalleryDiagnostics.DirectoryPath }));
        RegisterCinemaConfig(gmcm);
        Monitor.Log("GMCM 配置已注册。", LogLevel.Debug);
    }

    private sealed class GallerySaveData
    {
        public bool UnlockAll { get; set; }
    }

    private sealed class SocialClueCache
    {
        internal SocialPage? Page;
        internal int TotalDays = -1;
        internal int TimeBucket = -1;
        internal string LocationName = "";
        internal int SeenCount = -1;
        internal IReadOnlyDictionary<string, EncounterClue>? Clues;

        internal void Invalidate()
        {
            Page = null;
            Clues = null;
        }
    }
}
