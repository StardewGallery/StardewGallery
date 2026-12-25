using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;

namespace StardewGallery;

/// <summary>Shared by the actual menu, chapter cards and the settings preview. All positions are UI coordinates.</summary>
internal sealed class CinemaPaint
{
    private readonly Dictionary<string, Color> colors;
    internal readonly CinemaSettings Settings;
    internal Color this[string field] => colors[field];
    internal CinemaPaint(CinemaSettings settings, Action<string>? invalid = null)
    {
        Settings = settings;
        colors = CinemaColors.Resolve(settings, invalid).ToDictionary(kv => kv.Key, kv =>
            new Color((int)(kv.Value >> 16), (int)(kv.Value >> 8 & 255), (int)(kv.Value & 255)));
    }

    // One shared set of alpha masks per graphics device. Never read back or restart the game's batch.
    private static Texture2D? ramp, pill, light;
    private static Texture2D Mask(ref Texture2D? cache, int width, int height, Func<float, float, float> opacity)
    {
        var device = Game1.graphics.GraphicsDevice;
        if (cache is { IsDisposed: false } && ReferenceEquals(cache.GraphicsDevice, device)) return cache;
        cache?.Dispose();
        var pixels = new Color[width * height];
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
                pixels[y * width + x] = Color.White * Math.Clamp(opacity((x + .5f) / width, (y + .5f) / height), 0, 1);
        cache = new Texture2D(device, width, height);
        cache.SetData(pixels);
        return cache;
    }

    internal static void Fill(SpriteBatch b, Rectangle r, Color color)
    {
        if (r.Width > 0 && r.Height > 0) b.Draw(Game1.staminaRect, r, color);
    }

    internal static void Gradient(SpriteBatch b, Rectangle bounds, Color tint, SpriteEffects effect = SpriteEffects.None) =>
        b.Draw(Mask(ref ramp, 1, 128, (_, y) => y * y * (3 - 2 * y)), bounds, null, tint, 0, Vector2.Zero, effect, 0);

    internal static void SoftLight(SpriteBatch b, Rectangle bounds, Color tint) =>
        b.Draw(Mask(ref light, 128, 128, (x, y) => MathF.Max(0, 1 - 2 * Vector2.Distance(new(x, y), new(.5f, .5f)))), bounds, tint);

    internal static void Pill(SpriteBatch b, Rectangle r, Color color)
    {
        var texture = Mask(ref pill, 65, 64, (x, y) =>
            32.5f - Vector2.Distance(new(x * 65, y * 64), new(Math.Clamp(x * 65, 32f, 33f), 32f)));
        GalleryUiSkin.DrawThreeSlice(b, texture, texture.Bounds, r, 32, 32, color);
    }

    internal void Capsule(SpriteBatch b, Rectangle r, bool selected)
    {
        Color accent = this["Focus"];
        if (selected)
        {
            SoftLight(b, new(r.X - 24, r.Y - 20, r.Width + 48, r.Height + 40), accent * .23f);
            Fill(b, new(r.Left - 11, r.Y + 3, 4, r.Height - 6), accent);
        }
        Pill(b, r, selected ? accent : this["Control"] * .58f);
        r.Inflate(-2, -2);
        Pill(b, r, this[selected ? "Selected" : "Choice"] * .98f);
    }

    internal static float Width(string value, float scale = 1) =>
        GalleryDrawing.MeasureStringSafe(Game1.smallFont, value).X * scale;

    internal void Text(SpriteBatch b, string value, float x, float y, float scale, Color tint, bool stroke = false, float alpha = 1, float pixel = 1)
    {
        if (string.IsNullOrEmpty(value) || scale <= 0) return;
        string safe = GalleryDrawing.SanitizeForFont(Game1.smallFont, value);
        var origin = new Vector2(MathF.Round(x), MathF.Round(y));
        if (stroke && Settings.CinemaOutlineText)
        {
            float d = Math.Max(.5f, Settings.CinemaOutlineWidth * pixel);
            for (int dx = -1; dx <= 1; dx++)
                for (int dy = -1; dy <= 1; dy++)
                    if (dx != 0 || dy != 0) Draw(origin + new Vector2(dx * d, dy * d), this["Outline"] * .94f);
        }
        Draw(origin, tint);
        void Draw(Vector2 p, Color c) => b.DrawString(Game1.smallFont, safe, p, c * alpha, 0, Vector2.Zero, scale, SpriteEffects.None, 0);
    }

