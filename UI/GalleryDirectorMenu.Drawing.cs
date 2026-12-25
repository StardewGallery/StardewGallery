using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using StardewValley.Menus;

namespace StardewGallery;

internal sealed partial class GalleryDirectorMenu
{
    private static readonly Color Umber = new(117, 66, 31), Teal = new(24, 89, 75), Red = new(154, 51, 31);
    // The decorative frame extends above and below the photo. Keep the credits outside it.
    private static readonly Rectangle Still = new(915, 212, 562, 197);
    private bool FocusVisible => keyboard || Game1.options.snappyMenus && Game1.options.gamepadControls;

    public override void draw(SpriteBatch b)
    {
        if (!view.DirectorEntry.Allowed) return;
        var cursor = Logical(Game1.getMouseX(true), Game1.getMouseY(true));
        bool modal = Panel != DirectorPanel.Book;
        string? tip = null;
        b.Draw(Game1.fadeToBlackRect, new Rectangle(0, 0, viewportWidth, viewportHeight), Color.Black * .45f);
        GalleryDrawing.BeginScaled(b, scale, offsetX, offsetY);
        GalleryBookChrome.DrawCleanHomeSpread(b, view.Textures.Home, width, height);
        GalleryBookChrome.DrawSpreadTitle(b, D("title"), scale, offsetX, offsetY);
        GalleryBookChrome.DrawRibbonTabs(b, (GalleryBookTab)(-1), FocusId, !modal && FocusVisible,
            modal ? new Point(-100, -100) : cursor, view.I18n, out tip);
        foreach (Control c in book) DrawControl(b, c, cursor, !modal, ref tip);
        if (Script.Acts.Length == 0)
        {
            GalleryUiSkin.DrawBadge(b, UiBadge.Branch, new(447, 362, 50, 50));
            GalleryDrawing.DrawCentered(b, D("empty-tip"), new(186, 427, 570, 48), Umber);
        }
        GalleryDrawing.DrawCentered(b, D("count", new { count = included.Count }), new(352, 708, 117, 46), Umber);
        GalleryDrawing.DrawCentered(b, $"{First / PageSize + 1}/{Math.Max(1, (Script.Acts.Length + PageSize - 1) / PageSize)}",
            new(516, 708, 52, 46), Umber);
        DrawPreview(b);
        if (!modal)
        {
            if (Node is { } current && new Rectangle(879, 104, 628, 78).Contains(cursor))
                tip = Title(current) + "\n" + Credits(current);
            upperRightCloseButton?.draw(b);
            GalleryDrawing.DrawCentered(b, messageTicks > 0 ? message
                : D("summary", new { count = playableCount, keys = keyCount }), new(886, 688, 616, 36), messageTicks > 0 ? Teal : Umber);
        }
        else
        {
            tip = null;
            b.Draw(Game1.fadeToBlackRect, new Rectangle(-width, -height, width * 3, height * 3), Color.Black * .57f);
            drawTextureBox(b, Dialog.X, Dialog.Y, Dialog.Width, Dialog.Height, Color.White);
            GalleryUiSkin.DrawTitlePlaque(b, new(Dialog.Center.X - 305, Dialog.Y + 9, 610, 55), panelTitle, false);
            if (!HasInput && panelNote.Length != 0)
            {
                GalleryDrawing.DrawEllipsized(b, panelNote, new(383, 174, 906, 60), 1f);
                if (InputSlot.Contains(cursor)) tip = panelNote;
            }
            foreach (Control c in overlay) DrawControl(b, c, cursor, true, ref tip);
            if (panelCount == 0) GalleryDrawing.DrawCentered(b, D("no-results"), new(390, 387, 890, 47), Umber);
            if (panelCount > PanelRows)
                GalleryDrawing.DrawCentered(b, $"{draft.Offset / PanelRows + 1}/{(panelCount + PanelRows - 1) / PanelRows}",
                    new(1074, 738, 155, 53));
            if (messageTicks > 0 || HasInput)
                GalleryDrawing.DrawCentered(b, messageTicks > 0 ? message : panelNote, new(380, 686, 910, 43), messageTicks > 0 ? Teal : Umber);
        }
        GalleryDrawing.EndScaled(b);
        if (!string.IsNullOrWhiteSpace(tip))
            GalleryDrawing.DrawHoverTextSafe(b, GalleryDrawing.ParseTextSafe(tip, Game1.smallFont, Math.Clamp(viewportWidth - 100, 180, 650)), Game1.smallFont);
        drawMouse(b);
    }

