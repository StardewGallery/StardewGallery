using System.Collections;
using System.Reflection;
using System.Runtime.Serialization;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using StardewModdingAPI;
using StardewValley;
using StardewValley.BellsAndWhistles;
using StardewValley.Menus;
using StardewValley.Locations;
using StardewValley.Network;

/// <summary>
/// Non-destructive Stage 4 runtime checks against 1.6.15 <c>Stardew Valley.dll</c> and built <c>StardewGallery.dll</c>:
/// standing idle character sprite, real <see cref="GameMenu"/> / <see cref="SocialPage"/> hotkey context shortcut and
/// seamless scroll/focus restoration (zero UI injection), three-ribbon book switching, whole-page book turning with
/// <c>shwip</c> sound and focus/page persistence, pinned spouse Wedding Memento card in <c>GalleryCharacterMenu</c>,
/// inline <c>EncounterOnly</c> filter in <c>GalleryQueryMenu</c>, and <c>GalleryMomentsMenu</c> Polaroid showcase.
/// Uses <c>InMemoryStorageFileSystem</c> exclusively; never creates or deletes temporary disk directories.
/// </summary>
internal static class Stage4RuntimeChecks
{
    private const BindingFlags Flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
    private static Assembly mod = null!;
    private static int assertions;
    private static Point cursor;
    private static IClickableMenu? activeMenuField;
    private static object? currentCatalogFixture;
    private static readonly List<string> playedSounds = [];

    internal static void Run(Assembly modAssembly, string gameDirectory)
    {
        mod = modAssembly;
        assertions = 0;
        playedSounds.Clear();
        var harmony = new Harmony("Gallery.Stage4RuntimeChecks");
        try
        {
            Game1.game1 = (Game1)FormatterServices.GetUninitializedObject(typeof(Game1));
            Game1.options = (Options)FormatterServices.GetUninitializedObject(typeof(Options));
            Game1.options.gamepadControls = true;
            Game1.options.snappyMenus = true;
            foreach (FieldInfo field in typeof(Options).GetFields(Flags).Where(f => f.FieldType == typeof(InputButton[])))
                field.SetValue(Game1.options, Array.Empty<InputButton>());
            Game1.options.actionButton = [new InputButton(Keys.X)];
            Game1.options.useToolButton = [new InputButton(Keys.C)];
            Game1.uiViewport = new xTile.Dimensions.Rectangle(0, 0, 1920, 1080);

            var smallFont = (SpriteFont)FormatterServices.GetUninitializedObject(typeof(SpriteFont));
            smallFont.LineSpacing = 32;
            Game1.smallFont = smallFont;
            Game1.dialogueFont = smallFont;

            PropertyInfo dispatcherProp = typeof(Game1).GetProperty("keyboardDispatcher", Flags)!;
            dispatcherProp.SetValue(null, FormatterServices.GetUninitializedObject(dispatcherProp.PropertyType));
            GameRunner.instance = (GameRunner)FormatterServices.GetUninitializedObject(typeof(GameRunner));
            GameRunner.instance.gameInstances = [Game1.game1];
            Game1.content = new LocalizedContentManager(new GameServiceContainer(), Path.Combine(gameDirectory, "Content"));
            typeof(Game1).GetField("multiplayer", Flags)?.SetValue(null, new Multiplayer());
            typeof(Game1).GetField("_locations", Flags)?.SetValue(Game1.game1, new List<GameLocation>());

            foreach (MethodInfo m in new[]
            {
                typeof(PlayerStatusList).GetMethod("AddSpriteDefinition", Flags)!,
                typeof(Farmer).GetMethod("farmerInit", Flags)!,
                typeof(AnimatedSprite).GetMethod("LoadTexture", Flags)!
            })
                harmony.Patch(m, prefix: new HarmonyMethod(typeof(Stage4RuntimeChecks), nameof(SkipVoid)));

            harmony.Patch(typeof(SpriteFont).GetMethod("MeasureString", [typeof(string)])!,
                prefix: new HarmonyMethod(typeof(Stage4RuntimeChecks), nameof(MeasureFakeString)));
            foreach (MethodInfo parse in typeof(Game1).GetMethods(Flags).Where(m => m.Name == "parseText"))
                harmony.Patch(parse, prefix: new HarmonyMethod(typeof(Stage4RuntimeChecks), nameof(IdentityParseText)));
            foreach (MethodInfo sound in typeof(Game1).GetMethods(Flags).Where(m => m.Name == "playSound"))
                harmony.Patch(sound, prefix: new HarmonyMethod(typeof(Stage4RuntimeChecks), nameof(RecordSound)));

            harmony.Patch(typeof(Game1).GetProperty("activeClickableMenu", Flags)!.GetMethod!,
                prefix: new HarmonyMethod(typeof(Stage4RuntimeChecks), nameof(GetActiveMenu)));
            harmony.Patch(typeof(Game1).GetProperty("activeClickableMenu", Flags)!.SetMethod!,
                prefix: new HarmonyMethod(typeof(Stage4RuntimeChecks), nameof(SetActiveMenu)));
            harmony.Patch(typeof(Context).GetProperty("IsWorldReady", Flags)!.GetMethod!,
                prefix: new HarmonyMethod(typeof(Stage4RuntimeChecks), nameof(ReturnTrue)));
            harmony.Patch(typeof(Game1).GetMethod("getMouseX", [typeof(bool)])!,
                prefix: new HarmonyMethod(typeof(Stage4RuntimeChecks), nameof(GetMouseX)));
            harmony.Patch(typeof(Game1).GetMethod("getMouseY", [typeof(bool)])!,
                prefix: new HarmonyMethod(typeof(Stage4RuntimeChecks), nameof(GetMouseY)));
            harmony.Patch(typeof(IClickableMenu).GetMethod("snapCursorToCurrentSnappedComponent", Flags)!,
                prefix: new HarmonyMethod(typeof(Stage4RuntimeChecks), nameof(SnapCursor)));
            harmony.Patch(typeof(SocialPage).GetMethod("snapCursorToCurrentSnappedComponent", Flags)!,
                prefix: new HarmonyMethod(typeof(Stage4RuntimeChecks), nameof(SnapCursor)));
            harmony.Patch(Type("GalleryTextBox").GetConstructors(Flags).Single(c => !c.IsStatic),
                prefix: new HarmonyMethod(typeof(Stage4RuntimeChecks), nameof(SkipVoid)));
            harmony.Patch(Type("GalleryCharacterNames").GetConstructors(Flags).Single(c => !c.IsStatic),
                prefix: new HarmonyMethod(typeof(Stage4RuntimeChecks), nameof(InitCharacterNames)));
            harmony.Patch(Type("GalleryCatalogCache").GetMethod("Get", Flags)!,
                prefix: new HarmonyMethod(typeof(Stage4RuntimeChecks), nameof(GetCatalogFixture)));
            harmony.Patch(Type("GalleryConditionPresentation").GetMethod("Build", Flags)!,
                prefix: new HarmonyMethod(typeof(Stage4RuntimeChecks), nameof(EmptyConditions)));

            Farmer player = new() { UniqueMultiplayerID = 9001L, Name = "Tester", stats = new Stats() };
            player.eventsSeen.Add("90101");
            typeof(Game1).GetProperty("player", Flags)!.SetValue(null, player);

            VerifyChronicleObserver(player);
            VerifyJukeboxAudio(player);
            VerifyDetailReplayAccessAvoidsCatalogRebuild(player);
            VerifyStandingIdleSprite();
            VerifyHomeKeyboardNavigationWithoutGamepad();
            VerifySocialPageShortcutAndSeamlessReturn();
            foreach (bool snappy in new[] { true, false })
            {
                Game1.options.snappyMenus = snappy;
                VerifyBookSpreadsPaginationAndMoments(snappy);
                VerifyControllerStoryIsReadOnly(snappy);
                VerifyDirectorNotebook(snappy);
            }
            VerifyMineAndRecoveryGuards(harmony);
        }
        catch (Exception error)
        {
            Console.Error.WriteLine(error);
            throw;
        }
        finally
        {
            harmony.UnpatchAll(harmony.Id);
            activeMenuField = null;
        }

        Console.WriteLine($"Stage 4 runtime checks passed ({assertions} assertions).");
    }

    private static void VerifyChronicleObserver(Farmer player)
    {
        var observer = New("StoryChronicleObserver", "chronicle-test", (Action<string>)(_ => { }), New("InMemoryStorageFileSystem"));
        Call(observer, "OnSaveLoaded", player);
        var store = Get(observer, "Store")!;
        Check(Call(store, "TryGet", "90101") is null, "reading a save never dates its old memories");
        Game1.year = 2;
        Game1.dayOfMonth = 12;
        player.eventsSeen.Add("chronicle-natural");
        Call(observer, "Update", player, false);
        object date = Call(store, "TryGet", "chronicle-natural")!;
        Check(Equals(Get(date, "Year"), 2) && Equals(Get(date, "DayOfMonth"), 12)
            && Equals(Get(date, "Season"), Game1.currentSeason), "natural event records actual farm date");
        player.eventsSeen.Add("chronicle-replay");
        Call(observer, "Update", player, true);
        player.eventsSeen.Add("chronicle-restore");
        Call(observer, "Update", player, false);
        Call(observer, "Update", player, false);
        Check(Call(store, "TryGet", "chronicle-replay") is null && Call(store, "TryGet", "chronicle-restore") is null,
            "replay and restore tick never create memories");

        // P2 regression: a single transient IO failure must preserve the first-observed date and retry on recovery.
        object innerFs = New("InMemoryStorageFileSystem");
        object flakyFs = typeof(DispatchProxy).GetMethods()
            .Single(m => m.Name == "Create" && m.IsGenericMethodDefinition && m.GetParameters().Length == 0)
            .MakeGenericMethod(Type("IStorageFileSystem"), typeof(FlakyStorageProxy))
            .Invoke(null, null)!;
        var flakyProbe = (FlakyStorageProxy)flakyFs;
        flakyProbe.Inner = innerFs;
        flakyProbe.FailNextWrites = 1;
        var retryObserver = New("StoryChronicleObserver", "chronicle-retry-test", (Action<string>)(_ => { }), flakyFs);
        Call(retryObserver, "OnSaveLoaded", player);
        var retryStore = Get(retryObserver, "Store")!;
        Game1.year = 2;
        Game1.dayOfMonth = 12;
        player.eventsSeen.Add("chronicle-transient");
        Call(retryObserver, "Update", player, false);
        Check(Call(retryStore, "TryGet", "chronicle-transient") is null, "transient IO error leaves chronicle unwritten");
        Game1.dayOfMonth = 15;
        Call(retryObserver, "Update", player, true);
        Call(retryObserver, "Update", player, false);
        Call(retryObserver, "Update", player, false);
        object retried = Call(retryStore, "TryGet", "chronicle-transient")!;
        Check(retried is not null && Equals(Get(retried, "Year"), 2) && Equals(Get(retried, "DayOfMonth"), 12),
            "retry after transient IO error and replay preserves original first-seen date");

        player.eventsSeen.Add("chronicle-latest");
        Call(retryObserver, "Update", player, false);
        Call(retryObserver, "OnSaveLoaded", player);
        retryStore = Get(retryObserver, "Store")!;
        flakyProbe.FailNextReads = 1;
        Game1.dayOfMonth = 16;
        player.eventsSeen.Add("chronicle-locked");
        Call(retryObserver, "Update", player, false);
        Game1.dayOfMonth = 18;
        Call(retryObserver, "Update", player, false);
        Check(Call(retryStore, "TryGet", "chronicle-latest") is not null
            && Equals(Get(Call(retryStore, "TryGet", "chronicle-locked")!, "DayOfMonth"), 16),
            "A first-read sharing violation preserves the newest entry and first observation date across a day change");

        foreach (string id in new[] { "chronicle-natural", "chronicle-replay", "chronicle-restore", "chronicle-transient",
            "chronicle-latest", "chronicle-locked" }) player.eventsSeen.Remove(id);
    }

