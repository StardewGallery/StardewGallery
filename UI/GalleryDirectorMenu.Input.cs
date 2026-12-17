using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using StardewValley;
using StardewValley.Menus;

namespace StardewGallery;

internal sealed partial class GalleryDirectorMenu
{
    private Rectangle Screen(Rectangle rect) => GalleryDrawing.ScaleRectangle(rect, scale, offsetX, offsetY);
    private Point Logical(int x, int y) => new((int)Math.Round((x - offsetX) / scale), (int)Math.Round((y - offsetY) / scale));
    private void Layout()
    {
        width = GalleryDrawing.MenuWidth; height = GalleryDrawing.MenuHeight;
        xPositionOnScreen = yPositionOnScreen = 0;
        viewportWidth = Game1.uiViewport.Width; viewportHeight = Game1.uiViewport.Height;
        scale = (float)GalleryLayout.ScaleToFit(viewportWidth, viewportHeight, width, height, 24);
        offsetX = (int)Math.Round((viewportWidth - width * scale) / 2);
        offsetY = (int)Math.Round((viewportHeight - height * scale) / 2);
        initializeUpperRightCloseButton();
        GalleryBookChrome.PositionCloseButton(upperRightCloseButton, scale, offsetX, offsetY, viewportWidth, viewportHeight);
    }

    private void Refresh(int id)
    {
        draft.Selected = Math.Clamp(draft.Selected, 0, Math.Max(0, Script.Acts.Length - 1));
        BuildBook();
        BuildOverlay();
        allClickableComponents = Controls.Select(c => new ClickableComponent(Screen(c.Rect), c.Id.ToString())
            { myID = c.Id, fullyImmutable = true }).ToList();
        Focus(id);
    }

    private void Focus(int id)
    {
        currentlySnappedComponent = allClickableComponents.FirstOrDefault(c => c.myID == id)
            ?? allClickableComponents.FirstOrDefault(c => c.myID == (Panel == DirectorPanel.Book ? 10 : 300))
            ?? allClickableComponents[0];
        state.Focus = FocusId;
        if (!IsSearchSelected && Game1.options.snappyMenus && Game1.options.gamepadControls)
            snapCursorToCurrentSnappedComponent();
    }

    private void Activate(int id)
    {
        var control = Controls.FirstOrDefault(c => c.Id == id);
        if (control == null || !view.DirectorEntry.Allowed) return;
        if (control.Click == null) { Game1.playSound("cancel"); return; }
        if (id != 301) DeselectSearch();
        Focus(id);
        Game1.playSound("smallSelect");
        control.Click();
    }

    private void Page(int direction)
    {
        if (Panel == DirectorPanel.Book)
        {
            int first = First + direction * PageSize;
            if (first < 0 || first >= Script.Acts.Length) return;
            Select(Math.Min(first + draft.Selected % PageSize, Script.Acts.Length - 1));
        }
        else
        {
            int offset = draft.Offset + direction * PanelRows;
            if (offset < 0 || offset >= panelCount) return;
            draft.Offset = offset;
            Refresh(ItemBase);
        }
        Game1.playSound("shwip");
    }

    public override void update(GameTime time)
    {
        base.update(time);
        if (!view.DirectorEntry.Allowed) { DeselectSearch(); view.Navigation.Back(); return; }
        if (viewportWidth != Game1.uiViewport.Width || viewportHeight != Game1.uiViewport.Height)
        {
            Layout();
            Refresh(FocusId);
        }
        if (messageTicks > 0) messageTicks--;
        if (!HasInput) return;
        input.Text = GallerySearchInput.CleanText(input.Text);
        if (Panel == DirectorPanel.Add)
        {
            if (state.SearchText == input.Text) return;
            draft.Offset = 0;
            Search();
            Refresh(301);
        }
        else state.RenameText = input.Text;
    }

    public void DeselectSearch()
    {
        if (Panel == DirectorPanel.Add) state.SearchText = input.Text;
        if (Panel is DirectorPanel.Save or DirectorPanel.SaveAs) state.RenameText = input.Text;
        input.Selected = false;
        if (Game1.keyboardDispatcher?.Subscriber == input) Game1.keyboardDispatcher.Subscriber = null;
    }

