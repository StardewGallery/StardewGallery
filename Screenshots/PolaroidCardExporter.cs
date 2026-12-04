using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using static StardewGallery.PolaroidCardLayout;

namespace StardewGallery;

internal static class PolaroidCardExporter
{
    internal static string Export(string root, string? sourcePath, Texture2D preview, Caption caption, string photoId, Texture2D? frameTexture)
    {
        GraphicsDevice device = preview.GraphicsDevice;
        using Texture2D? source = LoadSource(sourcePath, device);
        var (width, height) = ComputeGeometry(caption.Quote != null);
        using var target = new RenderTarget2D(device, width, height, false, SurfaceFormat.Color, DepthFormat.None, 0, RenderTargetUsage.PreserveContents);
        using var batch = new SpriteBatch(device);
        var previous = device.GetRenderTargets();
        var viewport = device.Viewport;
        Color[] pixels = new Color[width * height];
        try
        {
            device.SetRenderTarget(target);
            device.Clear(Color.Transparent);
            batch.Begin(samplerState: SamplerState.LinearClamp);
            if (frameTexture is not { IsDisposed: false })
            {
                foreach (var (inset, rgb) in PaperLayers)
                    batch.Draw(Game1.staminaRect, new Rectangle(inset, inset, width - 2 * inset, height - 2 * inset), Ink(rgb));
                batch.Draw(Game1.staminaRect, new Rectangle(PhotoX - 4, PhotoY - 4, PhotoWidth + 8, PhotoHeight + 8), Ink(Recess));
            }
            GalleryPhotos.DrawCover(batch, source ?? preview, new Rectangle(PhotoX, PhotoY, PhotoWidth, PhotoHeight), Color.White);
            batch.End();
            batch.Begin(blendState: BlendState.AlphaBlend, samplerState: SamplerState.PointClamp);
            if (frameTexture is { IsDisposed: false })
                batch.Draw(frameTexture, new Rectangle(0, 0, width, height), Color.White);
            bool hasStamp = !string.IsNullOrWhiteSpace(caption.Stamp);
            DrawLine(caption.Title, hasStamp || caption.Quote != null ? CaptionTop : 736, 1.18f, GallerySpreadDrawing.Ink);
            if (hasStamp) DrawLine(caption.Stamp, 734, .92f, Ink(0x785332));
            if (caption.Quote is { } quote)
            {
                float scale = hasStamp ? .85f : .90f;
                int y = hasStamp ? 776 : 742;
                string text = GalleryDrawing.SanitizeForFont(Game1.smallFont, "“" + quote + "”");
                var lines = GalleryDrawing.ParseTextSafe(text, Game1.smallFont, (int)(CaptionMaxWidth / scale)).Split('\n');
                DrawLine(lines[0], y, scale, GallerySpreadDrawing.Ink);
                if (lines.Length > 1)
                    DrawLine(lines[1] + (lines.Length > 2 ? "…" : ""), y + (int)Math.Ceiling(Game1.smallFont.LineSpacing * scale), scale, GallerySpreadDrawing.Ink);
            }
            batch.End();
        }
        finally
        {
            device.SetRenderTargets(previous);
            device.Viewport = viewport;
        }
        target.GetData(pixels);
        byte[] rgba = new byte[pixels.Length * 4];
        for (int i = 0; i < pixels.Length; i++)
        {
            Color c = pixels[i];
            rgba[i*4] = c.R; rgba[i*4+1] = c.G; rgba[i*4+2] = c.B; rgba[i*4+3] = c.A;
        }
        return WriteExport(root, BuildExportFileName(caption.Title, DateTime.Now, photoId), ManagedPngEncoder.EncodeRgba(rgba,width,height));

        void DrawLine(string value, int y, float scale, Color ink)
        {
            string safe = GalleryDrawing.SanitizeForFont(Game1.smallFont, value.Replace('\n',' ').Replace('\r',' '));
            string fitted = GalleryTextFit.Ellipsize(safe, CaptionMaxWidth / scale, s => GalleryDrawing.MeasureStringSafe(Game1.smallFont,s).X);
            GalleryDrawing.DrawStringSafe(batch, Game1.smallFont, fitted, new Vector2(CaptionLeft, y), ink, 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
        }
    }

    private static Color Ink(uint rgb) => new((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);

    private static Texture2D? LoadSource(string? path, GraphicsDevice device)
    {
        if (path == null) return null;
        try
        {
            using var stream = File.OpenRead(path);
            EventPhotoStore.ValidatePng(stream);
            stream.Position = 0;
            return Texture2D.FromStream(device, stream);
        }
        catch (Exception) { return null; } // The caller owns a usable preview.
    }
}