    private static void VerifyJukeboxAudio(Farmer player)
    {
        var controller = New("GalleryJukeboxController");
        object identity = New("EventIdentity", "Data/Events/Town", "audio");
        var oldSong = Game1.currentSong;
        var oldBank = Game1.soundBank;
        var oldCategory = Game1.musicCategory;
        float oldVolume = Game1.musicPlayerVolume, oldSetting = Game1.options.musicVolumeLevel;
        var preview = DispatchProxy.Create<ICue, JukeboxAudioProbe>();
        var ambient = DispatchProxy.Create<ICue, JukeboxAudioProbe>();
        var category = DispatchProxy.Create<StardewValley.Audio.IAudioCategory, JukeboxAudioProbe>();
        var bank = DispatchProxy.Create<ISoundBank, FakeProxy>();
        var previewProbe = (JukeboxAudioProbe)(object)preview;
        var ambientProbe = (JukeboxAudioProbe)(object)ambient;
        var volumeProbe = (JukeboxAudioProbe)(object)category;
        try
        {
            Game1.soundBank = bank;
            Game1.musicCategory = category;
            Game1.currentSong = null;
            Game1.musicPlayerVolume = 0f;
            Game1.options.musicVolumeLevel = 0.65f;
            previewProbe.CueName = "musicboxsong_actual";
            ((FakeProxy)(object)bank).Values["GetCue"] = preview;
            player.songsHeard.Add("preexisting-song");
            player.songsHeard.Add("already-heard-cue");
            Check(Equals(Call(controller, "Toggle", identity, "musicboxsong"), true) && previewProbe.Playing
                && volumeProbe.Volume == 0.65f, "silent room previews at the player's music volume");
            Game1.options.musicVolumeLevel = 0f;
            Call(controller, "UpdateTick", identity);
            Check(volumeProbe.Volume == 0f, "preview respects muted player settings");
            player.songsHeard.Add("musicboxsong");
            player.songsHeard.Add("musicboxsong_actual");
            player.songsHeard.Add("concurrent-unlocked-song");
            previewProbe.Playing = false;
            Call(controller, "UpdateTick", identity);
            Check(volumeProbe.Volume == 0f && !player.songsHeard.Contains("musicboxsong")
                && !player.songsHeard.Contains("musicboxsong_actual")
                && player.songsHeard.Contains("concurrent-unlocked-song")
                && player.songsHeard.Contains("preexisting-song") && previewProbe.Stops == 1,
                "natural completion removes only the previewed cue while keeping concurrently unlocked and pre-existing songs");

            previewProbe.CueName = "already-heard-cue";
            Call(controller, "Toggle", identity, "already-heard-cue");
            Call(controller, "StopAndRestore");
            Check(player.songsHeard.Contains("already-heard-cue"),
                "stopping a preview never removes a song the player had already heard before previewing");

            previewProbe.CueName = "musicboxsong";
            Game1.currentSong = ambient;
            Game1.musicPlayerVolume = 0.35f;
            ambientProbe.Playing = true;
            Call(controller, "Toggle", identity, "musicboxsong");
            Check(ambientProbe.Paused && previewProbe.Playing, "independent preview pauses the ambient cue");
            Call(controller, "StopAndRestore");
            Call(controller, "StopAndRestore");
            Check(ambientProbe.Playing && ambientProbe.Resumes == 1 && previewProbe.Stops == 3
                && volumeProbe.Volume == 0.35f, "repeated stop resumes the original cue and restores volume once");
            Game1.soundBank = null;
            Check(Equals(Call(controller, "Toggle", identity, "missing"), false) && ambientProbe.Playing,
                "unavailable audio leaves ambient playback intact");
        }
        finally
        {
            Call(controller, "StopAndRestore");
            foreach (string id in new[] { "preexisting-song", "already-heard-cue", "musicboxsong", "musicboxsong_actual", "concurrent-unlocked-song" })
                player.songsHeard.Remove(id);
            Game1.currentSong = oldSong;
            Game1.soundBank = oldBank;
            Game1.musicCategory = oldCategory;
            Game1.musicPlayerVolume = oldVolume;
            Game1.options.musicVolumeLevel = oldSetting;
        }
    }

    /// <summary>P2 regression: detail-page ReplayAccess reuses the session catalog snapshot instead of calling catalog.Get().</summary>
    private static void VerifyDetailReplayAccessAvoidsCatalogRebuild(Farmer player)
    {
        object seenPeer = MakeGalleryEvent("p-seen", "Town", "p-seen/f Abigail 500", "Abigail", 500);
        object unseenPeer = MakeGalleryEvent("p-unseen", "Town", "p-unseen/f Abigail 500", "Abigail", 500);
        player.eventsSeen.Add("p-seen");
        try
        {
            Type galleryEventType = Type("GalleryEvent");
            Array eventsArray = Array.CreateInstance(galleryEventType, 2);
            eventsArray.SetValue(seenPeer, 0);
            eventsArray.SetValue(unseenPeer, 1);
            Array charsArray = Array.CreateInstance(Type("GalleryCharacter"), 0);
            Array excludedArray = Array.CreateInstance(galleryEventType, 0);
            object catalogSnapshot = New("GalleryCatalog", charsArray, eventsArray, excludedArray);
            var parallelGroups = (IDictionary)Activator.CreateInstance(
                typeof(Dictionary<,>).MakeGenericType(Type("EventIdentity"), typeof(string)))!;
            parallelGroups.Add(Get(Get(seenPeer, "Resolved")!, "Identity")!, "group-1");
            parallelGroups.Add(Get(Get(unseenPeer, "Resolved")!, "Identity")!, "group-1");
            Set(catalogSnapshot, "ParallelGroups", parallelGroups);

            int fallbackCalls = 0;
            var eventParam = System.Linq.Expressions.Expression.Parameter(galleryEventType, "entry");
            Func<bool> countFallback = () => { fallbackCalls++; return false; };
            Delegate fallback = System.Linq.Expressions.Expression.Lambda(
                typeof(Func<,>).MakeGenericType(galleryEventType, typeof(bool)),
                System.Linq.Expressions.Expression.Invoke(System.Linq.Expressions.Expression.Constant(countFallback)),
                eventParam).Compile();

            IModHelper helper = DispatchProxy.Create<IModHelper, FakeProxy>();
            IMonitor monitor = DispatchProxy.Create<IMonitor, FakeProxy>();
            object coordinator = FormatterServices.GetUninitializedObject(Type("ReplayCoordinator"));
            object replayService = New("ReplayService", helper, monitor, coordinator,
                (Func<bool>)(() => true), (Func<bool>)(() => false), (Func<bool>)(() => false), (Func<bool>)(() => false), fallback);

            object accessWithSnapshot = Call(replayService, "Access", unseenPeer, catalogSnapshot)!;
            Check(fallbackCalls == 0 && Equals(Get(accessWithSnapshot, "ReasonKey"), "replay.no-save-file"),
                "ReplayService.Access(entry, snapshot) resolves parallel branch unlock from the session snapshot without calling fallback");

            object seenAccess = Call(replayService, "Access", seenPeer)!;
            Check(fallbackCalls == 0 && Equals(Get(seenAccess, "ReasonKey"), "replay.no-save-file"),
                "ReplayService.Access short-circuits parallel branch fallback for already-seen events");

            object cache = FormatterServices.GetUninitializedObject(Type("GalleryCatalogCache"));
            Set(cache, "candidatesForUpgradedTrailer", false);
            Type inputsType = Type("GalleryCatalogCache").GetNestedType("CatalogInputs", Flags)!;
            object dummyInputs = FormatterServices.GetUninitializedObject(inputsType);
            object latestTuple = Activator.CreateInstance(typeof(ValueTuple<,>).MakeGenericType(inputsType, Type("GalleryCatalog")),
                dummyInputs, catalogSnapshot)!;
            Type("GalleryCatalogCache").GetField("latest", Flags)!.SetValue(cache, latestTuple);
            Check(ReferenceEquals(Get(cache, "Current"), catalogSnapshot),
                "GalleryCatalogCache.Current exposes the built snapshot without rebuilding the event index");
            Type("GalleryCatalogCache").GetField("latest", Flags)!.SetValue(cache, null);
            Check(Get(cache, "Current") is null, "GalleryCatalogCache.Current returns null when invalidated");
        }
        finally
        {
            player.eventsSeen.Remove("p-seen");
        }
    }

    private static void VerifyStandingIdleSprite()
    {
        AnimatedSprite sprite = new("Characters\\Abigail", 7, 16, 32);
        MethodInfo standingIdle = Type("Appearance.CharacterAppearance").GetMethod("SetStandingIdle", Flags)!;
        foreach (double ms in new[] { 0d, 1800d, 3600d, 5400d, 7200d })
        {
            Game1.currentGameTime = new GameTime(TimeSpan.FromMilliseconds(ms), TimeSpan.FromMilliseconds(16));
            standingIdle.Invoke(null, [sprite]);
            Check(sprite.currentFrame == 0 && sprite.CurrentAnimation is null,
                $"SetStandingIdle fallback keeps sprite at front-facing frame 0 at {ms}ms");
        }

        MethodInfo stroll = Type("Appearance.AppearanceGeometry").GetMethod("ScenicStroll", Flags)!;
        var walkRight = ((int Frame, float OffsetX))stroll.Invoke(null, ["", 2500d, 64, 256, 16, 32, 28f])!;
        var rightPause = ((int Frame, float OffsetX))stroll.Invoke(null, ["", 4500d, 64, 256, 16, 32, 28f])!;
        var walkLeft = ((int Frame, float OffsetX))stroll.Invoke(null, ["", 7000d, 64, 256, 16, 32, 28f])!;
        var unsafeSheet = ((int Frame, float OffsetX))stroll.Invoke(null, ["Abigail", 2500d, 32, 64, 16, 32, 28f])!;
        Check(walkRight.Frame is >= 4 and <= 7 && walkRight.OffsetX > 0f,
            "ScenicStroll plays row-1 walk-right frames (4..7) while moving right");
        Check(rightPause.Frame == 0 && Math.Abs(rightPause.OffsetX - 28f) < 0.01f,
            "ScenicStroll pauses facing player (frame 0) at right turnaround");
        Check(walkLeft.Frame is >= 12 and <= 15 && walkLeft.OffsetX < 28f,
            "ScenicStroll plays row-3 walk-left frames (12..15) while moving left");
        Check(unsafeSheet == (0, 0f),
            "ScenicStroll falls back safely to frame 0 with 0 offset on non-4x4 sheets");
    }

