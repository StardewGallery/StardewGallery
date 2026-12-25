using Microsoft.Xna.Framework;
using StardewValley;
using StardewValley.Menus;

namespace StardewGallery;

/// <summary>One update per real game tick. Rendering acknowledges a page or highlighted row, never submits it.</summary>
internal sealed class DirectorAutoResponder
{
    private DialogueBox? box;
    private Response[]? rows;
    private string? page;
    private int ticks, drawWait, targetTicks, pageSpeed;
    private (int Index, int Pages) position;
    private bool advanced, manual, selectionDrawn, pageDrawn, questionPage;
    private int highlighted = -1, submittedRow = -1;
    private string? question;
    private Rectangle shownBounds;
    private static readonly CinemaSettings defaults = new();
    internal CinemaSettings Settings { get; set; } = defaults;
    internal bool AutoRead { get; set; }
    internal bool Highlighting => highlighted >= 0;
    internal bool Waiting { get; private set; }
    internal string Reason { get; private set; } = "idle";
    internal object Diagnostics => new { Reason, ReadTicks = ticks, Target = targetTicks, Wait = drawWait,
        Highlight = highlighted, Matched = question != null, Drawn = selectionDrawn, Manual = manual, Submitted = advanced, SubmittedRow = submittedRow };
    internal int HighlightFor(DialogueBox dialogue) => ReferenceEquals(dialogue, box) && ReferenceEquals(dialogue.responses, rows)
        && !dialogue.transitioning && dialogue.isQuestion && highlighted < (rows?.Length ?? 0) ? highlighted : -1;

    internal static bool IsVisibleRow(Rectangle row) =>
        row.Width > 1 && row.Height > 1 && row.Left >= 0 && row.Top >= 0
        && row.Right <= Game1.uiViewport.Width && row.Bottom <= Game1.uiViewport.Height;

    private static bool VisibleSelection(DialogueBox dialogue, int index) =>
        dialogue.responseCC is { } components && components.Count == dialogue.responses?.Length
        && (uint)index < components.Count && components[index] is { } row && IsVisibleRow(row.bounds)
        && (dialogue is not CinemaDialogueBox { Presenting: true } cinema || cinema.VisibleSelection(index));

    internal void ObserveDraw(DialogueBox dialogue)
    {
        if (!ReferenceEquals(box, dialogue)) return;
        pageDrawn = true;
        int index = HighlightFor(dialogue);
        if (index < 0) return;
        selectionDrawn = dialogue.selectedResponse == index && VisibleSelection(dialogue, index);
        if (selectionDrawn) shownBounds = dialogue.responseCC[index].bounds;
    }

    internal void Reset()
    {
        box = null;
        rows = null;
        page = question = null;
        ticks = drawWait = targetTicks = pageSpeed = 0;
        highlighted = submittedRow = -1;
        Waiting = manual = advanced = selectionDrawn = pageDrawn = false;
        Reason = "idle";
    }

    // A pause or reflow invalidates a highlight, never the player's ownership of the question.
    internal void Suspend()
    {
        if (Highlighting) ticks = 0;
        selectionDrawn = pageDrawn = false;
    }

    internal void Restart()
    {
        Suspend();
        ticks = drawWait = pageSpeed = 0;
        if (advanced || manual && Reason != "no-preset") return;
        manual = false;
        highlighted = -1;
        question = null;
        Waiting = false;
    }

    internal void Cancel(DialogueBox dialogue)
    {
        if (!ReplaySpeedPatches.IsChoice(dialogue)) { ticks = 0; return; }
        if (!SamePage(dialogue, dialogue.getCurrentString())) Remember(dialogue, dialogue.getCurrentString());
        Wait("takeover");
    }

    private void Wait(string reason)
    {
        highlighted = -1;
        manual = Waiting = true;
        selectionDrawn = false;
        Reason = reason;
    }

    private bool SamePage(DialogueBox dialogue, string? current) =>
        ReferenceEquals(dialogue, box) && ReferenceEquals(rows, dialogue.responses)
        && current == page && questionPage == dialogue.isQuestion && position == PagePosition(dialogue);

    private void Remember(DialogueBox dialogue, string? text)
    {
        Reset();
        box = dialogue;
        rows = dialogue.responses;
        page = text;
        questionPage = dialogue.isQuestion;
        position = PagePosition(dialogue);
    }

    private static (int Index, int Pages) PagePosition(DialogueBox box) =>
        (box.characterDialogue?.currentDialogueIndex ?? -1,
            box.characterDialoguesBrokenUp?.Count ?? box.dialogues?.Count ?? 0);

