using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;

namespace StardewGallery;

internal sealed partial class ModEntry
{
    private readonly record struct CinemaStrip(int Width, int Bar, bool ShowDirector)
    {
        private bool Stack => ShowDirector && Width < 855;
        private int Y => Math.Clamp((Bar - (ShowDirector ? Stack ? 123 : 78 : 42)) / 2, 6, 32);
        internal Rectangle Top => new(0, 0, Width, Math.Max(Bar, Y + (Stack ? 129 : ShowDirector ? 84 : 52)));
        internal Rectangle Speed => new(Width - 112, Y, 96, 42);
        internal Rectangle Pause => new(Width - 165, Y, 46, 42);
        internal Rectangle Camera => new(Width - 217, Y, 46, 42);
        internal Rectangle Skip => new(18, Y, Math.Min(152, Width / 4), 42);
        internal Rectangle Director(int index)
        {
            int usable = Math.Max(200, Math.Min(684, Width - (Stack ? 36 : 260)));
            int label = Math.Clamp(usable / 7, 48, 87);
            int cell = (usable - label) / 5;
            int y = Stack ? Y + 46 : Y;
            return index < 0 ? new(14, y, label - 4, 42) : new(14 + label + cell * index, y, cell - 4, 42);
        }
    }

    private CinemaStrip CinemaHud => new(replay.Presentation!.Viewport.Width, replay.Presentation.BarHeight, replay.DirectorControls);
    private Rectangle CameraBounds => replay.CinemaEnabled ? CinemaHud.Camera : GetScreenshotButton();
    private Rectangle PauseBounds => replay.CinemaEnabled ? CinemaHud.Pause : GetPauseSceneButton();
    private Rectangle SpeedBounds => replay.CinemaEnabled ? CinemaHud.Speed : GetReplaySpeedButton();

    private void DrawCinemaHud(SpriteBatch b, float opacity)
    {
        var paint = replay.Presentation!.Paint;
        CinemaStrip strip = CinemaHud;
        int x = Game1.getMouseX(true), y = Game1.getMouseY(true);
        bool cursor = false;
        string? tip = null;
        bool prompt = replay.WaitingForAnswer || replay.HighlightingAnswer;
        if (opacity > 0)
        {
            if (strip.Bar < strip.Top.Height - 8)
                CinemaPaint.Gradient(b, new(0, 0, strip.Width, strip.Top.Height + 30),
                    paint["Backdrop"] * (.87f * opacity), SpriteEffects.FlipVertically);
            if (replay.DirectorControls && replay.Show is { } show)
            {
                paint.Center(b, $"{show.Number} / {replay.EstimatedTotal}", strip.Director(-1), paint["Act"] * opacity, .88f);
                var status = new Rectangle(18, strip.Director(-1).Bottom + 3, Math.Min(612, strip.Width - 36), 32);
                string mode = PlaybackStatus(show);
                status.Width = Math.Min(status.Width, (int)Math.Ceiling(CinemaPaint.Width(mode, .8f)) + 16);
                paint.Center(b, mode, status, paint["Control"] * (.9f * opacity), .8f);
                foreach (DirectorAction action in directorButtons)
                {
                    string key = action switch
                    {
                        DirectorAction.Previous => "previous", DirectorAction.Next => "next",
                        DirectorAction.Repeat => "repeat", DirectorAction.Stop => "stop",
                        _ => show.Mode == DirectorMode.Interactive ? "to-cinema" : "to-interactive"
                    };
                    Button(strip.Director((int)action), Helper.Translation.Get("director." + key), "director.shortcuts",
                        disabled: action == DirectorAction.Previous && !show.CanGoBack);
                }
            }
            else if (replay.CinemaCanSkip)
                Button(strip.Skip, Helper.Translation.Get("cinema.skip"), "cinema.skip", UiHudIcon.FastForward);
            if (replayService.ActiveIdentity != null)
                Button(strip.Camera, "", "photo.capture", UiHudIcon.Camera, photos.Value.Pending);
            Button(strip.Pause, "", "replay.pause-scene", UiHudIcon.Pause);
            Button(strip.Speed, $"{replay.SpeedMultiplier}x", null, UiHudIcon.FastForward);
            if (GalleryMusicNames.ResolveActiveReplayTitle(replay.StaticMusicCue) is { Length: > 0 } song)
            {
                int room = strip.Camera.Left - (replay.DirectorControls ? strip.Director(4).Right : strip.Skip.Right) - 22;
                int width = Math.Clamp(room, 132, 410);
                int right = room >= 132 ? strip.Camera.Left - 14 : strip.Speed.Right;
                int top = room >= 132 ? strip.Speed.Y + 4 : strip.Top.Bottom + (prompt ? 44 : 0);
                var box = new Rectangle(right - width, top, width, 34);
                if (room < 132) CinemaPaint.Pill(b, box, paint["Backdrop"] * (.64f * opacity));
                GalleryUiSkin.DrawHudIcon(b, UiHudIcon.Music, new(box.X + 8, box.Y + 6, 22, 22), paint["Control"] * opacity);
                string label = GalleryTextFit.Ellipsize(song, width - 46, s => CinemaPaint.Width(s, .8f));
                paint.Center(b, label, new(box.X + 32, box.Y, width - 40, 34), paint["Control"] * opacity, .8f);
            }
        }
        if (prompt)
        {
            string label = AnswerStatus();
            int width = Math.Min(strip.Width - 32, (int)Math.Ceiling(CinemaPaint.Width(label, .9f)) + 36);
            var rect = new Rectangle((strip.Width - width) / 2, opacity > 0 ? strip.Top.Bottom + 4 : 18, width, 36);
            CinemaPaint.Pill(b, rect, paint["Choice"] * .94f);
            paint.Center(b, label, rect, paint["Prompt"], .9f);
        }
        if (tip != null && opacity > .5f)
        {
            string text = Helper.Translation.Get(tip);
            int width = Math.Min(strip.Width - 48, (int)CinemaPaint.Width(text, .82f) + 42);
            var bounds = new Rectangle(Math.Clamp(x - width / 2, 18, strip.Width - width - 18),
                strip.Top.Bottom + (prompt ? 44 : 5), width, 40);
            CinemaPaint.Pill(b, bounds, paint["Choice"] * .96f);
            paint.Center(b, text, GalleryDrawing.Inset(bounds, 14), paint["Text"], .82f);
        }
        if (cursor || opacity > 0 && strip.Top.Contains(x, y)) Game1.game1.drawMouseCursor();

        void Button(Rectangle bounds, string label, string? hint, UiHudIcon? icon = null, bool disabled = false)
        {
            bool hover = !disabled && bounds.Contains(x, y);
            Color color = paint[hover ? "Hover" : "Control"] * (disabled ? .4f * opacity : opacity);
            if (hover)
            {
                tip = hint;
                cursor = true;
                CinemaPaint.Fill(b, new(bounds.X + 9, bounds.Bottom - 2, bounds.Width - 18, 2), color);
            }
            if (icon != null)
            {
                int left = label.Length == 0 ? bounds.Center.X - 13 : bounds.Left + 8;
                GalleryUiSkin.DrawHudIcon(b, icon.Value, new(left, bounds.Center.Y - 13, 26, 26), color);
                bounds = new(bounds.X + 33, bounds.Y, bounds.Width - 34, bounds.Height);
            }
            if (label.Length > 0) paint.Center(b, label, GalleryDrawing.Inset(bounds, 4), color, .91f);
        }
    }