    private static void VerifyHomeKeyboardNavigationWithoutGamepad()
    {
        var (app, _, _, _, _) = BuildApplicationFixture(unlockAll: true);
        bool prevGamepad = Game1.options.gamepadControls;
        bool prevSnappy = Game1.options.snappyMenus;
        try
        {
            Game1.options.gamepadControls = false;
            Game1.options.snappyMenus = true;
            cursor = new Point(50, 50);

            Call(app, "Open");
            Check(activeMenuField?.GetType().Name == "GalleryMenu", "keyboard mode: Open() starts on GalleryMenu");
            IClickableMenu home = activeMenuField!;
            home.performHoverAction(50, 50); // seed lastMouse at stationary physical cursor
            Check(home.currentlySnappedComponent?.myID == 0, "keyboard mode: initial card focus is slot 0");

            home.receiveKeyPress(Keys.Right);
            Check(home.currentlySnappedComponent?.myID == 1
                && Equals(Get(home, "keyboardFocus"), true)
                && cursor == new Point(50, 50),
                "keyboard mode: Keys.Right moves focus 0 -> 1 without teleporting physical mouse cursor");

            // Next frame hover with stationary mouse must NOT clear keyboardFocus!
            home.performHoverAction(50, 50);
            Check(Equals(Get(home, "keyboardFocus"), true),
                "keyboard mode: stationary mouse performHoverAction preserves keyboardFocus");

            home.receiveKeyPress(Keys.Down);
            Check(home.currentlySnappedComponent?.myID == 4 && Equals(Get(home, "keyboardFocus"), true),
                "keyboard mode: Keys.Down moves focus 1 -> 4 inside left 3x3 page");

            home.receiveKeyPress(Keys.Down);
            home.receiveKeyPress(Keys.Down);
            Check(home.currentlySnappedComponent?.myID == 9101 && Equals(Get(home, "keyboardFocus"), true),
                "keyboard mode: Keys.Down from bottom row reaches bottom-left ribbon bookmark 9101");

            home.receiveKeyPress(Keys.Left);
            Check(home.currentlySnappedComponent?.myID == 9100 && Equals(Get(home, "keyboardFocus"), true),
                "keyboard mode: Keys.Left moves across bottom-left ribbons 9101 -> 9100");

            home.receiveKeyPress(Keys.Up);
            ClickableComponent slot6 = home.allClickableComponents.Single(c => c.myID == 6);
            Check(home.currentlySnappedComponent?.myID == 6 && slot6.downNeighborID == 9100,
                "keyboard mode: Keys.Up returns to slot 6 while fullyImmutable preserves slot 6's downNeighborID=9100");

            // Verify crossing the center spine between left 3x3 (slot 8) and right 3x3 (slot 15)
            home.receiveKeyPress(Keys.Right);
            home.receiveKeyPress(Keys.Right);
            home.receiveKeyPress(Keys.Right);
            Check(home.currentlySnappedComponent?.myID == 15,
                "keyboard mode: Keys.Right crosses center spine cleanly from left page slot 8 to right page slot 15");
            home.receiveKeyPress(Keys.Left);
            Check(home.currentlySnappedComponent?.myID == 8,
                "keyboard mode: Keys.Left crosses center spine back from right page slot 15 to left page slot 8");
        }
        finally
        {
            Game1.options.gamepadControls = prevGamepad;
            Game1.options.snappyMenus = prevSnappy;
        }
    }

    private static void VerifySocialPageShortcutAndSeamlessReturn()
    {
        var (app, _, _, _, monProxy) = BuildApplicationFixture(unlockAll: false);

        Call(app, "Open");
        Call(app, "OpenEvent", New("EventIdentity", "Data/Events/Town", "90102"));
        Check(activeMenuField?.GetType().Name == "GalleryEventDetailMenu" && activeMenuField.allClickableComponents.All(c => c.myID != 1008),
            "Unseen story hides its music badge");
        Check(Get(activeMenuField!, "branchProgress") is null, "locked story hides its branch count");
        Call(app, "Close");
        // Build a real 1.6.15 GameMenu + SocialPage scrolled to slotPosition = 3 (8 entries, 5 visible slots).
        var gameMenu = (GameMenu)FormatterServices.GetUninitializedObject(typeof(GameMenu));
        var socialPage = (SocialPage)FormatterServices.GetUninitializedObject(typeof(SocialPage));
        gameMenu.pages = [];
        for (int t = 0; t <= GameMenu.socialTab; t++)
            gameMenu.pages.Add(t == GameMenu.socialTab ? socialPage : new DummyMenu());
        gameMenu.currentTab = GameMenu.socialTab;

        typeof(SocialPage).GetField("SocialEntries", Flags)!.SetValue(socialPage, new List<SocialPage.SocialEntry>());
        typeof(SocialPage).GetField("characterSlots", Flags)!.SetValue(socialPage, new List<ClickableTextureComponent>());
        socialPage.allClickableComponents = [];

        (string Name, bool IsPlayer, bool IsMet)[] rows =
        [
            ("Tester", true, true),
            ("Abigail", false, true),
            ("Sam", false, true),
            ("Sebastian", false, true),
            ("Leo", false, false),
            ("Haley", false, true),
            ("Emily", false, true),
            ("Maru", false, true)
        ];

        for (int i = 0; i < rows.Length; i++)
        {
            var entry = (SocialPage.SocialEntry)FormatterServices.GetUninitializedObject(typeof(SocialPage.SocialEntry));
            typeof(SocialPage.SocialEntry).GetField("InternalName", Flags)!.SetValue(entry, rows[i].Name);
            typeof(SocialPage.SocialEntry).GetField("DisplayName", Flags)!.SetValue(entry, rows[i].Name);
            typeof(SocialPage.SocialEntry).GetField("IsPlayer", Flags)!.SetValue(entry, rows[i].IsPlayer);
            typeof(SocialPage.SocialEntry).GetField("IsChild", Flags)!.SetValue(entry, false);
            typeof(SocialPage.SocialEntry).GetField("IsMet", Flags)!.SetValue(entry, rows[i].IsMet);
            socialPage.SocialEntries.Add(entry);

            Rectangle rowRect = i is >= 3 and < 8
                ? new Rectangle(400, 200 + (i - 3) * 112, 880, 104)
                : new Rectangle(400, -1000, 880, 104);
            var slot = new ClickableTextureComponent(rowRect, null, Rectangle.Empty, 1f) { myID = i };
            socialPage.characterSlots.Add(slot);
            socialPage.allClickableComponents.Add(slot);
        }

        typeof(SocialPage).GetField("slotPosition", Flags)!.SetValue(socialPage, 3);
        int originalComponentCount = socialPage.allClickableComponents.Count;
        int originalSlotCount = socialPage.characterSlots.Count;

        // 1) Controller snapped mode on Sebastian (index 3, scrolled to slotPosition = 3)
        Game1.options.snappyMenus = true;
        Game1.options.gamepadControls = true;
        socialPage.currentlySnappedComponent = socialPage.characterSlots[3];
        cursor = new Point(10, 10); // mouse far away; controller focus must win
        activeMenuField = gameMenu;

        Type bridgeType = Type("SocialPageBridge");
        object?[] inspectArgs = [null, null, null];
        bool onSocial = (bool)bridgeType.GetMethod("TryInspectActiveMenu", Flags)!.Invoke(null, inspectArgs)!;
        Check(onSocial && Equals(inspectArgs[2], "Sebastian"),
            "SocialPageBridge detects controller-snapped Sebastian at scrolled slotPosition=3");
        Check(socialPage.allClickableComponents.Count == originalComponentCount && socialPage.characterSlots.Count == originalSlotCount,
            "SocialPageBridge injects zero UI components into vanilla SocialPage");

        // Also verify SocialPage clue badge hit-testing & morning encounter hint truncation!
        Type clueEnum = Type("EncounterClue");
        IDictionary cluesByNpc = (IDictionary)Activator.CreateInstance(typeof(Dictionary<,>).MakeGenericType(typeof(string), clueEnum))!;
        cluesByNpc["Sebastian"] = Enum.Parse(clueEnum, "AvailableToday");
        cluesByNpc["Leo"] = Enum.Parse(clueEnum, "AvailableToday"); // Leo IsMet == false -> must NOT get a badge!
        cluesByNpc["Haley"] = Enum.Parse(clueEnum, "ReadyForTiming");
        IList visibleBadges = (IList)bridgeType.GetMethod("CollectVisibleBadges", Flags)!.Invoke(null, [socialPage, cluesByNpc])!;
        Check(visibleBadges.Count == 2,
            "SocialPageBridge emits badges only for visible met villagers (Sebastian & Haley, excluding unmet Leo)");
        Rectangle sebBadgeRect = (Rectangle)Get(visibleBadges[0]!, "BadgeBounds")!;
        object?[] hitArgs = [socialPage, cluesByNpc, sebBadgeRect.Center.X, sebBadgeRect.Center.Y, null];
        bool badgeHit = (bool)bridgeType.GetMethod("TryHitBadge", Flags)!.Invoke(null, hitArgs)!;
        Check(badgeHit && Equals(hitArgs[4], "Sebastian"),
            "SocialPageBridge.TryHitBadge hits Sebastian's pixel clue badge accurately");

        MethodInfo fmtMorning = bridgeType.GetMethod("FormatMorningEncounterHint", Flags)!;
        string? twoHint = (string?)fmtMorning.Invoke(null, [new[] { "阿比盖尔", "塞巴斯蒂安" }, "、",
            (Func<string, object, string>)((k, a) => $"{k}:{a.GetType().GetProperty("names")!.GetValue(a)}")]);
        string? fiveHint = (string?)fmtMorning.Invoke(null, [new[] { "阿比盖尔", "塞巴斯蒂安", "山姆", "海莉", "艾米丽" }, "、",
            (Func<string, object, string>)((k, a) => $"{k}:{a.GetType().GetProperty("names")!.GetValue(a)}/{a.GetType().GetProperty("count")!.GetValue(a)}")]);
        Check(twoHint == "clue.morning-hint:阿比盖尔、塞巴斯蒂安" && fiveHint == "clue.morning-hint-many:阿比盖尔、塞巴斯蒂安/5",
            "Morning encounter hint lists up to 3 names and truncates >3 names cleanly");

        Action restoreCallback = (Action)bridgeType.GetMethod("CreateRestoreCallback", Flags)!.Invoke(null, [gameMenu, socialPage])!;
        Call(app, "OpenFromSocialPage", "Sebastian", restoreCallback);
        if (monProxy.Messages.Count > 0)
            foreach (string msg in monProxy.Messages) Console.WriteLine("MONITOR: " + msg);
        Check(activeMenuField?.GetType().Name == "GalleryCharacterMenu"
            && Equals(Get(Get(activeMenuField!, "character")!, "Name"), "Sebastian"),
            "pressing Gallery key on SocialPage opens Sebastian's GalleryCharacterMenu directly");

        // Drill into Detail and press Back twice: first returns to Sebastian's Album, second restores SocialPage!
        Call(app, "OpenEvent", New("EventIdentity", "Data/Events/Mountain", "92001"));
        Check(activeMenuField?.GetType().Name == "GalleryEventDetailMenu", "drilled down from Sebastian Album to Detail");

        activeMenuField!.receiveGamePadButton(Buttons.B);
        Check(activeMenuField?.GetType().Name == "GalleryCharacterMenu", "first B returns from Detail to Sebastian Album");

        activeMenuField!.receiveGamePadButton(Buttons.B);
        Check(ReferenceEquals(activeMenuField, gameMenu)
            && gameMenu.currentTab == GameMenu.socialTab
            && (int)typeof(SocialPage).GetField("slotPosition", Flags)!.GetValue(socialPage)! == 3
            && ReferenceEquals(socialPage.currentlySnappedComponent, socialPage.characterSlots[3]),
            "second B seamlessly restores original GameMenu SocialPage, slotPosition=3, and controller focus");

        // 2) Free-cursor mouse hover mode on Sebastian (snappyMenus = false)
        Game1.options.snappyMenus = false;
        cursor = socialPage.characterSlots[3].bounds.Center;
        inspectArgs = [null, null, null];
        onSocial = (bool)bridgeType.GetMethod("TryInspectActiveMenu", Flags)!.Invoke(null, inspectArgs)!;
        Check(onSocial && Equals(inspectArgs[2], "Sebastian"),
            "SocialPageBridge detects mouse-hovered Sebastian when snappyMenus is off");

        restoreCallback = (Action)bridgeType.GetMethod("CreateRestoreCallback", Flags)!.Invoke(null, [gameMenu, socialPage])!;
        Call(app, "OpenFromSocialPage", "Sebastian", restoreCallback);
        Check(activeMenuField?.GetType().Name == "GalleryCharacterMenu", "mouse hover SocialPage shortcut opens Sebastian Album");
        Call(app, "Back");
        Check(ReferenceEquals(activeMenuField, gameMenu)
            && (int)typeof(SocialPage).GetField("slotPosition", Flags)!.GetValue(socialPage)! == 3,
            "Back restores SocialPage and scroll position in mouse mode");

        // 3) Unmet villager Leo (IsMet = false, unlockAll = false) never leaks locked CharacterMenu
        cursor = socialPage.characterSlots[4].bounds.Center;
        inspectArgs = [null, null, null];
        onSocial = (bool)bridgeType.GetMethod("TryInspectActiveMenu", Flags)!.Invoke(null, inspectArgs)!;
        Check(onSocial && Equals(inspectArgs[2], "Leo"), "SocialPageBridge reads hovered unmet slot name");
        restoreCallback = (Action)bridgeType.GetMethod("CreateRestoreCallback", Flags)!.Invoke(null, [gameMenu, socialPage])!;
        Call(app, "OpenFromSocialPage", "Leo", restoreCallback);
        Check(activeMenuField?.GetType().Name == "GalleryMenu",
            "unmet locked villager does not open GalleryCharacterMenu; falls back safely to Home");
        Call(app, "Back");
        Check(ReferenceEquals(activeMenuField, gameMenu), "Back from fallback Home also restores SocialPage");
    }

