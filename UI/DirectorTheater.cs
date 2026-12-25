using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;
using StardewValley.Mods;

namespace StardewGallery;

internal sealed partial class ModEntry
{
    private enum DirectorAction { Previous, Repeat, Next, Mode, Stop }
    private readonly DirectorAction[] directorButtons = Enum.GetValues<DirectorAction>();

    private static Rectangle DirectorButton(int index)
    {
        int width = Game1.uiViewport.Width;
        bool secondLine = width < 1120;
        int usable = Math.Max(200, Math.Min(690, width - (secondLine ? 34 : 464)));
        int label = Math.Clamp(usable / 6, 48, 108);
        int spacing = (usable - label) / 5;
        int y = secondLine ? 116 : 24;
        return index == -1 ? new(16, y, label - 5, 46)
            : new(16 + label + spacing * index, y, spacing - 5, 46);
    }

    private bool HandleDirectorButton(SButton button)
    {
        if (replay.DirectorCard)
        {
            Helper.Input.Suppress(button);
            if (button is SButton.MouseLeft or SButton.ControllerA or SButton.Enter or SButton.Space)
                replay.SkipCard();
            else if (button is SButton.Escape or SButton.ControllerB or SButton.End or SButton.ControllerBack)
                replay.ControlDirector(DirectorExit.Stop);
            return true;
        }
        if (button is SButton.End or SButton.ControllerBack)
        {
            Helper.Input.Suppress(button);
            replay.ControlDirector(DirectorExit.Stop);
            return true;
        }
        if (replay.PlayingEvent == null)
        {
            // Warps and the short gap after a native skip have no menu to consume gameplay actions.
            Helper.Input.Suppress(button);
            return true;
        }
        if (!replay.DirectorControls) return false;
        if (Config.ReplaySpeedKeys.JustPressed() || Config.PauseSceneKeys.JustPressed()
            || Config.ScreenshotKeys.JustPressed()) return false;
        DirectorAction? action = button switch
        {
            SButton.PageUp or SButton.LeftTrigger => DirectorAction.Previous,
            SButton.PageDown or SButton.RightTrigger => DirectorAction.Next,
            SButton.Home or SButton.LeftStick => DirectorAction.Repeat,
            SButton.Tab or SButton.ControllerY => DirectorAction.Mode,
            _ => null
        };
        if (button == SButton.MouseLeft && TheaterControlsVisible)
        {
            for (int i = 0; i < directorButtons.Length; i++)
                if ((replay.CinemaEnabled ? CinemaHud.Director(i) : DirectorButton(i)).Contains(Game1.getMouseX(true), Game1.getMouseY(true)))
                    action = directorButtons[i];
        }
        if (action == null) return false;
        Helper.Input.Suppress(button);
        theaterHud.Value.NotifyActivity();
        if (action == DirectorAction.Mode) replay.ChangeDirectorMode();
        else replay.ControlDirector(action switch
        {
            DirectorAction.Previous => DirectorExit.Previous, DirectorAction.Repeat => DirectorExit.Repeat,
            DirectorAction.Next => DirectorExit.Skip, _ => DirectorExit.Stop
        });
        return true;
    }

    private bool TheaterControlsVisible => !replay.IsScenePaused && theaterHud.Value.IsCurrent(replay.PlayingEvent)
        && theaterHud.Value.IsVisible && (!replay.IsDirector || replay.DirectorControls);

    private static bool OverTheaterControls(int x, int y, bool director, bool camera)
    {
        Rectangle right = Rectangle.Union(camera ? GetScreenshotButton() : GetPauseSceneButton(), GetReplaySpeedButton());
        return right.Contains(x, y) || director && Rectangle.Union(DirectorButton(-1), DirectorButton((int)DirectorAction.Stop)).Contains(x, y);
    }

    private void UpdateTheaterHud()
    {
        if (replay.PlayingEvent is not { } playing || replay.IsDirector && !replay.DirectorControls)
        {
            if (theaterHud.Value.HasScene) theaterHud.Value.Reset();
            return;
        }
        if (replay.IsScenePaused) return;
        int x = Game1.getMouseX(true), y = Game1.getMouseY(true);
        if (replay.CinemaEnabled)
        {
            theaterHud.Value.UpdateCinema(playing, Config.HideReplayControlsOnStart, x, y,
                CinemaHud.Top.Contains(x, y), Config.CinemaFadeHud);
            return;
        }
        theaterHud.Value.UpdateScene(playing, Config.HideReplayControlsOnStart, x, y,
            OverTheaterControls(x, y, replay.DirectorControls, replayService.ActiveIdentity != null));
    }