    public void FinishSearch()
    {
        DeselectSearch();
        if (Panel == DirectorPanel.Add) { Search(); Refresh(results.Length == 0 ? 301 : ItemBase); }
        else if (Panel is DirectorPanel.Save or DirectorPanel.SaveAs) CommitTitle();
    }

    public void HandleControllerBack()
    {
        if (input.Selected) { DeselectSearch(); return; }
        if (Panel == DirectorPanel.Answers) Open(DirectorPanel.Questions);
        else if (Panel != DirectorPanel.Book) ClosePanel();
        else view.Navigation.Back();
    }

    public override void receiveScrollWheelAction(int direction) => Page(direction < 0 ? 1 : -1);
    public override void receiveRightClick(int x, int y, bool playSound = true) => HandleControllerBack();
    public override void receiveLeftClick(int x, int y, bool playSound = true)
    {
        Point p = Logical(x, y);
        if (Panel == DirectorPanel.Book && upperRightCloseButton?.bounds.Contains(p) == true)
        {
            DeselectSearch();
            view.Navigation.Close();
            return;
        }
        if (Panel == DirectorPanel.Book && GalleryBookChrome.TryClickRibbonTab(p.X, p.Y, (GalleryBookTab)(-1),
            view.Navigation, DeselectSearch)) return;
        if (Controls.FirstOrDefault(c => c.Rect.Contains(p)) is { } control) Activate(control.Id);
        else DeselectSearch();
    }

    public override void performHoverAction(int x, int y)
    {
        Point next = new(x, y);
        if (next != mouse) { mouse = next; keyboard = false; }
        base.performHoverAction(x, y);
    }

    public override void receiveKeyPress(Keys key)
    {
        if (key == Keys.Escape) { HandleControllerBack(); return; }
        if (input.Selected) { if (key == Keys.Enter) FinishSearch(); return; }
        keyboard = true;
        if (key is Keys.PageUp or Keys.PageDown) { Page(key == Keys.PageUp ? -1 : 1); return; }
        if (key is Keys.Enter or Keys.Space) { Activate(FocusId); return; }
        if (key is Keys.Up or Keys.Right or Keys.Down or Keys.Left)
        {
            applyMovementKey(key switch { Keys.Up => 0, Keys.Right => 1, Keys.Down => 2, _ => 3 });
            return;
        }
        if (Game1.options.menuButton.Any(k => k.key == key)) { HandleControllerBack(); return; }
        base.receiveKeyPress(key);
    }

    public override void receiveGamePadButton(Buttons button)
    {
        if (button == Buttons.B) { HandleControllerBack(); return; }
        if (IsSearchSelected) return;
        if (button is Buttons.LeftShoulder or Buttons.RightShoulder)
        {
            Page(button == Buttons.LeftShoulder ? -1 : 1);
            return;
        }
        if (Panel == DirectorPanel.Book && button is Buttons.LeftTrigger or Buttons.RightTrigger)
        {
            Move(button == Buttons.LeftTrigger ? -1 : 1);
            return;
        }
        // Game1 forwards A as a cursor click in both controller modes.
        base.receiveGamePadButton(button);
    }

    public override void applyMovementKey(int direction)
    {
        if (input.Selected || direction is < 0 or > 3) return;
        var current = Controls.FirstOrDefault(c => c.Id == FocusId);
        if (current == null) return;
        var next = DirectorFocus.Next(Controls.Select(c => (c.Id, c.Rect.X, c.Rect.Y, c.Rect.Width, c.Rect.Height)),
            current.Id, direction);
        if (next.HasValue) Focus(next.Value);
        else if (direction is 0 or 2 && current.Id is >= RowBase and < RowBase + 10 && Panel == DirectorPanel.Book)
            Page(direction == 0 ? -1 : 1);
    }

    public override void snapToDefaultClickableComponent() => Focus(Panel == DirectorPanel.Book ? SelectedRow : ItemBase);
    public override void populateClickableComponentList() => Refresh(FocusId);
    public override void gameWindowSizeChanged(Rectangle oldBounds, Rectangle newBounds)
    {
        base.gameWindowSizeChanged(oldBounds, newBounds);
        Layout();
        Refresh(FocusId);
    }
}