    private static void VerifyMineAndRecoveryGuards(Harmony harmony)
    {
        IMonitor monitor = DispatchProxy.Create<IMonitor, FakeProxy>();
        IModHelper helper = DispatchProxy.Create<IModHelper, FakeProxy>();
        ((FakeProxy)(object)helper).Values["get_Translation"] = DispatchProxy.Create<ITranslationHelper, DraftTranslation>();
        Func<bool> off = () => false;
        object coordinator = New("ReplayCoordinator", monitor, helper, off, off);
        object service = New("ReplayService", helper, monitor, coordinator,
            (Func<bool>)(() => true), off, (Func<bool>)(() => true), off, null);
        object story = MakeGalleryEvent("test-mine", "Town", "test-mine/f Abigail 500", "Abigail", 500);
        GameLocation? original = Game1.currentLocation;
        bool exiting = Game1.exitToTitle;
        Type guard = Type("ReplaySaveGuard");
        object? previous = Get(guard, "replay");
        // This isolated process has no map or graphics device. Seed the real run counters and skip the statue's UI effects.
        harmony.Patch(AccessTools.Method(typeof(FarmerTeam), "OnCalicoStatueEffectAdded"),
            prefix: new HarmonyMethod(typeof(Stage4RuntimeChecks), nameof(SkipVoid)));
        Game1.netWorldState = new(new NetWorldState());
        Game1.otherFarmers = new();
        AccessTools.Field(typeof(Game1), "xTileContent").SetValue(Game1.game1, Game1.content);
        var mine = new MineShaft(133);
        var floors = (List<MineShaft>)Get(typeof(MineShaft), "activeMines")!;
        FieldInfo depth = AccessTools.Field(typeof(MineShaft), "deepestLevelOnCurrentDesertFestivalRun");
        Farmer player = Game1.player;
        try
        {
            floors.Add(mine);
            player.currentLocation = Game1.currentLocation = mine;
            player.team.calicoEggSkullCavernRating.Value = 13;
            player.team.calicoStatueEffects[1] = 2;
            depth.SetValue(null, 133);
            Check(Equals(Get(Call(service, "Access", story)!, "ReasonKey"), "replay.leave-mine"),
                "Unlock-all cannot bypass MineShaft access protection");
            object?[] args = [story, (Action)(() => { }), null, null];
            Check(Equals(Call(coordinator, "TryStart", args), false) && Equals(args[2], "replay.leave-mine")
                && Get(coordinator, "backup") is null && Get(coordinator, "snapshot") is null
                && ReferenceEquals(Game1.currentLocation, mine), "Direct launch stops before backup, capture or mine exit");
            Check(floors.Count == 1 && ReferenceEquals(floors[0], mine) && ReferenceEquals(player.currentLocation, mine)
                && player.team.calicoEggSkullCavernRating.Value == 13 && player.team.calicoStatueEffects.Count() == 1
                && player.team.calicoStatueEffects[1] == 2 && Equals(depth.GetValue(null), 133),
                "Skull Cavern floor 133, desert festival rating, statue effect and deepest level are intact");
            player.currentLocation = Game1.currentLocation = new GameLocation();
            Check(Equals(Get(Call(service, "Access", story)!, "ReasonKey"), "replay.no-save-file"),
                "Leaving a dynamic mine removes the mine restriction on an ordinary map");

            Set(guard, "replay", coordinator);
            foreach (string handoff in new[] { "OnReturnedToTitle", "OnSaveLoaded" })
            {
                Game1.exitToTitle = false;
                Set(coordinator, "snapshot", FormatterServices.GetUninitializedObject(Type("ReplaySnapshot")));
                Call(coordinator, "FailSafe", new IOException("injected recovery failure without a backup"));
                object?[] saveArgs = [null];
                Check(Game1.exitToTitle && Equals(Get(coordinator, "IsActive"), false)
                    && Equals(Get(coordinator, "BlocksSaving"), true) && Equals(Call(guard, "BeforeSave", saveArgs), false)
                    && saveArgs[0] is IEnumerator<int> empty && !empty.MoveNext(),
                    "Unverifiable recovery exits to title and blocks saves after dropping the replay snapshot");
                Check(Equals(Call(guard, "BeforeMutation"), true), "Loading a new world is not subject to replay mutation patches");
                Call(coordinator, handoff);
                Check(Equals(Get(coordinator, "BlocksSaving"), false) && Equals(Call(guard, "BeforeSave", saveArgs), true),
                    handoff + " releases the temporary save block");
            }
        }
        finally
        {
            floors.Remove(mine);
            player.currentLocation = Game1.currentLocation = original;
            Game1.exitToTitle = exiting;
            Set(guard, "replay", previous);
        }
    }

    private static void VerifyControllerStoryIsReadOnly(bool snappy)
    {
        var (app, _, favorites, _, _) = BuildApplicationFixture(unlockAll: true);
        object identity = New("EventIdentity", "Data/Events/Town", "90101");
        object entry = Call(currentCatalogFixture!, "Find", identity)!;
        Set(entry, "IsControllerEvent", true);
        Call(favorites, "Toggle", identity); // Simulate a legacy favorite without changing any real player files.
        bool show = true;
        Set(app, "ShowControllerEvents", (Func<bool>)(() => show));
        Call(app, "Open");
        Call(app, "OpenEvent", identity);
        Check(activeMenuField?.GetType().Name == "GalleryMenu", "Only the story index may open a controller event");
        Call(app, "OpenQuery", "90101");
        var rows = (IList)Get(activeMenuField!, "rows")!;
        Check(rows.Count == 1, "The enabled story index includes a controller event");
        Call(activeMenuField!, "OpenRow", 0);
        IClickableMenu detail = activeMenuField!;
        Check(detail.GetType().Name == "GalleryEventDetailMenu" &&
            detail.allClickableComponents.All(c => c.myID is not (1001 or 1002 or 1003 or 1005 or 1006 or 1008)),
            "Controller detail has no replay, photo, rename, route, favorite or music controls");
        Call(app, "Rename", identity);
        Call(app, "OpenPhotos", identity);
        Check(ReferenceEquals(activeMenuField, detail), "Direct navigation cannot bypass a read-only controller detail");
        foreach (string bounds in new[] { "FavoriteBounds", "RenameBounds", "JukeboxBounds" })
        {
            Rectangle area = (Rectangle)Get(Type("GalleryEventDetailMenu"), bounds)!;
            Point center = ((Rectangle)Call(detail, "ToScreen", area)!).Center;
            detail.receiveLeftClick(center.X, center.Y);
        }
        Call(detail, "OpenPhotos");
        Call(detail, "ToggleFavorite");
        Check(ReferenceEquals(activeMenuField, detail) && Equals(Call(favorites, "IsFavorite", identity), true),
            "Stale input and former button regions cannot mutate the controller favorite or open a tool");
        Call(detail, "FocusComponent", 1000);
        detail.receiveKeyPress(Keys.Up);
        Check(detail.currentlySnappedComponent?.myID == 1004, "Read-only detail reaches source from Back");
        cursor = detail.currentlySnappedComponent!.bounds.Center;
        PressControllerButton(detail, Buttons.A);
        Check(Equals(Get(Get(detail, "state")!, "SourceExpanded"), true), "Source still expands on read-only detail");
        detail.receiveKeyPress(Keys.Down);
        Check(detail.currentlySnappedComponent?.myID == 1000, "Read-only source returns focus to Back");
        detail.receiveGamePadButton(Buttons.B);
        Check(activeMenuField?.GetType().Name == "GalleryQueryMenu", "Controller detail returns to the index");
        Call(app, "OpenMoments");
        Check(((IList)Get(activeMenuField!, "items")!).Count == 0, "Controller favorites never appear among moments");

        show = false;
        Call(app, "Open");
        Call(app, "OpenQuery", "90101");
        Call(app, "OpenEvent", identity);
        Check(activeMenuField?.GetType().Name == "GalleryQueryMenu" && ((IList)Get(activeMenuField, "rows")!).Count == 0,
            $"Disabled controller entries stay hidden even with direct navigation (snappy={snappy})");
        Call(app, "OpenMoments");
        Check(((IList)Get(activeMenuField!, "items")!).Count == 0 && Equals(Call(favorites, "IsFavorite", identity), true),
            "Toggling visibility never deletes old favorites or leaks a controller into moments");
        Call(app, "Close");
    }

