using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using StardewValley.Menus;

namespace StardewGallery;

/// <summary>Rows and hit targets are a single layout. Never replace, reorder or edit the game's responses.</summary>
internal sealed class CinemaChoices
{
    private sealed record Row(string[] Lines, string Hint, int Height, string? Id, string Text);
    private readonly Row[] items;
    private readonly Rectangle[] bounds;
    private readonly int width, left, bottom, maxHeight, lineHeight, gap, lineLimit;
    private int first, last, lineOffset;
    private int scrolledRow = -1;
    private readonly int viewportWidth, viewportHeight;
    private const int Padding = 14;
    internal int Focus { get; private set; } = -1;
    internal int Top { get; private set; }
    internal bool Drawn { get; private set; }
    internal bool CanAutoSelect(int index) => Drawn && Visible(index) && items[index].Lines.Length <= lineLimit;
    internal bool Visible(int index) => (uint)index < bounds.Length && bounds[index].Width > 1;
    internal int Hit(int x, int y)
    {
        if (!Drawn) return -1;
        for (int i = first; i <= last; i++)
        {
            var r = bounds[i];
            if (!r.Contains(x, y)) continue;
            int radius = r.Height / 2;
            int dx = Math.Max(0, Math.Abs(x - r.Center.X) - (r.Width / 2 - radius));
            int dy = y - r.Center.Y;
            if (dx * dx + dy * dy <= radius * radius) return i;
        }
        return -1;
    }

    internal CinemaChoices(CinemaPresentation theater, Response[] rows, int w, int h)
    {
        viewportWidth = w;
        viewportHeight = h;
        lineHeight = Game1.smallFont.LineSpacing;
        gap = Math.Clamp(h / 84, 5, 12);
        width = Math.Max(120, Math.Min(w - 74, Math.Clamp((int)(w * .63f), 520, 1120)));
        left = (w - width) / 2;
        bottom = h - Math.Clamp(h / 28, 14, 38);
        maxHeight = Math.Max(2 * lineHeight + Padding, (int)(h * .48f));
        lineLimit = Math.Max(1, (maxHeight - Padding) / lineHeight - 1);
        items = rows.Select(Build).ToArray();
        bounds = new Rectangle[items.Length];
        Reflow();

        Row Build(Response response)
        {
            var npc = response as NPCDialogueResponse;
            string? id = npc?.id ?? response.responseKey;
            List<string> hints = [];
            if (!string.IsNullOrWhiteSpace(id) && id != "-1" && theater.Replay.OriginalDialogueAnswers.Contains(id))
                hints.Add(theater.I18n.Get("replay.choice-original"));
            if (theater.Settings.ShowChoiceFriendshipHints
                && (npc?.friendshipChange ?? theater.Replay.TryGetStaticChoiceFriendship(id)) is int points && points != 0)
                hints.Add(theater.I18n.Get(points > 0 ? "replay.choice-friendship-gain" : "replay.choice-friendship-loss", new { points }));
            string hint = string.Join(GalleryDrawing.TextSeparator, hints);
            string[] lines = CinemaText.Split(response.responseText, s => CinemaPaint.Width(s) <= width - 84)
                .Select(line => line.Text.Trim()).ToArray();
            int height = (Math.Min(lineLimit, lines.Length) + (hints.Count > 0 ? 1 : 0)) * lineHeight + Padding;
            return new(lines, hint, Math.Max(height, 46), id, response.responseText);
        }
    }

    internal bool Matches(Response[] rows)
    {
        if (rows.Length != items.Length) return false;
        for (int i = 0; i < rows.Length; i++)
            if (rows[i].responseText != items[i].Text || ((rows[i] as NPCDialogueResponse)?.id ?? rows[i].responseKey) != items[i].Id)
                return false;
        return true;
    }

    internal int PromptBottom => items.Sum(row => row.Height + gap) - gap > maxHeight ? bottom - maxHeight : Top;

