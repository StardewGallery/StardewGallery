using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;

namespace StardewGallery;

/// <summary>A native dialogue with a different view. Only the base menu may pop a page or invoke an answer.</summary>
internal sealed class CinemaDialogueBox : DialogueBox
{
    private readonly CinemaPresentation? theater;
    private readonly Event? owner;
    private readonly record struct Page(string Raw, int Index, int Count, Response[]? Rows, bool Question, NPC? Speaker);
    private readonly record struct View(int Width, int Height, int Bar, SpriteFont Font, string Language, float UiScale);
    private Page page;
    private View view;
    private CinemaCaption? caption;
    private CinemaChoices? choices;
    private List<ClickableComponent>? borrowed;
    private Rectangle[]? originals;
    private int segment, autoTicks, readTarget, readSpeed;
    private double revealedMs;
    private CinemaReveal? animation;
    private bool holdSpeaker, speakerChange;
    internal string ReadingState { get; private set; } = "opening";
    internal object ReadingDiagnostics => new { ReadingState, Elapsed = autoTicks, Target = readTarget,
        Segment = segment + 1, Revealed = Complete, Drawn = drawn, speakerChange, manualChoice };
    private bool drawn, shownComplete, submitted, manualChoice;
    private Point? pointer;
    private CinemaSegment Cue => caption!.Segments[segment];

    internal CinemaDialogueBox(CinemaPresentation service, Dialogue dialogue) : base(dialogue) =>
        (theater, owner) = (service, Game1.CurrentEvent);
    internal CinemaDialogueBox(CinemaPresentation service, string message) : base(message) =>
        (theater, owner) = (service, Game1.CurrentEvent);
    internal CinemaDialogueBox(CinemaPresentation service, List<string> pages) : base(pages) =>
        (theater, owner) = (service, Game1.CurrentEvent);
    internal CinemaDialogueBox(CinemaPresentation service, string prompt, Response[] rows, int width) : base(prompt, rows, width) =>
        (theater, owner) = (service, Game1.CurrentEvent);

    internal bool Presenting => theater?.Owns(owner) == true;
    private bool Frozen => theater?.Replay.ShouldHideSceneUi == true;
    private bool Complete => animation == null || revealedMs >= animation.Duration;
    private bool Last => segment + 1 == caption?.Segments.Count;
    private bool Ready => !transitioning && safetyTimer <= 0 && questionFinishPauseTimer <= 0 && !submitted;
    private bool NativeComplete => characterIndexInDialogue >= page.Raw.Length - 1;
    private bool HasChoices => Ready && NativeComplete && shownComplete && Last && isQuestion && choices is { Drawn: true };
    internal bool NeedsManualChoice => manualChoice || !Presenting;
    internal bool TakeControl()
    {
        autoTicks = 0;
        if (Presenting && isQuestion && (!HasChoices || !Current)) return false;
        if (isQuestion) manualChoice = true;
        return true;
    }
    private Page CurrentPage() => new(getCurrentString() ?? "", characterDialogue?.currentDialogueIndex ?? -1,
        characterDialoguesBrokenUp?.Count ?? dialogues?.Count ?? 0, responses, isQuestion, characterDialogue?.speaker);
    private View CurrentView()
    {
        var window = theater!.Viewport;
        return new(window.Width, window.Height, window.Bar, Game1.smallFont,
            LocalizedContentManager.CurrentLanguageCode.ToString(), Game1.options.uiScale);
    }
    private bool Current => caption != null && CurrentPage() == page && CurrentView() == view
        && (choices == null || choices.Matches(responses));

    private void RestoreComponents()
    {
        if (borrowed != null && originals != null)
            for (int i = 0; i < Math.Min(borrowed.Count, originals.Length); i++) borrowed[i].bounds = originals[i];
        originals = null;
        borrowed = null;
    }

    private void BindComponents()
    {
        if (choices == null || responseCC == null || responseCC.Count != responses.Length) return;
        if (!ReferenceEquals(borrowed, responseCC))
        {
            RestoreComponents();
            borrowed = responseCC;
            originals = borrowed.Select(row => row.bounds).ToArray();
        }
        choices.Apply(borrowed);
    }

    private void Fail(string stage, Exception error)
    {
        RestoreComponents();
        theater!.Fault(stage, error, release: true);
        theater.Replay.PlayerTakesOver();
        choices = null;
        caption = null;
    }

