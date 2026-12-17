using Microsoft.Xna.Framework;
using StardewValley;
using StardewValley.Buffs;
using StardewValley.Locations;
using StardewValley.Objects;
using StardewValley.Quests;

namespace StardewGallery;

internal sealed class ReplaySnapshot
{
    internal string LocationName { get; private init; } = "";
    internal GameLocation Location { get; private init; } = null!;
    internal Vector2 Tile { get; private init; }
    private Vector2 Position { get; init; }
    private Vector2 PositionBeforeEvent { get; init; }
    private int OrientationBeforeEvent { get; init; }
    private string? LocationBeforeForcedEvent { get; init; }
    private int Facing { get; init; }
    private int Time { get; init; }
    private string Season { get; init; } = "";
    private int Day { get; init; }
    private int Year { get; init; }
    private int Money { get; init; }
    private int TotalMoneyEarned { get; init; }
    private uint IndividualMoneyEarned { get; init; }
    private int[] Achievements { get; init; } = [];
    private int Health { get; init; }
    private int MaxHealth { get; init; }
    private float Stamina { get; init; }
    private int MaxStamina { get; init; }
    private int CurrentToolIndex { get; init; }
    private HashSet<string> EventsSeen { get; init; } = [];
    private HashSet<string> EventsSeenThisLocation { get; init; } = [];
    private Dictionary<string, FriendshipState> Friendships { get; init; } = [];
    private sealed class InventoryState(Item item)
    {
        internal Item Instance => item;
        private readonly int stack = item.Stack;
        private readonly int quality = item.Quality;
        private readonly int upgrade = (item as Tool)?.UpgradeLevel ?? 0;
        private readonly KeyValuePair<string, string>[] data = item.modData.Pairs.ToArray();
        private readonly AttachmentState?[]? attachments = (item as Tool)?.attachments?
            .Select(value => value is null ? null : new AttachmentState(value, value.Stack, value.Quality, value.uses.Value)).ToArray();

        internal bool Matches()
        {
            if (item.Stack != stack || item.Quality != quality || item.modData.Pairs.Count() != data.Length
                || data.Any(p => !item.modData.TryGetValue(p.Key, out var value) || p.Value != value)) return false;
            if (item is not Tool tool) return true;
            if (tool.UpgradeLevel != upgrade || (tool.attachments?.Count ?? 0) != (attachments?.Length ?? 0)) return false;
            if (attachments == null) return true;
            for (int i = 0; i < attachments.Length; i++)
            {
                var expected = attachments[i];
                var actual = tool.attachments![i];
                if (!ReferenceEquals(actual, expected?.Instance)) return false;
                if (expected != null && (actual.Stack != expected.Stack || actual.Quality != expected.Quality
                    || actual.uses.Value != expected.Uses)) return false;
            }
            return true;
        }

        internal void Restore()
        {
            if (item.Stack != stack) item.Stack = stack;
            if (item.Quality != quality) item.Quality = quality;
            item.modData.Clear();
            foreach (var pair in data)
                item.modData[pair.Key] = pair.Value;
            if (item is not Tool tool) return;
            if (tool.UpgradeLevel != upgrade) tool.UpgradeLevel = upgrade;
            if (attachments is null) return;
            if (tool.AttachmentSlotsCount != attachments.Length)
                tool.AttachmentSlotsCount = attachments.Length;
            for (int i = 0; i < attachments.Length; i++)
            {
                AttachmentState? state = attachments[i];
                tool.attachments[i] = state?.Instance;
                if (state is null) continue;
                state.Instance.Stack = state.Stack;
                state.Instance.Quality = state.Quality;
                state.Instance.uses.Value = state.Uses;
            }
        }
    }

    private sealed record AttachmentState(StardewValley.Object Instance, int Stack, int Quality, int Uses);