    internal void Center(SpriteBatch b, string text, Rectangle bounds, Color color, float scale = 1, bool stroke = false)
    {
        Vector2 size = GalleryDrawing.MeasureStringSafe(Game1.smallFont, text);
        if (size.X <= 0 || size.Y <= 0 || bounds.Width <= 0 || bounds.Height <= 0) return;
        scale = Math.Min(scale, Math.Min(bounds.Width / size.X, bounds.Height / size.Y));
        Text(b, text, bounds.Center.X - size.X * scale / 2, bounds.Center.Y - size.Y * scale / 2, scale, color, stroke);
    }

    internal void Portrait(SpriteBatch b, CinemaPortrait portrait, Rectangle target, float alpha)
    {
        var source = portrait.Region;
        int radius = Math.Min(12, target.Height / 5);
        // Draw the straight middle as one strip. The corners take at most 24 small strips.
        for (int top = 0; top < target.Height;)
        {
            int step = top == radius ? target.Height - radius * 2 : 1;
            float ry = Math.Max(0, radius - Math.Min(top + .5f, target.Height - top - .5f));
            int inset = (int)MathF.Round(radius - MathF.Sqrt(radius * radius - ry * ry));
            var strip = new Rectangle(target.X + inset, target.Y + top, target.Width - 2 * inset, step);
            Fill(b, new(strip.X - 1, strip.Y - 1, strip.Width + 2, step + 2), this["PortraitBorder"] * alpha);
            top += step;
        }
        for (int top = 0; top < target.Height;)
        {
            int step = top == radius ? target.Height - radius * 2 : 1;
            float ry = Math.Max(0, radius - Math.Min(top + .5f, target.Height - top - .5f));
            int inset = (int)MathF.Round(radius - MathF.Sqrt(radius * radius - ry * ry));
            var strip = new Rectangle(target.X + inset, target.Y + top, target.Width - 2 * inset, step);
            Fill(b, strip, this["Choice"] * alpha);
            int sx = inset * source.Width / target.Width;
            int sy = top * source.Height / target.Height;
            int bottom = (top + step) * source.Height / target.Height;
            b.Draw(portrait.Texture, strip, new Rectangle(source.X + sx, source.Y + sy, source.Width - 2 * sx,
                Math.Max(1, bottom - sy)), Color.White * (portrait.Alpha * alpha));
            top += step;
        }
    }
}

/// <summary>One immutable page layout, including all the text that can appear after the typewriter reveal.</summary>
internal sealed class CinemaCaption
{
    internal readonly List<CinemaSegment> Segments;
    internal readonly int Percent;
    internal readonly bool InBar;
    internal readonly int Top, Bottom;
    private readonly string name;
    private readonly float scale, second, nameWidth, portraitLeft;
    private readonly int face, lineHeight, secondHeight, padding, center, bar;
    private readonly Rectangle frame;