    private void Arrange(Page next, View viewport, bool hasPortrait, bool showName)
    {
        bool same = caption != null && page == next;
        if (caption != null && !same) manualChoice = false;
        var old = same ? Cue : default;
        int elapsed = autoTicks, focus = choices?.Focus ?? -1;
        double reveal = revealedMs;
        if (same)
        {
            theater!.Replay.InvalidateHighlight();
            theater.Note(viewport != view ? "window-reflow" : "content-reflow");
            if (choices != null && !choices.Matches(responses)) manualChoice = true;
        }
        else
        {
            (holdSpeaker, speakerChange) = theater!.Speak(next.Speaker);
            submitted = false;
        }
        RestoreComponents();
        page = next;
        view = viewport;
        string raw = page.Raw;
        if (page.Speaker is { } speaker && !Game1.options.showPortraits)
        {
            string prefix = speaker.getName() + ": ";
            if (raw.StartsWith(prefix, StringComparison.Ordinal)) raw = raw[prefix.Length..];
        }
        // getCurrentString strips Environment.NewLine. Recover only an exact match on this page.
        string? source = characterDialoguesBrokenUp is { Count: > 0 } stack ? stack.Peek()
            : dialogues is { Count: > 0 } pages ? pages[0] : null;
        if (source != null && source.Contains(Environment.NewLine, StringComparison.Ordinal)
            && source.Trim().Replace(Environment.NewLine, "") == raw)
            raw = source.Trim();
        var service = theater!;
        bool partial = characterDialoguesBrokenUp?.Count > 1;
        if (!partial && characterDialogue != null && raw.Contains(" / ", StringComparison.Ordinal)
            && characterDialogue.getCurrentDialogue() is { } full && full.Trim().Length > raw.Length
            && full.Trim().EndsWith(raw, StringComparison.Ordinal)) partial = true;
        CinemaTracks tracks = CinemaText.Tracks(raw, service.PagePair(partial), viewport.Language, service.Settings.CinemaBilingual);
        choices = isQuestion && responses is { Length: > 0 }
            ? new CinemaChoices(service, responses, view.Width, view.Height) : null;
        string name = showName ? CinemaText.Tracks(page.Speaker?.displayName ?? "", service.Pair, viewport.Language, false).Main : "";
        caption = new(service.Settings, new(0, 0, view.Width, choices?.PromptBottom - 12 ?? view.Height),
            choices == null ? view.Bar : 0, tracks, name, hasPortrait);
        SetCue(same ? CinemaText.Relocate(caption.Segments, old) : 0);
        if (same)
        {
            choices?.RestoreFocus(focus);
            revealedMs = reveal;
            if (old == Cue) autoTicks = elapsed;
        }
        pointer = null;
    }

    private void SetCue(int index)
    {
        segment = index;
        autoTicks = readSpeed = readTarget = 0;
        revealedMs = 0;
        drawn = shownComplete = false;
        var service = theater!;
        try
        {
            animation = new CinemaReveal(service.Settings, Cue, index > 0 ? caption!.Segments[index - 1] : null,
                service.Replay.SpeedMultiplier);
        }
        catch (Exception ex) { animation = null; service.Fault("animation", ex); }
        service.Showing(index, caption!.Segments.Count, Cue.Other != null, caption.InBar, caption.Percent, isQuestion);
    }

    public override void update(GameTime time)
    {
        base.update(time);
        if (!Presenting || Frozen || transitioning || caption == null || !drawn || !Current
            || Game1.game1?.IsActive == false || GetChildMenu() != null || Game1.locationRequest != null
            || Game1.globalFade || Game1.nonWarpFade || Game1.fadeToBlackAlpha > 0) return;
        // Leave native transitions, pages and callbacks in charge. Only finish the text cursor
        // once the box has opened and the gallery has actually drawn this page.
        if (!NativeComplete && (theater!.Settings.CinemaAnimation != "Typewriter" || Complete))
            characterIndexInDialogue = Math.Max(0, page.Raw.Length - 1);
        if (!Complete)
        {
            int speed = theater!.Replay.SpeedMultiplier;
            revealedMs += time.ElapsedGameTime.TotalMilliseconds * speed;
            if (speed >= 4 && theater.Settings.CinemaAnimation == "Fade") revealedMs = animation!.Duration;
        }
    }

