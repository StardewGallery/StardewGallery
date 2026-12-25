using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewGallery.Appearance;
using StardewModdingAPI;
using StardewValley;

namespace StardewGallery;

/// <summary>Session state belongs to the replay coordinator. Never claim a dialogue outside its own event.</summary>
internal sealed class CinemaPresentation(IModHelper helper, IMonitor monitor, ReplayCoordinator replay,
    Func<ModConfig> config, CharacterAppearance appearance, EventDefinitionSources sources)
{
    private readonly HashSet<string> logged = [];
    private readonly HashSet<string> spoken = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> scripted = new(StringComparer.OrdinalIgnoreCase);
    private Event? scene;
    private string[]? script;
    private bool pairedScript;
    private bool disabled, hasOtherBars;
    private int elapsed;
    private bool cinematicEvents, blackBars, unboxed, redesign;
    private string? lastSpeaker, decision;
    private int lastSpokenAt;
    internal bool CameraActive => cinematicEvents;

    internal (bool SameSpeaker, bool Change) Speak(NPC? npc)
    {
        string? next = npc?.Name;
        bool same = next != null && lastSpeaker == next && unchecked(Game1.ticks - lastSpokenAt) < 90;
        bool changed = cinematicEvents && lastSpeaker != null && next != null && next != lastSpeaker;
        lastSpeaker = next;
        lastSpokenAt = Game1.ticks;
        return (same, changed);
    }

    internal void SeenSpeaker() => lastSpokenAt = Game1.ticks;
    internal void Decision(string reason)
    {
        decision = reason;
        bool warning = reason is "hidden" or "changed" or "stale" or "unsupported" || reason.StartsWith("matcher-", StringComparison.Ordinal);
        if (!Settings.DebugDiagnostics && !warning) return;
        pendingDiagnostic = true;
        if (logged.Add("decision-" + reason))
            monitor.Log($"[Cinema] play={replay.Show?.Mode.ToString() ?? "Single"}, auto={replay.AutoRead}, speed={replay.SpeedMultiplier}, state={reason}.",
                warning ? LogLevel.Warn : LogLevel.Debug);
    }
    private string? recentFault, lastReason;
    private string outcome = "idle";
    private object? subtitle;
    private bool pendingDiagnostic;
    private int diagnosticCooldown;
    private CinemaPaint? paint;
    private int portraitRetry;
    internal CinemaPaint Paint => paint ??= new(Settings, key => Note("invalid-color-" + key));
    internal ModConfig Settings => config();
    internal ReplayCoordinator Replay => replay;
    internal ITranslationHelper I18n => helper.Translation;
    internal string? Pair { get; private set; }
    internal bool CanCreate => replay.CinemaEnabled && Settings.CinemaDialogueEnabled
        && replay.OwnsEvent(Game1.CurrentEvent) && (!ReferenceEquals(scene, Game1.CurrentEvent) || !disabled);
    internal bool Owns(Event? owner) => owner != null && ReferenceEquals(owner, Game1.CurrentEvent)
        && replay.OwnsEvent(owner) && replay.CinemaEnabled && Settings.CinemaDialogueEnabled && !disabled;

    internal object Diagnostics => new
    {
        Enabled = replay.CinemaEnabled, Director = replay.IsDirector, Dialogue = Settings.CinemaDialogueEnabled,
        Aspect = Settings.CinemaAspectRatio, Settings.CinemaCustomRatio, Settings.CinemaBarHeightPercent,
        Width = Game1.uiViewport.Width, Height = Game1.uiViewport.Height, UiScale = Game1.options?.uiScale,
        Bar = BarHeight, ExternalBars = hasOtherBars, Pair, Settings.CinemaBilingual, Subtitle = subtitle,
        Layout = Viewport, OutputWidth = Game1.graphics?.GraphicsDevice?.PresentationParameters.BackBufferWidth,
        OutputHeight = Game1.graphics?.GraphicsDevice?.PresentationParameters.BackBufferHeight,
        TargetWidth = Game1.game1?.uiScreen?.Width, TargetHeight = Game1.game1?.uiScreen?.Height,
        Mods = new { CinematicEvents = cinematicEvents, EventBlackBars = blackBars, Unboxed = unboxed, DialogueBoxRedesign = redesign },
        Reading = (Game1.activeClickableMenu as CinemaDialogueBox)?.ReadingDiagnostics,
        Language = LocalizedContentManager.CurrentLanguageCode.ToString(), Settings.CinemaAnimation,
        Settings.CinemaReadingSpeed, Settings.CinemaBilingualExtra, Settings.CinemaCameraBuffer, Settings.CinemaCameraBufferMs,
        Decision = decision, Result = outcome, Reason = lastReason, RecentFault = recentFault
    };

    internal int BarHeight => Viewport.Bar;
    internal CinemaViewport Viewport
    {
        get
        {
            int h = Game1.uiViewport.Height, w = Game1.uiViewport.Width;
            var screen = Game1.graphics?.GraphicsDevice?.PresentationParameters;
            var target = Game1.game1?.uiScreen;
            return CinemaViewport.Resolve(Settings, w, h, screen?.BackBufferWidth ?? 0,
                screen?.BackBufferHeight ?? 0, Game1.options?.uiScale ?? 1, target?.Width ?? 0, target?.Height ?? 0);
        }
    }

    internal void Reset()
    {
        scene = null;
        script = null;
        pairedScript = false;
        portraitRetry = 0;
        pendingDiagnostic = false;
        diagnosticCooldown = 0;
        Pair = null;
        elapsed = 0;
        disabled = hasOtherBars = false;
        lastSpeaker = decision = recentFault = null;
        cinematicEvents = blackBars = unboxed = redesign = false;
        subtitle = null;
        spoken.Clear();
        scripted.Clear();
        logged.Clear();
        paint = null;
        lastReason = null;
        outcome = "idle";
    }

    internal void Begin(Event? playing)
    {
        if (playing == null || ReferenceEquals(playing, scene)) return;
        int previous = replay.IsDirector ? elapsed : 0;
        Reset();
        scene = playing;
        elapsed = previous;
        if (!replay.CinemaEnabled || !Settings.CinemaDialogueEnabled)
        {
            outcome = "native";
            Note(replay.CinemaEnabled ? "dialogue-off" : "cinema-off");
        }
        else outcome = "ready";
        cinematicEvents = helper.ModRegistry.IsLoaded("ACharles.CinematicEvents");
        blackBars = helper.ModRegistry.IsLoaded("GZhynko.EventBlackBars");
        unboxed = helper.ModRegistry.IsLoaded("ACharles.DialogueUnboxed");
        redesign = helper.ModRegistry.IsLoaded("GZhynko.DialogueBoxRedesign");
        hasOtherBars = cinematicEvents || blackBars;
        if (!replay.CinemaEnabled) return;
        if (cinematicEvents && blackBars)
            monitor.LogOnce("[Cinema] " + helper.Translation.Get("cinema.bars-conflict"), LogLevel.Warn);
        if (unboxed && redesign)
            monitor.LogOnce("[Cinema] " + helper.Translation.Get("cinema.dialogue-conflict"), LogLevel.Warn);
        if (Settings.CinemaDialogueEnabled) Pair = ReadPair();
    }

    private string? ReadPair()
    {
        const string id = "QingGo.BilingualText";
        if (helper.ModRegistry.Get(id)?.Manifest.Version.ToString() != "2.5.0") return null;
        try
        {
            if (sources.LoadedDirectory(id) is not { } directory) return null;
            var file = new FileInfo(Path.Combine(directory, "config.json"));
            if (!file.Exists) return "en-zh";
            if (file.Length > 65536) return null;
            string? pair = Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(file.FullName))["BilingualMode"]?.ToString();
            return pair is null or "off" ? null : pair.ToLowerInvariant();
        }
        catch (Exception ex) { Note("bilingual-config-" + ex.GetType().Name); return null; }
    }

    internal void Tick()
    {
        if (replay.CinemaEnabled && !replay.IsScenePaused && elapsed < 24) elapsed++;
        if (diagnosticCooldown > 0) diagnosticCooldown--;
        if (portraitRetry > 0) portraitRetry--;
    }

    internal bool TakeDiagnosticRequest()
    {
        if (!pendingDiagnostic || diagnosticCooldown > 0) return false;
        pendingDiagnostic = false;
        diagnosticCooldown = 30;
        return true;
    }

    internal void DrawBars(SpriteBatch batch)
    {
        if (!replay.CinemaEnabled || !Settings.CinemaBars || replay.PlayingEvent == null || replay.IsScenePaused) return;
        float t = hasOtherBars ? 1f : elapsed / 24f;
        int height = (int)MathF.Round(BarHeight * t * t * (3 - 2 * t));
        if (height <= 0) return;
        var layout = Viewport;
        int w = Math.Max(layout.Width, Game1.uiViewport.Width), h = layout.Height;
        batch.Draw(Game1.staminaRect, new Rectangle(0, 0, w, height), Color.Black);
        batch.Draw(Game1.staminaRect, new Rectangle(0, h - height, w, height + Math.Max(0, Game1.uiViewport.Height - h)), Color.Black);
    }

    internal (bool Portrait, bool Name) Identify(NPC? speaker)
    {
        if (!ReferenceEquals(script, scene?.eventCommands))
        {
            script = scene?.eventCommands;
            scripted.Clear();
            pairedScript = false;
            foreach (string command in script ?? [])
            {
                if (Pair != null && command.Contains(" / ", StringComparison.Ordinal)) pairedScript = true;
                if (!command.StartsWith("speak ", StringComparison.OrdinalIgnoreCase)
                    && !command.StartsWith("splitSpeak ", StringComparison.OrdinalIgnoreCase)) continue;
                var args = ArgUtility.SplitBySpaceQuoteAware(command);
                if (args.Length > 2 && args[1] is not ("" or "null" or "farmer")) scripted.Add(args[1]);
            }
        }
        if (speaker == null) return default;
        spoken.Add(speaker.Name);
        return Settings.Speaker(spoken.Count > 1 || scripted.Any(id => !spoken.Contains(id)));
    }

    // Only inspect the active branch and page. The pack's very large generic content.json
    // isn't needed here, and its mere presence is not evidence of an active translation.
    internal string? PagePair(bool partial) => !partial && pairedScript ? Pair : null;

    internal CinemaPortrait? Portrait(Dialogue? dialogue)
    {
        if (dialogue is not { showPortrait: true, speaker: { } npc } || Game1.options?.showPortraits != true
            || dialogue.indexesWithoutPortrait?.Contains(dialogue.currentDialogueIndex) == true) return null;
        try
        {
            Texture2D? sheet = dialogue.overridePortrait ?? npc.Portrait;
            if (sheet == null || sheet.IsDisposed) return null;
            int frame = dialogue.getPortraitIndex();
            if (portraitRetry == 0 && (!replay.UseVanillaPortraits() || dialogue.overridePortrait == null))
            {
                try { return appearance.ReplayPortrait(npc, sheet, frame); }
                catch (Exception ex) { portraitRetry = 120; Fault("portrait-adapter", ex); }
            }
            return CinemaPortrait.Native(sheet, frame);
        }
        catch (Exception ex) { Fault("portrait", ex); return null; }
    }

    internal void Showing(int index, int count, bool bilingual, bool inBar, int scale, bool question)
    {
        outcome = "gallery";
        pendingDiagnostic = true;
        subtitle = new { Segment = index + 1, Segments = count, Bilingual = bilingual, InBar = inBar, Scale = scale, Question = question };
        if (Settings.CinemaBilingual && !bilingual) Note("single-track");
        if (!inBar && Settings.CinemaSubtitlePosition != "Picture") Note("picture-fit");
        Note(question ? "gallery-question" : "gallery-dialogue");
    }

    internal void Note(string reason)
    {
        if (!logged.Add(reason)) return;
        lastReason = reason;
        monitor.Log($"[Cinema] {reason}; mode={outcome}, aspect={Settings.CinemaAspectRatio}, bar={BarHeight}, ui={Game1.uiViewport.Width}x{Game1.uiViewport.Height}.", LogLevel.Debug);
    }

    internal void Fault(string stage, Exception error, bool release = false)
    {
        if (release) { disabled = true; outcome = "native-fallback"; }
        recentFault = lastReason = stage + "-" + error.GetType().Name;
        if (!logged.Add(recentFault)) return;
        pendingDiagnostic = true;
        diagnosticCooldown = 0;
        monitor.Log($"[Cinema] {recentFault}; mode={outcome}, aspect={Settings.CinemaAspectRatio}.", LogLevel.Warn);
    }
}

internal sealed record CinemaPortrait(Texture2D Texture, Rectangle Region, float Alpha)
{
    internal static CinemaPortrait? Native(Texture2D texture, int index) =>
        ReplayPortraitRules.TryGetPortraitSourceRegion(texture.Width, texture.Height, index, out var r)
            ? new(texture, new(r.X, r.Y, r.Width, r.Height), 1f) : null;
}