    // Draw after menus, still inside Game1's UI target. Rendered can point to the world
    // buffer, which gets composited behind Cinematic Events' letterbox bars.
    [EventPriority(EventPriority.Low)]
    private void OnTheaterOverlay(object? sender, RenderedStepEventArgs e)
    {
        if (e.Step != RenderSteps.Overlays || !replay.IsActive || replay.IsScenePaused || photos.Value.Pending) return;
        SpriteBatch b = e.SpriteBatch;
        if (replay.DirectorCard && replay.Show is { } card) { DrawInterlude(b, card); return; }
        if (replay.PlayingEvent == null || replay.IsDirector && !replay.DirectorControls) return;
        float opacity = TheaterControlsVisible ? theaterHud.Value.Opacity : 0f;
        if (opacity <= 0f && !replay.WaitingForAnswer && !replay.HighlightingAnswer) return;
        if (!GalleryUiSkin.IsLoaded)
            GalleryUiSkin.Load(path => Helper.ModContent.Load<Texture2D>(path), msg => Monitor.Log(msg, LogLevel.Warn));
        if (replay.CinemaEnabled)
        {
            DrawCinemaHud(b, opacity);
            return;
        }
        if (opacity > 0f) DrawReplayControls(b, opacity);
        if (replay.DirectorControls && replay.Show is { } show) DrawDirectorControls(b, show, opacity);
        if (opacity > 0f && OverTheaterControls(Game1.getMouseX(true), Game1.getMouseY(true),
            replay.DirectorControls, replayService.ActiveIdentity != null))
            Game1.game1.drawMouseCursor();
    }

    private string AnswerStatus()
    {
        string key = replay.AnswerReason switch
        {
            null => "answering",
            "takeover" => "takeover",
            "no-preset" => "no-preset",
            "hidden" => "hidden",
            "changed" or "stale" => "changed",
            _ => "unsupported"
        };
        return Helper.Translation.Get("director." + key);
    }

    private string PlaybackStatus(DirectorSession show) =>
        Helper.Translation.Get(show.Mode == DirectorMode.Interactive ? "director.interactive" : "director.cinema")
        + GalleryDrawing.TextSeparator + Helper.Translation.Get(replay.AutoRead ? "director.auto" : "director.manual");

    private void DrawDirectorControls(SpriteBatch b, DirectorSession show, float opacity)
    {
        Rectangle progress = DirectorButton(-1);
        if (opacity > 0)
        {
            if (!replay.WaitingForAnswer && !replay.HighlightingAnswer)
                GalleryUiSkin.DrawPill(b, new Point(18, progress.Bottom + 7), 32, PlaybackStatus(show),
                    UiPill.Amber, maxWidth: Math.Min(520, Game1.uiViewport.Width - 36));
            GalleryUiSkin.DrawWoodButton(b, progress, $"{show.Number} / {replay.EstimatedTotal}", UiButtonState.Normal, opacity);
            string? tip = null;
            foreach (var action in directorButtons)
            {
                var r = DirectorButton((int)action);
                bool hover = r.Contains(Game1.getMouseX(true), Game1.getMouseY(true));
                string key = action switch
                {
                    DirectorAction.Previous => "previous", DirectorAction.Next => "next",
                    DirectorAction.Stop => "stop", DirectorAction.Repeat => "repeat",
                    _ => show.Mode == DirectorMode.Interactive ? "to-cinema" : "to-interactive"
                };
                bool disabled = action == DirectorAction.Previous && !show.CanGoBack;
                GalleryUiSkin.DrawWoodButton(b, r, Helper.Translation.Get("director." + key),
                    disabled ? UiButtonState.Disabled : hover ? UiButtonState.Hover : UiButtonState.Normal, opacity);
                if (hover) tip = Helper.Translation.Get("director.shortcuts");
            }
            if (tip != null) GalleryDrawing.DrawHoverTextSafe(b, GalleryDrawing.ParseTextSafe(tip, Game1.smallFont,
                Math.Clamp(Game1.uiViewport.Width - 60, 200, 530)), Game1.smallFont);
        }
        if (replay.WaitingForAnswer || replay.HighlightingAnswer)
            GalleryUiSkin.DrawPill(b, new Point(18, progress.Bottom + 7), 32,
                AnswerStatus(),
                UiPill.Amber, UiBadge.Branch, maxWidth: Math.Min(720, Game1.uiViewport.Width - 36));
    }