    private static void VerifyBookSpreadsPaginationAndMoments(bool snappy)
    {
        var (app, photoStore, favStore, nameStore, _) = BuildApplicationFixture(unlockAll: true);
        string mode = snappy ? "snapped: " : "free-cursor: ";

        // Seed 1 Wedding Memento for Abigail + custom name on 90102 + 9 favorite stories (90101..90107 + 92001 + 93001)
        byte[] png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+a9d8AAAAASUVORK5CYII=");
        object weddingId = Call(Type("WeddingMemento"), "IdentityFor", "Abigail")!;
        object weddingDate = New("WeddingDateRecord", 2, "spring", 14);
        Type("EventPhotoStore").GetMethods(Flags).Single(m => m.Name == "Add" && m.GetParameters().Length == 4)
            .Invoke(photoStore, [weddingId, png, png, weddingDate]);

        Set(nameStore, "names", new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["DATA/EVENTS/TOWN\u001f90102"] = "雨夜合奏"
        });
        for (int i = 1; i <= 7; i++)
            Call(favStore, "Toggle", New("EventIdentity", "Data/Events/Town", $"9010{i}"));
        Call(favStore, "Toggle", New("EventIdentity", "Data/Events/Mountain", "92001"));

        // 1) Open Home (22 villagers -> 2 pages: 18 + 4)
        Call(app, "Open");
        Check(activeMenuField?.GetType().Name == "GalleryMenu", mode + "Open() starts on GalleryMenu");
        playedSounds.Clear();
        activeMenuField!.receiveGamePadButton(Buttons.RightShoulder);
        Check(Equals(Get(activeMenuField, "currentPage"), 1) && playedSounds.Contains("shwip"),
            mode + "Home RB turns to page 2 and plays shwip");
        activeMenuField.receiveGamePadButton(Buttons.LeftShoulder);
        Check(Equals(Get(activeMenuField, "currentPage"), 0), mode + "Home LB turns back to page 1");

        // 2) Open Abigail's Album (1 pinned Wedding Memento + 13 Heart events = 14 cards -> 3 pages: 6 + 6 + 2)
        Call(app, "OpenCharacter", "Abigail");
        Check(activeMenuField?.GetType().Name == "GalleryCharacterMenu", mode + "opened Abigail GalleryCharacterMenu");
        var albumItems = ((IEnumerable)Get(activeMenuField!, "items")!).Cast<object>().ToArray();
        string[] cardTitles = (string[])Get(activeMenuField!, "cardTitles")!;
        Check(albumItems.Length == 14 && Equals(Get(albumItems[0], "IsWedding"), true),
            mode + "Abigail's Wedding Memento card is pinned at slot 0 ahead of 13 heart stories (3 pages)");
        Check(!(bool)Call(activeMenuField!, "IsReplayAvailable", albumItems[0])!,
            mode + "pinned Wedding Memento card is non-replayable");
        Check(cardTitles[2] == "雨夜合奏" && cardTitles.Skip(1).All(t => !t.Contains("901")),
            mode + "story card titles show custom name or Hearts · Location with zero raw EventId");

        // Verify wedding card does NOT inflate Abigail's heart node denominator (still 13!)
        object view = Get(activeMenuField!, "context")!;
        object abigailProgress = Call(view, "CharacterProgress", "Abigail")!;
        Check(Equals(Get(abigailProgress, "TotalNodes"), 13) && Equals(Get(abigailProgress, "CollectedNodes"), 1),
            mode + "Wedding Memento is excluded from Abigail's heart node denominator (1 / 13)");

        // Clicking Wedding Memento card opens GalleryPhotoMenu; physical keyboard arrows also work while gamepadControls=true!
        activeMenuField!.receiveKeyPress(Keys.Right);
        Check(activeMenuField!.currentlySnappedComponent?.myID == 2002,
            mode + "physical keyboard Right in GalleryCharacterMenu moves focus 2000 -> 2002 even when gamepadControls=true");
        activeMenuField.receiveKeyPress(Keys.Left);

        ClickableComponent weddingDetailsComp = activeMenuField!.allClickableComponents.Single(c => c.myID == 2000);
        activeMenuField.receiveLeftClick(weddingDetailsComp.bounds.Center.X, weddingDetailsComp.bounds.Center.Y);
        Check(activeMenuField?.GetType().Name == "GalleryPhotoMenu",
            mode + "clicking pinned Wedding Memento card opens GalleryPhotoMenu");
        activeMenuField!.receiveKeyPress(Keys.Down);
        Check(activeMenuField!.currentlySnappedComponent?.myID is >= 100 and <= 104,
            mode + "physical keyboard Down in GalleryPhotoMenu reaches footer buttons even when gamepadControls=true");
        activeMenuField!.receiveGamePadButton(Buttons.B);
        Check(activeMenuField?.GetType().Name == "GalleryCharacterMenu", mode + "B returns from Wedding photos to Album");

        // Verify single controller Buttons.A press on NextPage (9201) & PrevPage (9200) under full Game1.updateActiveMenu dispatch
        // flips EXACTLY 1 page (0 -> 1 -> 2 -> 1) and plays shwip once per press, never skipping page 1!
        Call(activeMenuField!, "FocusId", 9201);
        cursor = activeMenuField!.allClickableComponents.Single(c => c.myID == 9201).bounds.Center;
        playedSounds.Clear();
        PressControllerButton(activeMenuField!, Buttons.A);
        Check(Equals(Get(activeMenuField!, "currentPage"), 1) && playedSounds.Count(s => s == "shwip") == 1,
            mode + "single controller A on NextPage (9201) advances 1 page (0 -> 1) and plays shwip once");

        cursor = activeMenuField!.allClickableComponents.Single(c => c.myID == 9201).bounds.Center;
        PressControllerButton(activeMenuField!, Buttons.A);
        Check(Equals(Get(activeMenuField!, "currentPage"), 2) && playedSounds.Count(s => s == "shwip") == 2,
            mode + "second controller A on NextPage (9201) advances 1 page (1 -> 2)");

        Call(activeMenuField!, "FocusId", 9200);
        cursor = activeMenuField!.allClickableComponents.Single(c => c.myID == 9200).bounds.Center;
        PressControllerButton(activeMenuField!, Buttons.A);
        Check(Equals(Get(activeMenuField!, "currentPage"), 1) && playedSounds.Count(s => s == "shwip") == 3,
            mode + "single controller A on PrevPage (9200) steps back 1 page (2 -> 1) without skipping to 0");

        // On page 2 (index 1), open card 7 (index 7 -> detail id 2014) to Detail, and press B!
        ClickableComponent page2Card = activeMenuField!.allClickableComponents.Single(c => c.myID == 2014);
        activeMenuField.receiveLeftClick(page2Card.bounds.Center.X, page2Card.bounds.Center.Y);
        Check(activeMenuField?.GetType().Name == "GalleryEventDetailMenu", mode + "opened page-2 story Detail");
        activeMenuField!.receiveGamePadButton(Buttons.B);
        Check(activeMenuField?.GetType().Name == "GalleryCharacterMenu"
            && Equals(Get(activeMenuField!, "currentPage"), 1)
            && activeMenuField!.currentlySnappedComponent?.myID == 2014,
            mode + "returning from Detail restores Album page 2 and exact focused card 2014");

        // 3) Click Side Ribbon 2 (9101 -> Story Index / GalleryQueryMenu)
        ClickableComponent indexRibbon = activeMenuField!.allClickableComponents.Single(c => c.myID == 9101);
        activeMenuField.receiveLeftClick(indexRibbon.bounds.Center.X, indexRibbon.bounds.Center.Y);
        Check(activeMenuField?.GetType().Name == "GalleryQueryMenu",
            mode + "clicking side ribbon 2 switches to book-spread GalleryQueryMenu");

        int totalRows = ((ICollection)Get(activeMenuField!, "rows")!).Count;
        Check(totalRows > 6, mode + "Story Index has >6 rows spanning multiple book pages");
        activeMenuField!.receiveGamePadButton(Buttons.RightShoulder);
        Check(Equals(Get(activeMenuField!, "scroll"), 1), mode + "Story Index RB turns to page 2");
        activeMenuField!.receiveGamePadButton(Buttons.LeftShoulder);
        Check(Equals(Get(activeMenuField!, "scroll"), 0), mode + "Story Index LB turns back to page 1");

