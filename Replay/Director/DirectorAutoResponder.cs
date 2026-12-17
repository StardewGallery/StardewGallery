using Microsoft.Xna.Framework;
using StardewValley;
using StardewValley.Menus;

namespace StardewGallery;

/// <summary>Runs on real game ticks. Only the actual, ready dialogue box may submit an answer.</summary>
internal sealed class DirectorAutoResponder
{
    private DialogueBox? box;
    private Response[]? rows;
    private string? page;
    private int ticks;
    private (int Index, int Pages) position;
    private bool advanced;
    internal bool Highlighting => highlighted >= 0;
    private int highlighted = -1;
    internal int HighlightFor(DialogueBox dialogue) => ReferenceEquals(dialogue, box) && ReferenceEquals(dialogue.responses, rows)
        && !dialogue.transitioning && dialogue.isQuestion && highlighted < (rows?.Length ?? 0) ? highlighted : -1;
    private bool selectionDrawn;

    // Unboxed updates the native components to the current bubble rows, placing scrolled-out
    // options outside the viewport. Never answer a choice the player hasn't been shown.
    internal static bool IsVisibleRow(Rectangle row) =>
        row.Width > 1 && row.Height > 1 && row.Left >= 0 && row.Top >= 0
        && row.Right <= Game1.uiViewport.Width && row.Bottom <= Game1.uiViewport.Height;

    private static bool VisibleSelection(DialogueBox dialogue, int index) =>
        dialogue.responseCC is { } components && components.Count == dialogue.responses?.Length
        && (uint)index < components.Count && components[index] is { } row && IsVisibleRow(row.bounds);

    internal void ObserveDraw(DialogueBox dialogue)
    {
        int index = HighlightFor(dialogue);
        if (index >= 0)
            selectionDrawn = dialogue.selectedResponse == index && VisibleSelection(dialogue, index);
    }

    private bool manual;
    internal bool Waiting { get; private set; }

    internal void Reset()
    {
        box = null;
        rows = null;
        page = null;
        ticks = 0;
        highlighted = -1;
        Waiting = manual = advanced = selectionDrawn = false;
    }

    internal void Cancel(DialogueBox dialogue)
    {
        if (!ReplaySpeedPatches.IsChoice(dialogue)) { ticks = 0; return; }
        // The player must be able to move the cursor and select without a delayed second click.
        Remember(dialogue, dialogue.getCurrentString());
        manual = Waiting = true;
    }

    private void Remember(DialogueBox dialogue, string? text)
    {
        Reset();
        box = dialogue;
        rows = dialogue.responses;
        page = text;
        position = PagePosition(dialogue);
    }

    private static (int Index, int Pages) PagePosition(DialogueBox box) =>
        (box.characterDialogue?.currentDialogueIndex ?? -1,
            box.characterDialoguesBrokenUp?.Count ?? box.dialogues?.Count ?? 0);

    internal void Update(DirectorSession session, Event playing, DialogueBox dialogue, int speed)
    {
        string? current = dialogue.getCurrentString();
        if (!ReferenceEquals(dialogue, box) || !ReferenceEquals(rows, dialogue.responses) || current != page
            || position != PagePosition(dialogue))
            Remember(dialogue, current);
        if (dialogue.transitioning || dialogue.safetyTimer > 0 || current == null
            || dialogue.characterIndexInDialogue < current.Length - 1 || dialogue.questionFinishPauseTimer > 0)
        {
            ticks = 0;
            return;
        }
        if (!ReplaySpeedPatches.IsChoice(dialogue))
        {
            if (advanced || ++ticks < DirectorTiming.ReadingTicks(current.Length, speed)) return;
            advanced = true;
            ticks = 0;
            dialogue.receiveLeftClick(0, 0);
            return;
        }
        if (advanced) return;
        if (manual || !dialogue.isQuestion || rows is not { Length: > 0 }
            || dialogue.characterDialogue == null && Game1.currentLocation.afterQuestion != null)
        {
            highlighted = -1;
            manual = Waiting = true;
            return;
        }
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
        int selection = prompt == null || session.HasStaleSelection ? -1
            : DirectorTiming.Answer(prompt, session.Act, session.Original, session.Script.Fallback);
        if ((uint)selection >= rows.Length || highlighted >= 0 && highlighted != selection)
        {
            Cancel(dialogue);
            return;
        }
        // Drawing borrows selectedResponse only while rendering. Keep the native hover,
        // gamepad selection and hover sounds under the player's control until submission.
        highlighted = selection;
        if (++ticks < DirectorTiming.HighlightTicks) return;
        if (!selectionDrawn || !VisibleSelection(dialogue, selection))
        {
            Cancel(dialogue);
            return;
        }
        // Clear ownership before calling into the game. The call can synchronously replace the menu.
        highlighted = -1;
        advanced = true;
        dialogue.selectedResponse = selection;
        dialogue.receiveLeftClick(0, 0);
    }
}