    private void DrawCaption(SpriteBatch b, CinemaPresentation service, CinemaPortrait? image)
    {
        var shown = Cue;
        float alpha = 1, second = 1, marker = 1;
        if (animation != null)
        {
            try
            {
                shown = animation.Visible(Cue, revealedMs);
                float incoming = animation.Alpha(revealedMs);
                float outgoing = 1;
                int fade = animation.FadeOut;
                if (fade > 0 && readTarget > 0 && readSpeed < 4 && autoTicks > readTarget)
                    outgoing = 1 - CinemaReveal.Ease((autoTicks - readTarget) * 1000d * readSpeed / (60 * fade));
                CinemaSegment? next = Last ? null : caption!.Segments[segment + 1];
                alpha = (animation.HoldMain ? 1 : incoming)
                    * (next is { } a && a.Offset == Cue.Offset && a.Main == Cue.Main ? 1 : outgoing);
                second = (animation.HoldOther ? 1 : incoming)
                    * (next is { } o && o.OtherOffset == Cue.OtherOffset && o.Other == Cue.Other ? 1 : outgoing);
                marker = service.Settings.CinemaKeepPortrait && (holdSpeaker || segment > 0) ? 1 : incoming;
                if (!service.Settings.CinemaKeepPortrait) marker *= outgoing;
            }
            catch (Exception ex) { animation = null; service.Fault("animation", ex); }
        }
        caption!.Draw(b, service.Paint, Cue, shown, image, alpha, second, marker);
    }

    public override void draw(SpriteBatch b)
    {
        if (!Presenting) { RestoreComponents(); base.draw(b); return; }
        if (Frozen || transitioning || questionFinishPauseTimer > 0) return;
        try
        {
            var service = theater!;
            var next = CurrentPage();
            var window = CurrentView();
            var marker = service.Identify(next.Speaker);
            CinemaPortrait? image = marker.Portrait ? service.Portrait(characterDialogue) : null;
            if (caption == null || page != next || window != view || hasFace != (image != null)
                || hasName != marker.Name || choices != null && !choices.Matches(responses))
            {
                hasFace = image != null;
                hasName = marker.Name;
                Arrange(next, window, hasFace, hasName);
            }
            DrawCaption(b, service, image);
            service.SeenSpeaker();
            drawn = true;
            shownComplete = Complete;
            if (isQuestion && Ready && Last && Complete && NativeComplete)
            {
                if (choices == null || responseCC?.Count != responses.Length)
                    throw new InvalidOperationException("Missing native response components.");
                int highlight = service.Replay.DirectorHighlight(this);
                if (highlight >= 0) choices.RevealPreset(highlight);
                BindComponents();
                int selected = highlight >= 0 ? highlight : choices.Focus >= 0 ? choices.Focus : selectedResponse;
                choices.Draw(b, service.Paint, selected);
                service.Replay.ObserveDirectorChoices(this);
                drawMouse(b);
            }
        }
        catch (Exception ex) { Fail("draw", ex); base.draw(b); }
    }

    private bool hasFace, hasName;

    // The responder only uses this after the current segment was actually painted.
    internal bool AutoStep(int speed, bool read)
    {
        if (!Presenting) return true;
        if (!Current || !Ready || !drawn || !shownComplete || Frozen || Game1.game1?.IsActive == false)
        {
            ReadingState = Complete ? "await-page" : "revealing";
            return false;
        }
        if (isQuestion && Last) return NativeComplete;
        if (!read) { ReadingState = "manual-page"; autoTicks = 0; return false; }
        if (speed != readSpeed)
        {
            readSpeed = speed;
            readTarget = CinemaReading.Ticks(Cue, view.Language, theater!.Pair, theater.Settings,
                speed, speakerChange && segment == 0);
        }
        ReadingState = "reading";
        int fade = speed >= 4 ? 0 : (int)Math.Ceiling((animation?.FadeOut ?? 0) * .06 / speed);
        if (++autoTicks < readTarget + fade) return false;
        autoTicks = 0;
        if (!Last) SetCue(segment + 1);
        else if (!ReplaySpeedPatches.IsChoice(this)) AdvancePage();
        ReadingState = "segment-advance";
        return false;
    }

    internal bool VisibleSelection(int index) => HasChoices && Current && choices!.CanAutoSelect(index);

    private void AdvancePage(int answer = -1)
    {
        if (submitted || !Ready) return;
        if (!NativeComplete) characterIndexInDialogue = Math.Max(0, page.Raw.Length - 1);
        if (answer >= 0) selectedResponse = answer;
        submitted = true;
        RestoreComponents();
        // Commit exactly once. Never replay a failed game callback through another input path.
        base.receiveLeftClick(0, 0);
        drawn = shownComplete = manualChoice = false;
        caption = null;
        choices = null;
    }