        // Seed session clues in view and toggle inline EncounterOnly filter (component 1105)
        var clueDict = new Dictionary<object, object>();
        Type clueEnum = Type("EncounterClue");
        object availableToday = Enum.Parse(clueEnum, "AvailableToday");
        object readyForTiming = Enum.Parse(clueEnum, "ReadyForTiming");
        object noneClue = Enum.Parse(clueEnum, "None");
        object viewCtx = Get(activeMenuField, "context")!;
        // Rebuild queryIndex with deterministic clues by setting eventClues and clearing cached queryIndex
        IDictionary eventCluesMap = (IDictionary)Activator.CreateInstance(
            typeof(Dictionary<,>).MakeGenericType(Type("EventIdentity"), clueEnum))!;
        foreach (object ev in (IEnumerable)Get(Get(viewCtx, "Catalog")!, "StoryEntries")!)
        {
            object id = Get(Get(ev, "Resolved")!, "Identity")!;
            string eid = (string)Get(ev, "EventId")!;
            eventCluesMap[id] = eid == "90102" ? availableToday : eid == "92001" ? readyForTiming : noneClue;
        }
        Set(viewCtx, "eventClues", eventCluesMap);
        Set(viewCtx, "queryIndex", null);
        // Re-open StoryIndex tab so index picks up the deterministic clues
        Call(app, "OpenMoments");
        Call(app, "SwitchTab", Enum.Parse(Type("GalleryBookTab"), "StoryIndex"));
        Check(activeMenuField?.GetType().Name == "GalleryQueryMenu", mode + "re-opened StoryIndex with seeded clues");

        ClickableComponent musicRow = activeMenuField!.allClickableComponents.Single(c => c.myID == 1106);
        activeMenuField.receiveLeftClick(musicRow.bounds.Center.X, musicRow.bounds.Center.Y);
        Check(Equals(Get(activeMenuField, "OpenDropdownRow"), 5), mode + "BGM opens sixth dropdown");
        Call(activeMenuField, "CloseDropdown", false);
        ClickableComponent encounterRow = activeMenuField!.allClickableComponents.Single(c => c.myID == 1105);
        activeMenuField.receiveLeftClick(encounterRow.bounds.Center.X, encounterRow.bounds.Center.Y);
        int encounterCount = ((ICollection)Get(activeMenuField, "rows")!).Count;
        Check(encounterCount == 2,
            mode + "clicking inline Encounter Clues filter (1105) filters Story Index down to the 2 AvailableToday/ReadyForTiming stories");

        // Verify in-book dropdown overlay on NPC filter row (1101) without opening legacy GalleryFilterMenu!
        ClickableComponent npcFilterRow = activeMenuField.allClickableComponents.Single(c => c.myID == 1101);
        activeMenuField.receiveLeftClick(npcFilterRow.bounds.Center.X, npcFilterRow.bounds.Center.Y);
        Check(activeMenuField.GetType().Name == "GalleryQueryMenu" && Equals(Get(activeMenuField, "IsDropdownOpen"), true)
            && Get(activeMenuField, "dropdownSearch") is not null,
            mode + "clicking NPC filter row opens in-book parchment dropdown with embedded search box (>8 NPCs)");
        activeMenuField.receiveGamePadButton(Buttons.B);
        Check(activeMenuField.GetType().Name == "GalleryQueryMenu" && Equals(Get(activeMenuField, "IsDropdownOpen"), false),
            mode + "pressing B closes dropdown overlay without leaving GalleryQueryMenu");
        // Reset EncounterOnly before switching to Moments
        ClickableComponent resetFilterBtn = activeMenuField.allClickableComponents.Single(c => c.myID == 1002);
        activeMenuField.receiveLeftClick(resetFilterBtn.bounds.Center.X, resetFilterBtn.bounds.Center.Y);

        // 4) Click Side Ribbon 3 (9102 -> Treasured Moments / GalleryMomentsMenu: 1 Wedding + 8 Favorites = 9 items -> 2 pages: 8 + 1)
        ClickableComponent momentsRibbon = activeMenuField.allClickableComponents.Single(c => c.myID == 9102);
        activeMenuField.receiveLeftClick(momentsRibbon.bounds.Center.X, momentsRibbon.bounds.Center.Y);
        Check(activeMenuField?.GetType().Name == "GalleryMomentsMenu",
            mode + "clicking side ribbon 3 switches to GalleryMomentsMenu");
        int momentCount = ((ICollection)Get(activeMenuField!, "items")!).Count;
        ClickableComponent toggle = activeMenuField!.allClickableComponents.Single(c => c.myID == 1010);
        activeMenuField.receiveLeftClick(toggle.bounds.Center.X, toggle.bounds.Center.Y);
        Check(Equals(Get(Get(activeMenuField, "state")!, "ChronicleView"), true) && ((ICollection)Get(activeMenuField, "items")!).Count == 2,
            mode + "chronicle contains only seen story and current wedding");
        ClickableComponent early = activeMenuField.allClickableComponents.Single(c => c.myID == 2000);
        activeMenuField.receiveLeftClick(early.bounds.Center.X, early.bounds.Center.Y);
        Check(activeMenuField?.GetType().Name == "GalleryEventDetailMenu", mode + "early memory opens detail");
        activeMenuField!.receiveGamePadButton(Buttons.B);
        Check(activeMenuField?.GetType().Name == "GalleryMomentsMenu" && Equals(Get(Get(activeMenuField!, "state")!, "ChronicleView"), true),
            mode + "back restores chronicle mode");
        activeMenuField!.receiveGamePadButton(Buttons.Y);
        Check(Equals(Get(Get(activeMenuField, "state")!, "ChronicleView"), false) && ((ICollection)Get(activeMenuField, "items")!).Count == 9,
            mode + "Y restores favorites");
        Check(momentCount == 9, mode + "Treasured Moments combines 1 Wedding Memento + 8 Favorite stories (9 Polaroid cards)");

        // Verify left bottom row <-> bottom-left ribbons and centered right pager <-> right bottom row column-preserving Up/Down
        Call(activeMenuField!, "Focus", 2004); // slot 2 (left page col 0, row 1)
        activeMenuField!.receiveKeyPress(Keys.Down);
        Check(activeMenuField!.currentlySnappedComponent?.myID == 9100,
            mode + "Moments Down from left bottom-left card (2004) enters Ribbon 0 (9100)");
        activeMenuField.receiveKeyPress(Keys.Up);
        Check(activeMenuField.currentlySnappedComponent?.myID == 2004,
            mode + "Moments Up from Ribbon 0 (9100) returns to left bottom-left card (2004) without jumping to top row");

        Call(activeMenuField, "Focus", 9200); // PrevPage on right page
        activeMenuField.receiveKeyPress(Keys.Up);
        Check(activeMenuField.currentlySnappedComponent?.myID == 2012,
            mode + "Moments Up from PrevPage (9200) focuses right-page col 2 bottom card slot 6 (2012)");
        Call(activeMenuField, "Focus", 9201); // NextPage on right page
        activeMenuField.receiveKeyPress(Keys.Up);
        Check(activeMenuField.currentlySnappedComponent?.myID == 2014,
            mode + "Moments Up from NextPage (9201) focuses right-page col 3 bottom card slot 7 (2014)");

        playedSounds.Clear();
        activeMenuField!.receiveGamePadButton(Buttons.RightShoulder);
        Check(Equals(Get(activeMenuField!, "currentPage"), 1) && playedSounds.Contains("shwip"),
            mode + "Moments RB flips from page 1 (8 cards) to page 2 (9th card) with shwip");

        ClickableComponent ninthCard = activeMenuField!.allClickableComponents.Single(c => c.myID == 2016);
        activeMenuField.receiveLeftClick(ninthCard.bounds.Center.X, ninthCard.bounds.Center.Y);
        Check(activeMenuField?.GetType().Name == "GalleryEventDetailMenu"
            && Equals(Get(Get(activeMenuField!, "state")!, "OriginTab")?.ToString(), "Moments"),
            mode + "opening 9th Moment card opens Detail with Moments ribbon highlighted");
        activeMenuField!.receiveGamePadButton(Buttons.B);
        Check(activeMenuField?.GetType().Name == "GalleryMomentsMenu" && Equals(Get(activeMenuField!, "currentPage"), 1),
            mode + "B from Detail returns to Moments page 2");
        activeMenuField!.receiveGamePadButton(Buttons.B);
        Check(activeMenuField?.GetType().Name == "GalleryMenu",
            mode + "B from Moments returns to Villager Overview Home instead of exiting the gallery");