    private void DrawInterlude(SpriteBatch b, DirectorSession show)
    {
        int w = Game1.uiViewport.Width, h = Game1.uiViewport.Height;
        if (!replay.CinemaEnabled)
            b.Draw(Game1.fadeToBlackRect, new Rectangle(0, 0, w, h), new Color(30, 16, 13) * .96f);
        int panelWidth = Math.Min(830, w - 42), panelHeight = Math.Min(265, h - 52);
        string title = application.Value.DirectorTitle(show.Node, show.Script.Character);
        string line = Helper.Translation.Get("director.act", new { number = $"{show.Number} / {replay.EstimatedTotal}" });
        if (show.Version is { } version)
            title += GalleryDrawing.TextSeparator + (version.RouteLabelKey is string label ? Helper.Translation.Get(label).ToString()
                : version.Fork?.Mode == ReplayForkMode.MainScript && version.Label.Length == 0
                ? Helper.Translation.Get("replay.route-main").ToString() : version.Label);
        if (show.Node.Entry.Ownership.Owners.FirstOrDefault() is { } owner)
            line += GalleryDrawing.TextSeparator + application.Value.DirectorName(owner.Name);
        Texture2D? photo = null;
        if (replay.WeddingPhoto is string spouse)
        {
            var id = WeddingMemento.IdentityFor(spouse);
            var set = photos.Value.Read(id);
            if ((set.CoverId ?? set.Photos.FirstOrDefault()?.Id) is string cover)
                photo = photos.Value.Image(id, cover, preview: true) ?? photos.Value.Cover(id);
            if (photo != null)
            {
                panelHeight = Math.Min(740, h - 48);
                title = Helper.Translation.Get("wedding.title", new { spouse = application.Value.DirectorName(spouse) });
                line = set.WeddingDate is { } date ? Helper.Translation.Get("wedding.album-card-dated",
                    new { year = date.Year, season = Helper.Translation.Get("season." + date.Season), day = date.DayOfMonth })
                    : Helper.Translation.Get("wedding.album-card");
            }
        }
        if (replay.CinemaEnabled)
        {
            string tip = Helper.Translation.Get("director.card-tip");
            if (photo == null && (show.SkippedRoutes > 0 || show.Unavailable > 0))
                tip = Helper.Translation.Get("director.skipped", new { count = show.SkippedRoutes + show.Unavailable }) + GalleryDrawing.TextSeparator + tip;
            DrawCinemaCard(b, replay.Presentation!.Paint, new(0, 0, w, h), line, title, tip, photo, replay.InterludeOpacity);
            return;
        }
        var panel = new Rectangle((w - panelWidth) / 2, (h - panelHeight) / 2, panelWidth, panelHeight);
        StardewValley.Menus.IClickableMenu.drawTextureBox(b, panel.X, panel.Y, panel.Width, panel.Height, Color.White);
        GalleryUiSkin.DrawTitlePlaque(b, new(panel.X + panel.Width / 5, panel.Y + 22, panel.Width * 3 / 5, 49), line, false);
        if (photo != null && panel.Height > 250)
        {
            var frame = new Rectangle(panel.X + 72, panel.Y + 106, panel.Width - 144, panel.Height - 245);
            GalleryPhotos.DrawCover(b, photo, frame, Color.White);
            GalleryUiSkin.DrawCardFrame(b, frame, false);
        }
        GalleryDrawing.DrawCentered(b, title, new(panel.X + 45, panel.Bottom - 127, panel.Width - 90, 46));
        string footer = Helper.Translation.Get("director.card-tip");
        if (photo == null && (show.SkippedRoutes > 0 || show.Unavailable > 0))
            footer = Helper.Translation.Get("director.skipped", new { count = show.SkippedRoutes + show.Unavailable }) + GalleryDrawing.TextSeparator + footer;
        GalleryDrawing.DrawCentered(b, footer,
            new(panel.X + 40, panel.Bottom - 70, panel.Width - 80, 32), new Color(117, 66, 31));
        if (replay.InterludeOpacity < 1)
            b.Draw(Game1.fadeToBlackRect, new Rectangle(0, 0, w, h), Color.Black * (1 - replay.InterludeOpacity));
    }
}