    internal void SubmitAutomatic(int index)
    {
        if (VisibleSelection(index)) AdvancePage(index);
    }

    private void Confirm(int? x = null, int? y = null)
    {
        if (!Current || !drawn || transitioning || submitted || Frozen) return;
        autoTicks = 0;
        if (!shownComplete)
        {
            revealedMs = animation?.Duration ?? 0;
            if (Last) characterIndexInDialogue = Math.Max(0, page.Raw.Length - 1);
            drawn = false;
            return;
        }
        if (!Ready) return;
        if (!Last) { SetCue(segment + 1); return; }
        if (!isQuestion) { AdvancePage(); return; }
        if (!NativeComplete)
        {
            characterIndexInDialogue = Math.Max(0, page.Raw.Length - 1);
            return;
        }
        if (!HasChoices) return;
        int index = x.HasValue ? choices!.Hit(x.Value, y!.Value) : choices!.Focus;
        if (!x.HasValue && index < 0 && Game1.options.gamepadControls && choices!.Visible(selectedResponse))
            index = selectedResponse;
        if (index < 0 && !x.HasValue) { Navigate(1); return; }
        if (choices!.Visible(index)) AdvancePage(index);
    }

    private void Navigate(int step)
    {
        if (!HasChoices || !Current || Frozen) return;
        theater!.Replay.PlayerTakesOver();
        choices!.Move(step);
        selectedResponse = choices.Focus;
        BindComponents();
        if (choices.Visible(selectedResponse)) currentlySnappedComponent = responseCC[selectedResponse];
    }

    public override void snapToDefaultClickableComponent()
    {
        if (!Presenting || !isQuestion || responseCC is not { Count: > 0 })
        {
            base.snapToDefaultClickableComponent();
            return;
        }
        // Native update dereferences this component immediately. Don't warp the pointer to
        // the pre-layout wood panel while a multi-segment prompt is still being read.
        currentlySnappedComponent = responseCC[0];
    }

    public override void receiveLeftClick(int x, int y, bool playSound = true)
    {
        if (!Presenting) { base.receiveLeftClick(x, y, playSound); return; }
        try { Confirm(x, y); }
        catch (Exception ex) when (!submitted) { Fail("click", ex); }
    }

    public override void receiveRightClick(int x, int y, bool playSound = true)
    {
        if (!Presenting) { base.receiveRightClick(x, y, playSound); return; }
        receiveLeftClick(x, y, playSound);
    }

    public override void performHoverAction(int x, int y)
    {
        if (!Presenting) { base.performHoverAction(x, y); return; }
        try
        {
            if (!HasChoices || !Current || Frozen || pointer == new Point(x, y)) return;
            pointer = new Point(x, y);
            choices!.Hover(choices.Hit(x, y));
            selectedResponse = choices.Focus;
        }
        catch (Exception ex) { Fail("hover", ex); }
    }

    public override void receiveScrollWheelAction(int direction)
    {
        if (!Presenting) { base.receiveScrollWheelAction(direction); return; }
        try { Navigate(-Math.Sign(direction)); }
        catch (Exception ex) { Fail("scroll", ex); }
    }

    public override void receiveKeyPress(Keys key)
    {
        if (!Presenting) { base.receiveKeyPress(key); return; }
        if (HandleButton(key.ToSButton())) return;
        if (Game1.options.doesInputListContain(Game1.options.actionButton, key)
            || Game1.options.doesInputListContain(Game1.options.useToolButton, key))
        {
            HandleButton(SButton.Enter);
            return;
        }
        // Native response hotkeys bypass the selected row and can invoke a location callback directly.
        if (!isQuestion || HasChoices && key == Keys.Escape) base.receiveKeyPress(key);
    }

    internal bool HandleButton(SButton button)
    {
        if (!Presenting || Frozen || GetChildMenu() != null) return false;
        try
        {
            switch (button)
            {
                case SButton.ControllerA: case SButton.Enter: case SButton.Space:
                    theater!.Replay.PlayerTakesOver();
                    Confirm();
                    return true;
                case SButton.Up: case SButton.DPadUp: case SButton.LeftThumbstickUp:
                case SButton.Down: case SButton.DPadDown: case SButton.LeftThumbstickDown:
                    if (!isQuestion) return false;
                    Navigate(button is SButton.Up or SButton.DPadUp or SButton.LeftThumbstickUp ? -1 : 1);
                    return true;
                default: return false;
            }
        }
        catch (Exception ex) when (!submitted) { Fail("input", ex); return true; }
    }
}