        // 5) Scenic Window: no intrusive weather toggle button (1007), headless DrawPhoto safety, and Source left-nav
        VerifyScenicWindowAndNavigation(app, mode);
    }

    private static void VerifyDirectorNotebook(bool snappy)
    {
        var (locked, _, _, _, _) = BuildApplicationFixture(unlockAll: false);
        Call(locked, "Open");
        Call(locked, "OpenDirector", "Abigail", null);
        Check(activeMenuField?.GetType().Name == "GalleryMenu", "director requires unlock even for known villagers");
        var (app, _, _, _, monitor) = BuildApplicationFixture(unlockAll: true);
        var originalSize = Game1.uiViewport;
        IClickableMenu Menu() => activeMenuField!;
        void Click(int id)
        {
            var menu = Menu();
            cursor = menu.allClickableComponents.Single(c => c.myID == id).bounds.Center;
            menu.receiveLeftClick(cursor.X, cursor.Y);
        }
        void Verify(int expected)
        {
            Check(Menu().GetType().Name == "GalleryDirectorMenu", "director opens via gallery history " + string.Join(" | ", monitor.Messages));
            Check(((Array)Get(Get(Menu(), "Script")!, "Acts")!).Length == expected, "director scene count " + expected);
        }
        try
        {
            Call(app, "Open");
            var service = Get(Get(app, "view")!, "DirectorService")!;
            Set(service, "today", (Game1.uniqueIDForThisGame, Game1.stats.DaysPlayed, true, (string?)null));
            Click(1012);
            Verify(0);
            Click(10);
            Click(400);
            Check(Menu().currentlySnappedComponent.myID == 400, "director multi-add keeps the chosen row focused");
            Click(400);
            Call(Menu(), "HandleControllerBack");
            Verify(2);
            Click(5);
            Check((int)Get(Menu(), "playableCount")! == 1, "all routes counts a common scene only once");
            Click(6);
            Check((int)Get(Menu(), "playableCount")! == 2, "custom mode keeps repeated rows");
            Click(2);
            Set(Get(Menu(), "input")!, "Text", "Test script");
            Call(Menu(), "FinishSearch");
            var library = Get(app, "Scripts")!;
            Check(Get(library, "Active") != null, "director saves a draft with repeated scenes");
            Click(22);
            Click(401); // The first row switches between key and all questions.
            Check(Get(Menu(), "Panel")!.ToString() == "Answers", "question opens its answer panel");
            Click(402);
            Check(Get(Menu(), "Panel")!.ToString() == "Questions"
                && ((Array)Get(Get(Menu(), "Act")!, "Choices")!).Length == 1, "answer selection belongs to one occurrence");
            Call(Menu(), "HandleControllerBack");
            Click(3);
            Click(401);
            Set(Get(Menu(), "input")!, "Text", "Test copy");
            Call(Menu(), "FinishSearch");
            Check(((IEnumerable)Get(library, "Scripts")!).Cast<object>().Count() == 2
                && Equals(Get(Get(library, "Active")!, "Name"), "Test copy"), "save as preserves original script");
            Click(3);
            Click(400);
            Set(Get(Menu(), "input")!, "Text", "Revised");
            Call(Menu(), "FinishSearch");
            Check(Equals(Get(Get(library, "Active")!, "Name"), "Revised"), "rename updates the active script");
            Click(31);
            Click(1);
            Click(402);
            Check(Get(Menu(), "Panel")!.ToString() == "Discard", "unsaved edits require a decision before switching");
            Click(400);
            Check(Get(Get(Menu(), "Script")!, "Mode")!.ToString() == "Cinema", "cancel switching retains unsaved settings");
            Click(1);
            Click(402);
            Click(401);
            Check(Equals(Get(Get(Menu(), "Script")!, "Name"), "Test script"), "confirmed switch loads the saved script");
            Click(1);
            Click(401);
            Click(3);
            Click(405);
            Check(Get(Menu(), "Panel")!.ToString() == "Delete", "script deletion requires confirmation");
            Click(401);
            Check(((IEnumerable)Get(library, "Scripts")!).Cast<object>().Count() == 1
                && Equals(Get(Get(Menu(), "Script")!, "Name"), "Test script"), "only the confirmed copy is deleted");
            Call(Menu(), "HandleControllerBack");
            Call(app, "OpenCharacter", "Abigail");
            Click(1012);
            Verify(13);
            foreach (var (w, h) in new[] { (1920, 1080), (1280, 720), (960, 540), (1024, 768) })
            {
                Game1.uiViewport = new xTile.Dimensions.Rectangle(0, 0, w, h);
                var menu = Menu();
                menu.gameWindowSizeChanged(Rectangle.Empty, new Rectangle(0, 0, w, h));
                var components = menu.allClickableComponents;
                bool valid = components.All(c => c.bounds.Width > 0 && c.bounds.Height > 0 &&
                    new Rectangle(0, 0, w, h).Contains(c.bounds) && components.All(other =>
                        other == c || !other.bounds.Intersects(c.bounds)));
                Check(valid, $"director controls fit without overlap at {w}x{h} (snappy={snappy})");
                var entry = Type("ModEntry");
                var buttons = Enumerable.Range(-1, 6).Select(i => (Rectangle)entry.GetMethod("DirectorButton", Flags)!.Invoke(null, [i])!)
                    .Concat(new[] { "GetReplaySpeedButton", "GetPauseSceneButton", "GetScreenshotButton" }
                        .Select(method => (Rectangle)entry.GetMethod(method, Flags)!.Invoke(null, null)!)).ToArray();
                Check(buttons.All(r => new Rectangle(0, 0, w, h).Contains(r)
                    && buttons.Count(other => other.Intersects(r)) == 1), $"director and replay HUDs are disjoint at {w}x{h}");
                var hot = entry.GetMethod("OverTheaterControls", Flags)!;
                bool Hit(Point p, bool director = true, bool camera = true) => (bool)hot.Invoke(null, [p.X, p.Y, director, camera])!;
                Check(buttons.All(r => Hit(r.Center)) && !Hit(buttons[1].Center, false) && !Hit(buttons[^1].Center, true, false)
                    && !Hit(new Point(w - 388, 48)) && !Hit(new Point(w / 2, h / 2))
                    && entry.GetMethod("GetPortraitCompareButton", Flags) == null, $"hover follows enabled controls only at {w}x{h}");
                var reached = new HashSet<int>();
                var pending = new Queue<int>();
                pending.Enqueue(100);
                while (pending.TryDequeue(out int id))
                {
                    if (!reached.Add(id)) continue;
                    for (int k = 0; k < 4; k++)
                    {
                        Call(menu, "Focus", id);
                        menu.applyMovementKey(k);
                        pending.Enqueue(menu.currentlySnappedComponent.myID);
                    }
                }
                Check(reached.Count == components.Count, "all director controls reachable, missing " +
                    string.Join(",", components.Where(c => !reached.Contains(c.myID)).Select(c => c.myID)));
            }
            Click(101);
            var acts = (Array)Get(Get(Menu(), "Script")!, "Acts")!;
            Check(!(bool)Get(acts.GetValue(0)!, "Enabled")!, "director checkbox toggles without losing item identity");
            Click(14);
            Check(Equals(Get(Get(Menu(), "Script")!, "Order")!.ToString(), "Custom"), "reorder enters free composition");
            Menu().receiveGamePadButton(Buttons.RightShoulder);
            Check((int)Get(Menu(), "First")! == 5, "controller advances five scenes");
            Click(31);
            Click(33);
            Click(400);
            Call(Menu(), "HandleControllerBack");
            Check(Equals(Get(Get(Menu(), "Script")!, "Mode")!.ToString(), "Cinema")
                && !(bool)Get(Get(Menu(), "Script")!, "Wedding")!, "cinema and wedding settings independent");
            Call(app, "OnLocaleChanged", true);
            Verify(13);
            Check((int)Get(Menu(), "First")! == 5, "locale refresh preserves director queue and selection");
            Call(Menu(), "HandleControllerBack");
            Check(Menu().GetType().Name == "GalleryCharacterMenu", "back returns to album");
            Call(app, "OpenEvent", New("EventIdentity", "Data/Events/Town", "90104"));
            Click(1012);
            Verify(10);
            Check(Equals(Get(Get(Menu(), "Act")!, "EventId"), "90104"), "detail starts at selected scene");
            Call(Menu(), "HandleControllerBack");
            Check(Menu().GetType().Name == "GalleryEventDetailMenu", "back returns to detail");
        }
        finally
        {
            Game1.uiViewport = originalSize;
            activeMenuField = null;
        }
    }

    private static void VerifyScenicWindowAndNavigation(object app, string mode)
    {
        // Open Abigail album and verify weather toggle button 1007 is removed
        Call(app, "OpenCharacter", "Abigail");
        Check(activeMenuField?.GetType().Name == "GalleryCharacterMenu", mode + "opened Abigail album for scenic window checks");
        object abigailPanel = Get(activeMenuField!, "leftPanel")!;
        Check(activeMenuField!.allClickableComponents.All(c => c.myID != 1007),
            mode + "Album no longer exposes intrusive top-right weather toggle component (1007)");

        var album = activeMenuField;
        var hotspot = ((Rectangle)Call(album!, "ToScreen", new Rectangle(576, 126, 38, 34))!).Center;
        var before = Get(album!, "CurrentVariant");
        album!.receiveLeftClick(hotspot.X, hotspot.Y);
        var preview = Get(album, "CurrentVariant");
        Check(!Equals(before, preview), mode + "preview cycles");
        album.receiveRightClick(hotspot.X, hotspot.Y);
        Check(ReferenceEquals(activeMenuField, album) && Equals(Get(album, "Pin"), preview), mode + "right click pins in place");
        album.receiveRightClick(hotspot.X, hotspot.Y);
        Check(ReferenceEquals(activeMenuField, album) && Get(album, "Pin") == null, mode + "right click unpins in place");
        album.receiveGamePadButton(Buttons.Y);
        Check(Equals(Get(album, "Pin"), preview), mode + "controller Y pins");
        album.receiveRightClick(0, 0);
        Check(!ReferenceEquals(activeMenuField, album), mode + "outside right click returns");
        Call(app, "OpenCharacter", "Abigail");

        // Headless DrawPhoto safety (null SpriteBatch)
        Call(abigailPanel, "DrawPhoto", null, 0.75f, 0, 0);

        ClickableComponent firstStory = activeMenuField.allClickableComponents.Single(c => c.myID == 2002);
        activeMenuField.receiveLeftClick(firstStory.bounds.Center.X, firstStory.bounds.Center.Y);
        Check(activeMenuField?.GetType().Name == "GalleryEventDetailMenu", mode + "opened Detail from Abigail Album");
        Check(activeMenuField!.allClickableComponents.All(c => c.myID != 1007),
            mode + "Detail page no longer exposes intrusive top-right weather toggle component (1007)");

        Check(Get(activeMenuField!, "branchProgress") is string, mode + "unlocked branching story shows progress");
        ClickableComponent music = activeMenuField.allClickableComponents.Single(c => c.myID == 1008);
        activeMenuField.receiveRightClick(music.bounds.Center.X, music.bounds.Center.Y);
        Check(activeMenuField?.GetType().Name == "GalleryQueryMenu"
            && Equals(Get(Get(Get(activeMenuField!, "state")!, "Filter")!, "Bgm"), "musicboxsong"),
            mode + "right-click music badge opens filtered stories");
        Call(app, "Back");
        Check(activeMenuField?.GetType().Name == "GalleryEventDetailMenu", mode + "return to music detail");

        // Keyboard/controller Left from Source (1004) reaches bottom-left ribbon directly
        Call(activeMenuField!, "FocusComponent", 1004);
        activeMenuField!.receiveKeyPress(Keys.Left);
        Check(activeMenuField.currentlySnappedComponent?.myID == 9100,
            mode + "Left from Source (1004) moves cleanly to Villagers ribbon tab (9100)");

        Call(app, "Close");
        Call(app, "Reset");
    }

    private static (object App, object PhotoStore, object FavStore, object NameStore, FakeProxy MonitorProxy) BuildApplicationFixture(bool unlockAll)
    {
        string[] npcNames =
        [
            "Abigail", "Sebastian", "Sam", "Haley", "Emily", "Maru", "Leah", "Penny", "Alex", "Elliott",
            "Harvey", "Shane", "Leo", "Krobus", "Linus", "Robin", "Demetrius", "Caroline", "Pierre", "Gus",
            "Clint", "Willy", "Evelyn"
        ];

        var chars = Array.CreateInstance(Type("GalleryCharacter"), npcNames.Length);
        var heartEventsList = new List<object>();

        for (int i = 0; i < npcNames.Length; i++)
        {
            string name = npcNames[i];
            bool met = name != "Leo";
            chars.SetValue(New("GalleryCharacter", name, name, met, met ? 1000 : 0), i);

            if (name == "Abigail")
            {
                for (int e = 1; e <= 13; e++)
                    heartEventsList.Add(MakeGalleryEvent($"901{e:D2}", "Town", $"901{e:D2}/f Abigail {e * 200}", name, e * 200));
            }
            else
            {
                string id = name == "Sebastian" ? "92001" : $"93{i:D3}";
                string loc = name == "Sebastian" ? "Mountain" : "Town";
                heartEventsList.Add(MakeGalleryEvent(id, loc, $"{id}/f {name} 500", name, 500));
            }
        }

        var eventsArr = Array.CreateInstance(Type("GalleryEvent"), heartEventsList.Count);
        for (int i = 0; i < heartEventsList.Count; i++)
            eventsArr.SetValue(heartEventsList[i], i);

        object catalogSnapshot = New("GalleryCatalog", chars, eventsArr, Array.CreateInstance(Type("GalleryEvent"), 0));

        IMonitor monitor = DispatchProxy.Create<IMonitor, FakeProxy>();
        IModHelper helper = DispatchProxy.Create<IModHelper, FakeProxy>();
        ITranslationHelper i18n = DispatchProxy.Create<ITranslationHelper, DraftTranslation>();
        ((FakeProxy)(object)helper).Values["get_Translation"] = i18n;
        ((FakeProxy)(object)helper).Values["get_DirectoryPath"] = "";

        object catalogCache = FormatterServices.GetUninitializedObject(Type("GalleryCatalogCache"));
        currentCatalogFixture = catalogSnapshot;

        object inMemFs = New("InMemoryStorageFileSystem");
        object profile = New("SaveProfileKey", 77UL, 9001L);
        string virtualRoot = Path.Combine(Path.GetTempPath(), "InMemStage4-" + Guid.NewGuid().ToString("N"));
        object photoStore = New("EventPhotoStore", Path.Combine(virtualRoot, "photos"), profile, (Action<string>)(_ => { }), inMemFs);
        object photos = New("GalleryPhotos", helper, monitor, (Action<string, bool>)((_, _) => { }));
        Set(photos, "store", photoStore);

        object favStore = New("FavoriteEventStore", Path.Combine(virtualRoot, "user-data"), (Action<string>)(_ => { }), inMemFs);
        object nameStore = New("EventNameStore", Path.Combine(virtualRoot, "user-data"), (Action<string>)(_ => { }));
        Set(nameStore, "names", new Dictionary<string, string>(StringComparer.Ordinal));

        object coordinator = FormatterServices.GetUninitializedObject(Type("ReplayCoordinator"));
        object replayService = New("ReplayService", helper, monitor, coordinator,
            (Func<bool>)(() => true), (Func<bool>)(() => false), (Func<bool>)(() => unlockAll), (Func<bool>)(() => false), null);

        object appearance = typeof(DispatchProxy).GetMethods()
            .Single(m => m.Name == "Create" && m.IsGenericMethodDefinition && m.GetParameters().Length == 0)
            .MakeGenericMethod(Type("Appearance.ICharacterAppearance"), typeof(FakeProxy))
            .Invoke(null, null)!;
        Texture2D dummyTex = (Texture2D)FormatterServices.GetUninitializedObject(typeof(Texture2D));
        object textures = New("GalleryTextures", dummyTex, dummyTex, dummyTex, dummyTex, dummyTex, dummyTex, dummyTex, dummyTex);

        var resolvedParam = System.Linq.Expressions.Expression.Parameter(Type("ResolvedEvent"), "resolved");
        object sampleDisplay = New("EventSourceDisplay", "Vanilla", "Confirmed", Array.Empty<string>());
        Delegate sourceDetails = System.Linq.Expressions.Expression.Lambda(
            typeof(Func<,>).MakeGenericType(Type("ResolvedEvent"), Type("EventSourceDisplay")),
            System.Linq.Expressions.Expression.Constant(sampleDisplay, Type("EventSourceDisplay")),
            resolvedParam).Compile();

        object app = New("GalleryApplication", helper, monitor, catalogCache, photos, replayService,
            (Func<bool>)(() => unlockAll), (Action)(() => { }), appearance, sourceDetails, nameStore, favStore);
        Set(app, "Scripts", New("DirectorScriptStore", Path.Combine(virtualRoot, "user-data"), (Action<string>)(_ => { }), inMemFs));
        Set(app, "ScenicPins", New("ScenicPinStore", Path.Combine(virtualRoot, "user-data"), (Action<string>)(_ => { }), inMemFs));
        Set(app, "textures", textures);

        return (app, photoStore, favStore, nameStore, (FakeProxy)(object)monitor);
    }

    private static object MakeGalleryEvent(string id, string location, string rawKey, string npc, int points)
    {
        object identity = New("EventIdentity", "Data/Events/" + location, id);
        string script = $"musicboxsong/0 0/{npc} 5 5 2 farmer 5 6 0/speak {npc} \"Hello {id}#$q 10 null#Pick?#$r 10 5 yes#Yes#$r 11 -5 no#No\"/end";
        object fragments = New("EventFragments", new[] { script }, Array.Empty<string>(), null, null, null, null);
        object resolved = New("ResolvedEvent", identity, location, rawKey, script, fragments, "def-" + id, "scr-" + id);
        var owners = Array.CreateInstance(Type("EventOwner"), 1);
        owners.SetValue(New("EventOwner", npc, (int?)points), 0);
        object ownership = New("EventOwnership", Enum.Parse(Type("OwnershipKind"), "Direct"), owners, "direct");
        object ev = New("GalleryEvent", resolved, ownership);
        Set(ev, "Kind", Enum.Parse(Type("StoryKind"), "Heart"));
        Set(ev, "RelatedNpcNames", new[] { npc });
        return ev;
    }

    private static bool SkipVoid() => false;
    private static bool ReturnTrue(ref bool __result) { __result = true; return false; }
    private static bool GetCatalogFixture(ref object __result) { __result = currentCatalogFixture!; return false; }
    private static bool EmptyConditions(ref object __result)
    {
        __result = Array.CreateInstance(Type("ConditionDisplayItem"), 0);
        return false;
    }
    private static bool GetActiveMenu(ref IClickableMenu? __result) { __result = activeMenuField; return false; }
    private static bool SetActiveMenu(IClickableMenu? __0) { activeMenuField = __0; return false; }
    private static bool GetMouseX(ref int __result) { __result = cursor.X; return false; }
    private static bool GetMouseY(ref int __result) { __result = cursor.Y; return false; }
    private static bool SnapCursor(IClickableMenu __instance)
    {
        if (__instance.currentlySnappedComponent is { } c)
            cursor = c.bounds.Center;
        return false;
    }
    private static bool MeasureFakeString(string? __0, ref Vector2 __result)
    {
        __result = new Vector2((__0?.Length ?? 0) * 10f, 28f);
        return false;
    }
    private static bool IdentityParseText(string? __0, ref string __result)
    {
        __result = __0 ?? "";
        return false;
    }
    private static bool RecordSound(string __0)
    {
        playedSounds.Add(__0);
        return false;
    }
    private static bool InitCharacterNames(object __instance, object[] __args)
    {
        var names = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (object ch in (IEnumerable)Get(__args[0], "Characters")!)
        {
            string n = (string)Get(ch, "Name")!;
            names[n] = (string)Get(ch, "DisplayName")!;
        }
        Set(__instance, "names", names);
        Set(__instance, "aliases", new Dictionary<string, string>(StringComparer.Ordinal));
        Set(__instance, "sceneAliases", Activator.CreateInstance(
            typeof(Dictionary<,>).MakeGenericType(Type("EventIdentity"), typeof(Dictionary<string, string>))));
        Set(__instance, "i18n", __args[1]);
        return false;
    }

    private static Type Type(string name) => mod.GetType("StardewGallery." + name, true)!;
    private static object New(string name, params object?[] args) => Activator.CreateInstance(Type(name), Flags, null, args, null)!;
    private static object? Call(object target, string name, params object?[] args)
    {
        Type t = target as Type ?? target.GetType();
        MethodInfo method = t.GetMethods(Flags).Single(m => m.Name == name && m.GetParameters().Length == args.Length);
        return method.Invoke(target is Type ? null : target, args);
    }
    private static object? Get(object target, string name)
    {
        object? inst = target is Type ? null : target;
        for (Type? t = target as Type ?? target.GetType(); t is not null; t = t.BaseType)
        {
            if (t.GetProperty(name, Flags) is { } p) return p.GetValue(inst);
            if (t.GetField(name, Flags) is { } f) return f.GetValue(inst);
        }
        throw new MissingMemberException(target.GetType().Name, name);
    }
    private static void Set(object target, string name, object? value)
    {
        object? inst = target is Type ? null : target;
        for (Type? t = target as Type ?? target.GetType(); t is not null; t = t.BaseType)
        {
            if (t.GetProperty(name, Flags) is { CanWrite: true } p) { p.SetValue(inst, value); return; }
            if ((t.GetField(name, Flags) ?? t.GetField("<" + name + ">k__BackingField", Flags)) is { } f) { f.SetValue(inst, value); return; }
        }
        throw new MissingMemberException(target.GetType().Name, name);
    }
    // Exact 1.6.15 Game1.updateActiveMenu fresh controller button dispatch contract:
    // receiveGamePadButton -> conditional A/X mouse emulation -> mapGamePadButtonToKey receiveKeyPress.
    private static void PressControllerButton(IClickableMenu menu, Buttons button)
    {
        activeMenuField = menu;
        menu.receiveGamePadButton(button);
        if (!ReferenceEquals(activeMenuField, menu))
            return;
        if (!menu.areGamePadControlsImplemented())
        {
            if (button == Buttons.A)
                menu.receiveLeftClick(cursor.X, cursor.Y);
            else if (button == Buttons.X)
                menu.receiveRightClick(cursor.X, cursor.Y);
        }
        if (ReferenceEquals(activeMenuField, menu))
            menu.receiveKeyPress(Utility.mapGamePadButtonToKey(button));
    }

    private sealed class DummyMenu() : IClickableMenu(0, 0, 100, 100, false);

    private static void Check(bool condition, string message)
    {
        assertions++;
        if (!condition)
            throw new InvalidOperationException("Stage4RuntimeChecks failed: " + message);
    }
}