    internal void Update(DirectorSession? session, Event playing, DialogueBox dialogue, int speed)
    {
        string? current = dialogue.getCurrentString();
        if (!SamePage(dialogue, current))
        {
            bool changedUnderCursor = ReferenceEquals(dialogue, box) && dialogue.isQuestion
                && (manual || Highlighting) && position == PagePosition(dialogue);
            Remember(dialogue, current);
            if (changedUnderCursor) Wait("changed");
        }
        if (advanced || manual) return;
        bool read = AutoRead || session?.Mode == DirectorMode.Cinema;
        bool choice = ReplaySpeedPatches.IsChoice(dialogue);
        if (dialogue is CinemaDialogueBox { Presenting: true } screen)
        {
            if (!screen.AutoStep(speed, read))
            {
                Reason = screen.ReadingState;
                Suspend();
                return;
            }
        }
        if (dialogue.transitioning || dialogue.safetyTimer > 0 || current == null
            || dialogue.characterIndexInDialogue < current.Length - 1 || dialogue.questionFinishPauseTimer > 0)
        {
            Reason = "native-busy";
            Suspend();
            return;
        }
        if (!choice)
        {
            if (!read) { Reason = "manual-page"; return; }
            if (!pageDrawn) { Reason = "await-page"; return; }
            if (speed != pageSpeed)
            {
                pageSpeed = speed;
                targetTicks = CinemaReading.Ticks(new(current, null, 0, 0),
                    LocalizedContentManager.CurrentLanguageCode.ToString(), null, Settings, speed);
            }
            Reason = "reading";
            if (++ticks < targetTicks) return;
            advanced = true;
            Reason = "page-advance";
            dialogue.receiveLeftClick(0, 0);
            return;
        }
        if (session == null) { Reason = "single-question"; return; }
        if (dialogue is CinemaDialogueBox { NeedsManualChoice: true } || !dialogue.isQuestion || rows is not { Length: > 0 }
            || dialogue.characterDialogue == null && Game1.currentLocation.afterQuestion != null)
        {
            Wait("unsupported");
            return;
        }
        int selection;
        try
        {
            if (dialogue.characterDialogue is { } spoken && Game1.options?.showPortraits == false
                && spoken.speaker is { } speaker && current.StartsWith(speaker.getName() + ": ", StringComparison.Ordinal))
                current = current[(speaker.getName().Length + 2)..];
            int index = playing.CurrentCommand;
            string? command = (uint)index < playing.eventCommands.Length ? playing.eventCommands[index] : null;
            var prompt = DirectorMatcher.Resolve(session.Node.Choices.Prompts, command,
                dialogue.characterDialogue == null ? Game1.currentLocation.lastQuestionKey : null, current,
                rows.Select(row => row is NPCDialogueResponse npc
                    ? new DirectorResponse(npc.responseText, npc.responseKey, npc.id, npc.friendshipChange)
                    : new DirectorResponse(row.responseText, row.responseKey, null, null)).ToArray(), Game1.player.Name, Game1.player.IsMale);
            if (prompt == null || session.VersionMismatch || question != null && question != prompt.Signature)
            {
                Wait("changed");
                return;
            }
            question = prompt.Signature;
            selection = session.AnswerFor(prompt);
            if ((uint)selection >= rows.Length || highlighted >= 0 && highlighted != selection)
            {
                Wait(session.Act.Choices.Any(c => c.Prompt == prompt.Key) ? "stale" : "no-preset");
                return;
            }
        }
        catch (Exception ex)
        {
            Wait("matcher-" + ex.GetType().Name);
            return;
        }

        highlighted = selection;
        targetTicks = DirectorTiming.HighlightTicks;
        bool visible = VisibleSelection(dialogue, selection);
        if (!selectionDrawn || !visible || shownBounds != dialogue.responseCC[selection].bounds)
        {
            if (!visible || shownBounds != dialogue.responseCC[selection].bounds) ticks = 0;
            selectionDrawn = false;
            Reason = "await-highlight";
            if (++drawWait >= DirectorTiming.DrawTimeout) Wait("hidden");
            return;
        }
        // Consume each draw once. Dropped frames cannot advance an invisible highlight.
        selectionDrawn = false;
        drawWait = 0;
        Reason = "highlight";
        if (++ticks < DirectorTiming.HighlightTicks) return;

        // Commit once. The native callback can replace the menu synchronously.
        highlighted = -1;
        advanced = true;
        Reason = "submitted";
        submittedRow = selection;
        if (dialogue is CinemaDialogueBox { Presenting: true } active)
            active.SubmitAutomatic(selection);
        else
        {
            dialogue.selectedResponse = selection;
            dialogue.receiveLeftClick(0, 0);
        }
    }
}