    private InventoryState?[] Items { get; init; } = [];
    private HashSet<string> MailReceived { get; init; } = [];
    private HashSet<string> MailForTomorrow { get; init; } = [];
    private string[] Mailbox { get; init; } = [];
    private HashSet<string> DialogueAnswers { get; init; } = [];
    private Dictionary<string, int> ActiveDialogueEvents { get; init; } = [];
    private Dictionary<string, int> PreviousDialogueEvents { get; init; } = [];
    private Dictionary<string, int> CookingRecipes { get; init; } = [];
    private Dictionary<string, int> CraftingRecipes { get; init; } = [];
    private int[] Experience { get; init; } = [];
    private HashSet<int> Professions { get; init; } = [];
    private string[] SpecialItems { get; init; } = [];
    private string[] SpecialBigCraftables { get; init; } = [];
    private ReplayQuestState[] Quests { get; init; } = [];
    private Vector2 DrawOffset { get; init; }
    private bool IgnoreMovementAnimation { get; init; }
    private bool IgnoreCollisions { get; init; }
    private bool CanOnlyWalk { get; init; }
    private Color AmbientLight { get; init; }
    private Color BackgroundColor { get; init; }
    private float FlashAlpha { get; init; }
    private bool DisplayFarmer { get; init; }
    private bool DisplayHud { get; init; }
    private bool ViewportFreeze { get; init; }
    private bool FreezeControls { get; init; }
    private bool MessagePause { get; init; }
    private float PauseTime { get; init; }
    private int NoMovementPause { get; init; }
    private int MovementPause { get; init; }
    private float MouseCursorTransparency { get; init; }
    private HashSet<string> TriggerActionsRun { get; init; } = [];
    private HashSet<string> SongsHeard { get; init; } = [];
    private HashSet<string> LocationsVisited { get; init; } = [];
    private Dictionary<string, uint> Stats { get; init; } = [];
    private Dictionary<string, (Buff Instance, int MillisecondsDuration)> Buffs { get; init; } = [];
    private List<(Furniture Furniture, bool IsOn)> Fireplaces { get; init; } = [];
    private readonly Dictionary<GameLocation, (string? Key, GameLocation.afterQuestionBehavior? After)> questions =
        new(ReferenceEqualityComparer.Instance);
    private bool IsQuestion { get; init; }
    private bool DialogueUp { get; init; }
    private bool DialogueTyping { get; init; }
    private int CurrentQuestion { get; init; }
    private Game1.afterFadeFunction? AfterDialogues { get; init; }

    internal void RestoreDialogueState()
    {
        Game1.isQuestion = IsQuestion;
        Game1.dialogueUp = DialogueUp;
        Game1.dialogueTyping = DialogueTyping;
        Game1.currentQuestionChoice = CurrentQuestion;
        Game1.afterDialogues = AfterDialogues;
        foreach (var (location, state) in questions)
        {
            location.lastQuestionKey = state.Key;
            location.afterQuestion = state.After;
        }
    }

    internal void TrackScene(GameLocation? scene)
    {
        if (scene == null || !questions.TryAdd(scene, (scene.lastQuestionKey, scene.afterQuestion))
            || scene is not DecoratableLocation location) return;
        foreach (var item in location.furniture)
            if (item.furniture_type.Value == Furniture.fireplace && !Fireplaces.Any(f => ReferenceEquals(f.Furniture, item)))
                Fireplaces.Add((item, item.IsOn));
    }

    internal DirectorBaseline OriginalFlags => new(EventsSeen, DialogueAnswers, MailReceived,
        ActiveDialogueEvents.Keys.ToHashSet(StringComparer.Ordinal));

    internal void VerifyDirectorState(bool position)
    {
        Farmer player = Game1.player;
        if (player.Money != Money || player.team.totalMoneyEarned.Value != TotalMoneyEarned
            || !EventsSeen.SetEquals(player.eventsSeen) || !DialogueAnswers.SetEquals(player.dialogueQuestionsAnswered)
            || !MailReceived.SetEquals(player.mailReceived) || !MailForTomorrow.SetEquals(player.mailForTomorrow)
            || !Mailbox.SequenceEqual(player.mailbox) || !TriggerActionsRun.SetEquals(player.triggerActionsRun)
            || player.activeDialogueEvents.Count() != ActiveDialogueEvents.Count
            || ActiveDialogueEvents.Any(p => !player.activeDialogueEvents.TryGetValue(p.Key, out int v) || p.Value != v)
            || !player.questLog.SequenceEqual(Quests.Select(q => q.Quest))
            || player.friendshipData.Count() != Friendships.Count
            || Friendships.Any(pair => !player.friendshipData.TryGetValue(pair.Key, out Friendship f)
                || FriendshipState.Capture(f) != pair.Value)
            || player.Items.Count < Items.Length || player.Items.Skip(Items.Length).Any(item => item != null)
            || Items.Where((item, i) => !ReferenceEquals(player.Items[i], item?.Instance) || item?.Matches() == false).Any()
            || player.buffs.AppliedBuffs.Count != Buffs.Count
            || Buffs.Any(pair => !player.buffs.AppliedBuffs.TryGetValue(pair.Key, out var actual)
                || !ReferenceEquals(actual, pair.Value.Instance) || actual.millisecondsDuration != pair.Value.MillisecondsDuration)
            || Fireplaces.Any(pair => pair.Furniture.IsOn != pair.IsOn)
            || Game1.timeOfDay != Time || Game1.year != Year || Game1.dayOfMonth != Day || Game1.currentSeason != Season
            || position && (Game1.currentLocation != Location || player.Position != Position || player.FacingDirection != Facing))
            throw new InvalidOperationException("Director player state does not match the pre-show snapshot.");
    }