public class JukeboxAudioProbe : DispatchProxy
{
    public bool Playing, Paused;
    public int Stops, Resumes;
    public float Volume;
    public string? CueName;

    protected override object? Invoke(MethodInfo? method, object?[]? args)
    {
        switch (method!.Name)
        {
            case "Play": Playing = true; break;
            case "Pause": Playing = false; Paused = true; break;
            case "Resume": Playing = true; Paused = false; Resumes++; break;
            case "Stop": Playing = false; Stops++; break;
            case "SetVolume": Volume = (float)args![0]!; break;
            case "get_Name": return CueName;
            case "get_IsPlaying": return Playing;
            case "get_IsPaused": return Paused;
            case "get_IsStopped": return !Playing && !Paused;
        }
        return null;
    }
}

public class FlakyStorageProxy : DispatchProxy
{
    public object Inner = null!;
    public int FailNextWrites, FailNextReads;

    protected override object? Invoke(MethodInfo? method, object?[]? args)
    {
        if (method!.Name == "ReadAllText" && FailNextReads > 0)
        {
            FailNextReads--;
            throw new IOException("Simulated transient read failure.");
        }
        if (method.Name == "WriteNewFlushed" && FailNextWrites > 0)
        {
            FailNextWrites--;
            throw new IOException("Simulated transient write failure.");
        }
        try { return method.Invoke(Inner, args); }
        catch (TargetInvocationException ex) when (ex.InnerException is not null) { throw ex.InnerException; }
    }
}