    private void DrawControl(SpriteBatch b, Control c, Point cursor, bool enabled, ref string? tip)
    {
        if (c.Style == Skin.Ribbon) return;
        Rectangle r = c.Rect;
        bool focused = enabled && FocusVisible && FocusId == c.Id;
        bool hot = enabled && (r.Contains(cursor) || focused);
        if (hot && c.Tip != null) tip = c.Tip;
        UiButtonState style = c.Click == null ? UiButtonState.Disabled : hot ? UiButtonState.Hover : UiButtonState.Normal;
        switch (c.Style)
        {
            case Skin.Prev or Skin.Next:
                GalleryUiSkin.DrawPagerArrow(b, r, c.Style == Skin.Next, style);
                break;
            case Skin.List:
                GalleryUiSkin.DrawClueRow(b, r, hot || c.Active);
                GalleryDrawing.DrawEllipsized(b, c.Label, new(r.X + 25, r.Y + 3, r.Width - 88, r.Height - 6), 1);
                if (c.Active) GalleryUiSkin.DrawCheckbox(b, new(r.Right - 56, r.Center.Y - 16, 32, 32), true);
                break;
            case Skin.Dropdown:
                GalleryUiSkin.DrawFilterRow(b, r, hot);
                int end = GalleryUiSkin.FilterRowArrowWidth(r);
                GalleryDrawing.DrawEllipsized(b, c.Label, new(r.X + 18, r.Y, r.Width - end - 27, r.Height), 1);
                break;
            case Skin.Tab:
                GalleryUiSkin.DrawTabPlaque(b, r, c.Label, false, hot);
                break;
            case Skin.Green when c.Click != null:
                Highlight(b, r, c.Label, hot, c.Id == 34);
                break;
            case Skin.Check:
                GalleryUiSkin.DrawCheckbox(b, new(r.Center.X - 17, r.Center.Y - 17, 34, 34), c.Active);
                if (hot) GalleryUiSkin.DrawFocusCorners(b, GalleryDrawing.Inset(r, 7, 5), 10);
                break;
            case Skin.Input:
                GalleryUiSkin.DrawSearchBox(b, r, input.Selected || hot);
                input.Draw(b);
                break;
            case Skin.Row:
                DrawRow(b, c, hot);
                break;
            default:
                GalleryUiSkin.DrawWoodButton(b, r, c.Label, style);
                break;
        }
        if (focused) GalleryUiSkin.DrawFocusCorners(b, GalleryDrawing.Inset(r, -3, -3), 12);
    }

    internal static void Highlight(SpriteBatch b, Rectangle r, string text, bool hot, bool play)
    {
        if (GalleryUiSkin.Get(GalleryUiSkin.WoodButtonsAsset) is not { } wood)
        {
            GalleryDrawing.DrawButton(b, r, text, hot);
            return;
        }
        int h = GalleryUiSkin.WoodButtonHeight;
        GalleryUiSkin.DrawThreeSlice(b, wood, new(0, hot ? h : 0, GalleryUiSkin.WoodButtonWidth, h), r,
            GalleryUiSkin.WoodButtonCap, GalleryUiSkin.WoodButtonCap, hot ? new Color(100, 255, 224) : new Color(68, 218, 200));
        var inside = GalleryDrawing.Inset(r, 14, 7);
        b.Draw(Game1.staminaRect, inside, hot ? new Color(42, 129, 103) : new Color(31, 106, 86));
        if (play)
        {
            GalleryUiSkin.DrawHudIcon(b, UiHudIcon.FastForward, new(inside.X + 8, inside.Center.Y - 16, 32, 32), Color.White);
            inside.X += 40;
            inside.Width -= 40;
        }
        GalleryDrawing.DrawCentered(b, text, GalleryDrawing.Inset(inside, 6), new Color(255, 245, 203));
    }