    /// <param name="scene">The replay location; native event setup can light its real fireplace.</param>
    internal static ReplaySnapshot Capture(GameLocation? scene = null)
    {
        ReplaySnapshot snapshot = CapturePlayer();
        snapshot.TrackScene(Game1.currentLocation);
        snapshot.TrackScene(scene);
        return snapshot;
    }

    private static ReplaySnapshot CapturePlayer() => new()
    {
        IsQuestion = Game1.isQuestion,
        DialogueUp = Game1.dialogueUp,
        DialogueTyping = Game1.dialogueTyping,
        CurrentQuestion = Game1.currentQuestionChoice,
        AfterDialogues = Game1.afterDialogues,
        LocationName = Game1.currentLocation.NameOrUniqueName,
        Location = Game1.currentLocation,
        Tile = Game1.player.Tile,
        Position = Game1.player.Position,
        PositionBeforeEvent = Game1.player.positionBeforeEvent,
        OrientationBeforeEvent = Game1.player.orientationBeforeEvent,
        LocationBeforeForcedEvent = Game1.player.locationBeforeForcedEvent.Value,
        Facing = Game1.player.FacingDirection,
        Time = Game1.timeOfDay,
        Season = Game1.currentSeason,
        Day = Game1.dayOfMonth,
        Year = Game1.year,
        Money = Game1.player.Money,
        TotalMoneyEarned = Game1.player.team.totalMoneyEarned.Value,
        IndividualMoneyEarned = Game1.player.stats.IndividualMoneyEarned,
        Achievements = Game1.player.achievements.ToArray(),
        Health = Game1.player.health,
        MaxHealth = Game1.player.maxHealth,
        Stamina = Game1.player.Stamina,
        MaxStamina = Game1.player.maxStamina.Value,
        CurrentToolIndex = Game1.player.CurrentToolIndex,
        EventsSeen = Game1.player.eventsSeen.ToHashSet(StringComparer.Ordinal),
        EventsSeenThisLocation = Game1.eventsSeenSinceLastLocationChange.ToHashSet(StringComparer.Ordinal),
        Friendships = Game1.player.friendshipData.Keys.ToDictionary(name => name, name => FriendshipState.Capture(Game1.player.friendshipData[name]), StringComparer.Ordinal),
        Items = Game1.player.Items.Select(item => item is null ? null : new InventoryState(item)).ToArray(),
        MailReceived = Game1.player.mailReceived.ToHashSet(StringComparer.Ordinal),
        MailForTomorrow = Game1.player.mailForTomorrow.ToHashSet(StringComparer.Ordinal),
        Mailbox = Game1.player.mailbox.ToArray(),
        DialogueAnswers = Game1.player.dialogueQuestionsAnswered.ToHashSet(StringComparer.Ordinal),
        ActiveDialogueEvents = Game1.player.activeDialogueEvents.Keys.ToDictionary(key => key, key => Game1.player.activeDialogueEvents[key], StringComparer.Ordinal),
        PreviousDialogueEvents = Game1.player.previousActiveDialogueEvents.Keys.ToDictionary(key => key, key => Game1.player.previousActiveDialogueEvents[key], StringComparer.Ordinal),
        CookingRecipes = Game1.player.cookingRecipes.Keys.ToDictionary(key => key, key => Game1.player.cookingRecipes[key], StringComparer.Ordinal),
        CraftingRecipes = Game1.player.craftingRecipes.Keys.ToDictionary(key => key, key => Game1.player.craftingRecipes[key], StringComparer.Ordinal),
        Experience = Game1.player.experiencePoints.ToArray(),
        Professions = Game1.player.professions.ToHashSet(),
        SpecialItems = Game1.player.specialItems.ToArray(),
        SpecialBigCraftables = Game1.player.specialBigCraftables.ToArray(),
        Quests = Game1.player.questLog.Select(ReplayQuestState.Capture).ToArray(),
        DrawOffset = Game1.player.drawOffset,
        IgnoreMovementAnimation = Game1.player.ignoreMovementAnimation,
        IgnoreCollisions = Game1.player.ignoreCollisions,
        CanOnlyWalk = Game1.player.canOnlyWalk,
        AmbientLight = Game1.ambientLight,
        BackgroundColor = Game1.bgColor,
        FlashAlpha = Game1.flashAlpha,
        DisplayFarmer = Game1.displayFarmer,
        DisplayHud = Game1.displayHUD,
        ViewportFreeze = Game1.viewportFreeze,
        FreezeControls = Game1.freezeControls,
        MessagePause = Game1.messagePause,
        PauseTime = Game1.pauseTime,
        NoMovementPause = Game1.player.noMovementPause,
        MovementPause = Game1.player.movementPause,
        MouseCursorTransparency = Game1.mouseCursorTransparency,
        // Event music unlocks jukebox songs, entering a location records a visit, and dialogue
        // actions or food (farmerEat) change trigger, stat and buff state outside the event cast.
        TriggerActionsRun = Game1.player.triggerActionsRun.ToHashSet(StringComparer.Ordinal),
        SongsHeard = Game1.player.songsHeard.ToHashSet(StringComparer.Ordinal),
        LocationsVisited = Game1.player.locationsVisited.ToHashSet(StringComparer.Ordinal),
        Stats = Game1.player.stats.Values.ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.OrdinalIgnoreCase),
        Buffs = Game1.player.buffs.AppliedBuffs.ToDictionary(pair => pair.Key, pair => (pair.Value, pair.Value.millisecondsDuration))
    };

    internal void RestorePlayer()
    {
        Game1.timeOfDay = Time;
        Game1.currentSeason = Season;
        Game1.dayOfMonth = Day;
        Game1.year = Year;
        // Both Money and totalMoneyEarned setters grant rewards when increased.
        Game1.player._money = Money;
        Game1.player.team.totalMoneyEarned.Value = TotalMoneyEarned;
        Game1.player.stats.Set("individualMoneyEarned", IndividualMoneyEarned);
        Replace(Game1.player.achievements, Achievements);
        Game1.player.health = Health;
        Game1.player.maxHealth = MaxHealth;
        Game1.player.Stamina = Stamina;
        Game1.player.maxStamina.Value = MaxStamina;
        Game1.player.CurrentToolIndex = CurrentToolIndex;
        Replace(Game1.player.eventsSeen, EventsSeen);
        Replace(Game1.eventsSeenSinceLastLocationChange, EventsSeenThisLocation);
        Replace(Game1.player.mailReceived, MailReceived);
        Replace(Game1.player.mailForTomorrow, MailForTomorrow);
        Replace(Game1.player.mailbox, Mailbox);
        Replace(Game1.player.dialogueQuestionsAnswered, DialogueAnswers);
        Replace(Game1.player.activeDialogueEvents, ActiveDialogueEvents);
        Replace(Game1.player.previousActiveDialogueEvents, PreviousDialogueEvents);
        Replace(Game1.player.cookingRecipes, CookingRecipes);
        Replace(Game1.player.craftingRecipes, CraftingRecipes);
        Replace(Game1.player.professions, Professions);
        Replace(Game1.player.specialItems, SpecialItems);
        Replace(Game1.player.specialBigCraftables, SpecialBigCraftables);
        foreach (ReplayQuestState quest in Quests)
            quest.Restore();
        Replace(Game1.player.questLog, Quests.Select(quest => quest.Quest));
        for (int i = 0; i < Math.Min(Experience.Length, Game1.player.experiencePoints.Count); i++)
            Game1.player.experiencePoints[i] = Experience[i];

        foreach (string name in Game1.player.friendshipData.Keys.Where(name => !Friendships.ContainsKey(name)).ToArray())
            Game1.player.friendshipData.Remove(name);
        foreach ((string name, FriendshipState state) in Friendships)
        {
            if (!Game1.player.friendshipData.TryGetValue(name, out Friendship? friendship))
                Game1.player.friendshipData[name] = friendship = new Friendship();
            state.Restore(friendship);
        }

        // Put back the original instances. Item.getOne() copies drop state such as fishing rod bait/tackle
        // and slingshot ammo, so cloning would lose real inventory on every replay.
        for (int i = 0; i < Game1.player.Items.Count; i++)
        {
            InventoryState? state = i < Items.Length ? Items[i] : null;
            Item? item = state?.Instance;
            if (!ReferenceEquals(Game1.player.Items[i], item))
                Game1.player.Items[i] = item;
            state?.Restore();
        }

        Replace(Game1.player.triggerActionsRun, TriggerActionsRun);
        Replace(Game1.player.songsHeard, SongsHeard);
        Replace(Game1.player.locationsVisited, LocationsVisited);
        Game1.player.stats.Values.Clear();
        foreach ((string key, uint value) in Stats)
            Game1.player.stats.Values[key] = value;
        foreach (string id in Game1.player.buffs.AppliedBuffs.Keys.ToArray())
            if (!Buffs.TryGetValue(id, out var original) || !ReferenceEquals(original.Instance, Game1.player.buffs.AppliedBuffs[id]))
                Game1.player.buffs.Remove(id);
        foreach (var (id, state) in Buffs)
        {
            state.Instance.millisecondsDuration = state.MillisecondsDuration;
            if (!Game1.player.buffs.AppliedBuffs.ContainsKey(id))
                Game1.player.buffs.Apply(state.Instance);
        }
        foreach ((Furniture fireplace, bool isOn) in Fireplaces)
        {
            if (fireplace.IsOn == isOn)
                continue;
            fireplace.IsOn = isOn;
            fireplace.setFireplace(playSound: false);
        }
    }

    internal void RestorePositionAndPresentation()
    {
        Game1.player.Position = Position;
        Game1.player.positionBeforeEvent = PositionBeforeEvent;
        Game1.player.orientationBeforeEvent = OrientationBeforeEvent;
        Game1.player.locationBeforeForcedEvent.Value = LocationBeforeForcedEvent;
        Game1.player.faceDirection(Facing);
        RestorePresentation();
    }

    internal void RestorePresentation()
    {
        RestoreDialogueState();
        Game1.fadeToBlack = false;
        Game1.fadeIn = false;
        Game1.globalFade = false;
        Game1.nonWarpFade = false;
        Game1.fadeToBlackAlpha = 0;
        Game1.eventUp = false;
        Game1.displayFarmer = DisplayFarmer;
        Game1.displayHUD = DisplayHud;
        Game1.viewportFreeze = ViewportFreeze;
        Game1.messagePause = MessagePause;
        Game1.pauseTime = PauseTime;
        Game1.mouseCursorTransparency = MouseCursorTransparency;
        Game1.player.forceCanMove();
        Game1.freezeControls = FreezeControls;
        Game1.player.noMovementPause = NoMovementPause;
        Game1.player.movementPause = MovementPause;
        Game1.player.drawOffset = DrawOffset;
        Game1.player.ignoreMovementAnimation = IgnoreMovementAnimation;
        Game1.player.ignoreCollisions = IgnoreCollisions;
        Game1.player.canOnlyWalk = CanOnlyWalk;
        Game1.ambientLight = AmbientLight;
        Game1.bgColor = BackgroundColor;
        Game1.flashAlpha = FlashAlpha;
    }

    private static void Replace<T>(ICollection<T> target, IEnumerable<T> values)
    {
        target.Clear();
        foreach (T value in values)
            target.Add(value);
    }

    private static void Replace(StardewValley.Network.NetStringDictionary<int, Netcode.NetInt> target, IReadOnlyDictionary<string, int> values)
    {
        target.Clear();
        foreach ((string key, int value) in values)
            target[key] = value;
    }
}

internal sealed record FriendshipState(int Points, int GiftsThisWeek, int GiftsToday, bool TalkedToToday, FriendshipStatus Status)
{
    internal static FriendshipState Capture(Friendship value) => new(value.Points, value.GiftsThisWeek, value.GiftsToday, value.TalkedToToday, value.Status);
    internal void Restore(Friendship value)
    {
        value.Points = Points;
        value.GiftsThisWeek = GiftsThisWeek;
        value.GiftsToday = GiftsToday;
        value.TalkedToToday = TalkedToToday;
        value.Status = Status;
    }
}