    internal CinemaCaption(CinemaSettings settings, Rectangle frame, int bar, CinemaTracks tracks, string name, bool portrait)
    {
        this.frame = frame;
        this.bar = bar;
        this.name = name;
        padding = 8 + (settings.CinemaOutlineText ? settings.CinemaOutlineWidth : 0);
        int basis = Game1.smallFont.LineSpacing;
        float primary = Math.Clamp(frame.Height / 790f, 1f, 1.42f);
        float secondary = primary * .86f;
        int totalFace = settings.CinemaPortraitSize == "Standard" ? 112 : 62;
        int Height(int percent) => 2 * padding + Math.Max(portrait ? totalFace : 0,
            (int)Math.Ceiling(basis * primary * percent / 100)
            + (tracks.Other == null ? 0 : (int)Math.Ceiling(basis * secondary * percent / 100) + 4));
        (Percent, InBar) = settings.Placement(bar, Height);
        scale = primary * Percent / 100;
        second = secondary * Percent / 100;
        lineHeight = (int)Math.Ceiling(basis * scale);
        secondHeight = tracks.Other == null ? 0 : (int)Math.Ceiling(basis * second) + 4;
        face = portrait ? totalFace : 0;
        int height = Height(Percent);
        int lower = frame.Bottom - bar;
        center = InBar ? Math.Min(frame.Bottom - height / 2, lower + bar / 2)
            : Math.Max(frame.Top + height / 2, lower - height / 2 - Math.Clamp(frame.Height / 42, 6, 24));
        Top = center - height / 2;
        Bottom = Top + height;
        int available = frame.Width - 2 * Math.Max(padding, frame.Width / 18) - (face == 0 ? 0 : face + 18);
        nameWidth = name.Length == 0 ? 0 : Math.Min(CinemaPaint.Width(name, scale), available * .35f) + 16;
        Segments = CinemaText.Layout(tracks, line => CinemaPaint.Width(line, scale) + nameWidth <= available,
            line => CinemaPaint.Width(line, second) <= available);
        // Keep the face still between unequal-length segments, including bilingual reveals.
        if (portrait)
        {
            float widest = Segments.Max(s => Math.Max(nameWidth + CinemaPaint.Width(s.Main, scale),
                CinemaPaint.Width(s.Other ?? "", second)));
            portraitLeft = frame.Center.X - (widest + face + 18) / 2f;
        }
    }

    internal void Draw(SpriteBatch b, CinemaPaint paint, CinemaSegment cue, CinemaSegment revealed, CinemaPortrait? image,
        float main = 1, float other = 1, float marker = 1, float pixel = 1)
    {
        // Measure the complete cue, even during a partial reveal, to keep the origin stationary.
        int X(float x) => frame.X + (int)Math.Round((x - frame.X) * pixel);
        int Y(float y) => frame.Y + (int)Math.Round((y - frame.Y) * pixel);
        int horizon = frame.Bottom - bar;
        int fadeTop = Math.Max(frame.Y, Top - Math.Min(130, frame.Height / 6));
        if (!InBar || Top < horizon)
        {
            var tint = paint["Backdrop"] * paint.Settings.CinemaBackdropOpacity;
            CinemaPaint.Gradient(b, new(frame.X, Y(fadeTop), X(frame.Right) - frame.X, Y(Top) - Y(fadeTop)), tint);
            CinemaPaint.Fill(b, new(frame.X, Y(Top), X(frame.Right) - frame.X, Y(horizon) - Y(Top)), InBar ? Color.Black : tint);
        }
        int gap = face == 0 ? 0 : face + 18;
        float middle = frame.Center.X + gap / 2f;
        if (face > 0 && image != null && marker > 0)
        {
            int edge = Math.Max(1, (int)Math.Round(face * pixel));
            paint.Portrait(b, image, new(X(portraitLeft), Y(center - face / 2), edge, edge), marker);
        }
        float y = center - (lineHeight + secondHeight) / 2f;
        float x = middle - (nameWidth + CinemaPaint.Width(cue.Main, scale)) / 2;
        if (nameWidth > 0)
        {
            float nameScale = Math.Min(scale, (nameWidth - 16) / Math.Max(1, CinemaPaint.Width(name)));
            paint.Text(b, name, X(x), Y(y + (scale - nameScale) * Game1.smallFont.LineSpacing / 2),
                nameScale * pixel, paint["Name"], true, marker, pixel);
        }
        paint.Text(b, revealed.Main, X(x + nameWidth), Y(y), scale * pixel, paint["Text"], true, main, pixel);
        if (cue.Other != null && revealed.Other != null)
            paint.Text(b, revealed.Other, X(middle - CinemaPaint.Width(cue.Other, second) / 2),
                Y(y + lineHeight + 4), second * pixel, paint["Translation"], true, other, pixel);
    }
}