    private void DrawRow(SpriteBatch b, Control control, bool hot)
    {
        int index = First + (control.Id - RowBase) / 2;
        var act = Script.Acts[index];
        var node = graph.Find(act.Identity);
        Rectangle row = control.Rect;
        row.Width = 632;
        GalleryUiSkin.DrawClueRow(b, row, hot || control.Active);
        if (control.Active)
        {
            GalleryBookChrome.DrawBorder(b, GalleryDrawing.Inset(row, 4, 4), new Color(153, 82, 33), 3);
            GalleryUiSkin.DrawFocusCorners(b, row, 15);
        }
        GalleryDrawing.DrawCentered(b, (index + 1).ToString("00"), new(row.X + 12, row.Y + 14, 46, 52), Umber);
        Rectangle photo = new(row.X + 68, row.Center.Y - 29, 102, 58);
        Texture2D? cover = node == null ? null : view.Photos.Cover(act.Identity);
        GalleryPhotos.DrawCover(b, cover ?? view.Textures.Thumbnail, photo, act.Enabled ? Color.White : Color.LightGray);
        GalleryUiSkin.DrawCardFrame(b, photo, false);
        bool multi = node?.Choices.Versions.Count > 0;
        int textX = row.X + 190;
        GalleryDrawing.DrawEllipsized(b, control.Label, new(textX, row.Y + 8, multi ? 303 : 343, 34), 1);
        if (multi) GalleryUiSkin.DrawBadge(b, UiBadge.Branch, new(row.X + 504, row.Y + 7, 34, 34));
        string detail = node == null ? D("missing") : Credits(node);
        if (RouteLabel(act) is string route) detail = route + GalleryDrawing.TextSeparator + detail;
        GalleryDrawing.DrawEllipsized(b, detail, new(textX, row.Y + 42, 351, 30), .85f);
        if (!act.Enabled) b.Draw(Game1.staminaRect, GalleryDrawing.Inset(row, 7, 7), new Color(230, 200, 156) * .56f);
    }

    private void DrawPreview(SpriteBatch b)
    {
        if (Node is { } node && Act is { } act)
        {
            GalleryUiSkin.DrawBadge(b, UiBadge.Branch, new(881, 118, 33, 33));
            string title = D("act", new { number = draft.Selected + 1 }) + GalleryDrawing.TextSeparator + Title(node);
            GalleryDrawing.DrawEllipsized(b, title, new(923, 106, 578, 42), 1);
            GalleryDrawing.DrawEllipsized(b, Credits(node), new(923, 147, 578, 34), .9f);
            var cover = view.Photos.Cover(act.Identity);
            if (cover != null) GalleryPhotos.DrawCover(b, cover, Still, Color.White);
            else if (node.Entry.Ownership.Owners.FirstOrDefault() is { } owner
                && view.Catalog.Characters.FirstOrDefault(c => c.Name == owner.Name) is { } character)
            {
                if (!scenes.TryGetValue(character.Name, out var scene))
                {
                    scenes[character.Name] = scene = new(character, view.Catalog.HeartEventsFor(character.Name),
                        view.I18n, view.Appearance, view.Catalog, view.ScenicRenderer);
                    scene.Prepare();
                }
                scene.DrawPhotoAt(b, scale, offsetX, offsetY, Still);
            }
            else GalleryPhotos.DrawCover(b, view.Textures.Thumbnail, Still, Color.White);
            GalleryUiSkin.DrawCardFrame(b, Still, false);
            if (book.All(c => c.Id != 20))
                GalleryDrawing.DrawLeftFitted(b, D("single"), new(889, 444, 345, 48), Umber);
            if (node.Choices.Prompts.Count == 0)
                GalleryDrawing.DrawLeftFitted(b, D("linear"), new(889, 505, 345, 48), Umber);
            string? warning = Reason(node) ?? (node.Choices.HasInvalid(act) ? D("stale") : null);
            GalleryDrawing.DrawLeftFitted(b, warning ?? (node.Choices.Prompts.Count == 0 && node.Choices.Versions.Count > 0 ? D("version-tip") : PromptTip),
                new(888, 560, 612, 42), warning == null ? Umber : Red);
        }
        else
        {
            GalleryUiSkin.DrawBadge(b, UiBadge.Branch, new(1163, 248, 66, 66));
            GalleryDrawing.DrawCentered(b, Act == null ? D("empty-tip") : D("missing"), new(905, 335, 576, 44), Umber);
            if (Act != null) GalleryDrawing.DrawEllipsized(b, Act.Asset + "  #" + Act.EventId, new(910, 402, 563, 44), .95f);
        }
        b.Draw(Game1.staminaRect, new Rectangle(885, 608, 620, 2), Umber * .45f);
        GalleryDrawing.DrawLeftFitted(b, D("mode"), new(885, 628, 148, 55), Umber);
    }
}