    private void Reflow()
    {
        Drawn = false;
        Array.Clear(bounds, 0, bounds.Length);
        int height = 0;
        last = first - 1;
        for (int i = first; i < items.Length; i++)
        {
            int add = items[i].Height + (i == first ? 0 : gap);
            if (height + add > maxHeight && i != first) break;
            last = i;
            height += add;
        }
        Top = bottom - height;
        int y = Top;
        for (int i = first; i <= last; i++)
        {
            bounds[i] = new(left, y, width, items[i].Height);
            y += items[i].Height + gap;
        }
    }

    internal void RestoreFocus(int index)
    {
        if ((uint)index >= items.Length) return;
        Focus = index;
        ScrollTo(index);
    }

    // The gallery can scroll its own list. Never move a native or third-party hit target.
    internal void RevealPreset(int index)
    {
        if ((uint)index >= items.Length || Visible(index) || items[index].Lines.Length > lineLimit) return;
        ScrollTo(index);
        if (!Visible(Focus)) Focus = -1;
    }

    private void ScrollTo(int index)
    {
        if (Visible(index)) return;
        bool forward = index > last;
        first = index;
        int height = items[first].Height;
        while (forward && first > 0 && height + gap + items[first - 1].Height <= maxHeight)
            height += gap + items[--first].Height;
        Reflow();
    }

    internal void Hover(int index)
    {
        if (Focus == index) return;
        if (index >= 0 && index != scrolledRow) lineOffset = 0;
        Focus = index;
        if (index >= 0) Game1.playSound("Cowboy_gunshot", 0);
    }

    internal void Move(int direction)
    {
        if (items.Length == 0) return;
        if (Focus >= 0 && Visible(Focus) && items[Focus].Lines.Length > lineLimit)
        {
            int step = Math.Clamp(lineOffset + direction, 0, items[Focus].Lines.Length - lineLimit);
            if (step != lineOffset) { scrolledRow = Focus; lineOffset = step; Drawn = false; return; }
        }
        int next = Focus < 0 ? (direction < 0 ? last : first) : Math.Clamp(Focus + direction, 0, items.Length - 1);
        if (next != Focus) lineOffset = 0;
        Focus = next;
        ScrollTo(Focus);
    }

    internal void Apply(List<ClickableComponent> components)
    {
        for (int i = 0; i < components.Count; i++)
            components[i].bounds = Visible(i) ? bounds[i] : new(-10000, -10000, 1, 1);
    }

    internal void Draw(SpriteBatch b, CinemaPaint paint, int selected)
    {
        CinemaPaint.Fill(b, new(0, Top - 12, viewportWidth, viewportHeight - Top + 12),
            paint["Backdrop"] * paint.Settings.CinemaBackdropOpacity);
        for (int i = first; i <= last; i++)
        {
            Rectangle area = bounds[i];
            var row = items[i];
            paint.Capsule(b, area, i == selected);
            int count = Math.Min(row.Lines.Length, lineLimit);
            int start = row.Lines.Length > lineLimit && i == scrolledRow ? lineOffset : 0;
            int y = area.Center.Y - (count + (row.Hint.Length > 0 ? 1 : 0)) * lineHeight / 2;
            for (int j = 0; j < count; j++, y += lineHeight)
                paint.Center(b, row.Lines[start + j], new(area.X + 40, y, area.Width - 80, lineHeight), paint["ChoiceText"]);
            if (row.Hint.Length > 0)
                paint.Center(b, row.Hint, new(area.X + 38, y, area.Width - 76, lineHeight), paint["Prompt"], .82f);
            if (start > 0 || i == first && first > 0) Arrow(area.Right + 16, area.Top + 10, -1);
            if (start + count < row.Lines.Length || i == last && last < items.Length - 1)
                Arrow(area.Right + 16, area.Bottom - 10, 1);
        }
        Drawn = true;

        void Arrow(int x, int y, int sign)
        {
            for (int d = 0; d < 6; d++)
                CinemaPaint.Fill(b, new(x - d, y - d * sign, 2 * d + 1, 2), paint["Focus"]);
        }
    }
}