    private static void DrawCinemaCard(SpriteBatch b, CinemaPaint paint, Rectangle area, string line, string title,
        string tip, Texture2D? image, float alpha)
    {
        int w = area.Width, h = area.Height, x = area.Center.X, y = area.Center.Y;
        float size = Math.Clamp(h / 720f, .48f, 1.45f);
        CinemaPaint.Fill(b, area, paint["Card"]);
        CinemaPaint.SoftLight(b, area, paint["Line"] * .09f);
        int footer = area.Bottom - (int)(h * .11f);
        if (image != null && h > 280)
        {
            var frame = new Rectangle(area.X + w / 10, area.Y + h / 12, w * 8 / 10, h * 55 / 100);
            float fit = Math.Min(frame.Width / (float)image.Width, frame.Height / (float)image.Height);
            int iw = (int)(image.Width * fit), ih = (int)(image.Height * fit);
            frame = new(frame.Center.X - iw / 2, frame.Center.Y - ih / 2, iw, ih);
            GalleryPhotos.DrawContained(b, image, frame);
            int edge = Math.Clamp(frame.Height / 11, 12, 45);
            CinemaPaint.Gradient(b, new(frame.X, frame.Y, iw, edge), paint["Card"], SpriteEffects.FlipVertically);
            CinemaPaint.Gradient(b, new(frame.X, frame.Bottom - edge, iw, edge), paint["Card"]);
            for (int i = 0; i < edge; i++)
            {
                Color shade = paint["Card"] * (1 - i / (float)edge);
                CinemaPaint.Fill(b, new(frame.Left + i, frame.Top, 1, ih), shade);
                CinemaPaint.Fill(b, new(frame.Right - i - 1, frame.Top, 1, ih), shade);
            }
            y = area.Y + (int)(h * .735f);
            size *= .83f;
        }
        int half = Math.Max(50, (int)(w * .16f));
        int v = (int)(y - 12 * size);
        for (int i = 0; i < 34; i++)
        {
            int a = i * half / 34, d = (i + 1) * half / 34 - a;
            Color c = paint["Line"] * ((34 - i) / 48f);
            CinemaPaint.Fill(b, new(x + a, v, d, 1), c);
            CinemaPaint.Fill(b, new(x - a - d, v, d, 1), c);
        }
        paint.Center(b, line, new(area.X + w / 12, y - (int)(69 * size), w * 5 / 6, (int)(42 * size)), paint["Act"], 1.03f * size);
        paint.Center(b, title, new(area.X + w / 12, y + (int)(5 * size), w * 5 / 6, (int)(78 * size)), paint["Title"], 2.05f * size);
        paint.Center(b, tip, new(area.X + w / 14, footer, w * 6 / 7, (int)(34 * size)), paint["Tip"] * .82f, .8f * size);
        CinemaPaint.Fill(b, area, Color.Black * (1 - alpha));
    }
}
