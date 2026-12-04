using System.Globalization;
using System.Text;

namespace StardewGallery;

internal static class PolaroidCardLayout
{
    internal const int CanvasWidth = 1200, CanvasHeight = 896;
    internal const int PhotoX = 96, PhotoY = 90, PhotoWidth = 1008, PhotoHeight = 558;
    internal const int CaptionLeft = 96, CaptionTop = 684, CaptionMaxWidth = 896;
    internal sealed record Caption(string Title, string Stamp, string? Quote);
    internal static (int CanvasWidth, int CanvasHeight) ComputeGeometry(bool hasQuote)
        => (CanvasWidth, CanvasHeight);

    internal static Caption BuildCaption(EventIdentity identity, string title, string? owner, string location,
        string? date, bool unlockedForViewing, string? storyQuote)
    {
        if (WeddingMemento.IsWeddingIdentity(identity))
            return new(title, date ?? location, null);
        bool titleIncludesLocation = !string.IsNullOrWhiteSpace(location)
            && title.TrimEnd().EndsWith(location.Trim(), StringComparison.OrdinalIgnoreCase);
        string stamp = titleIncludesLocation ? date ?? "" : date == null ? location : date + " · " + location;
        return new(string.IsNullOrWhiteSpace(owner) ? title : owner + " · " + title,
            stamp,
            unlockedForViewing && !string.IsNullOrWhiteSpace(storyQuote) ? storyQuote.Trim() : null);
    }

    internal static string BuildExportFileName(string title, DateTime timestamp, string photoId)
    {
        static string Slug(string text, int limit)
        {
            var builder = new System.Text.StringBuilder();
            foreach (var rune in text.EnumerateRunes())
            {
                if (builder.Length + rune.Utf16SequenceLength > limit) break;
                builder.Append(System.Text.Rune.IsControl(rune) || "<>:\"/\\|?*".Contains(rune.ToString()) ? "-" : rune.ToString());
            }
            string slug = builder.ToString().Trim(' ', '.', '-');
            return slug.Length == 0 ? "Photo" : slug;
        }
        return $"Polaroid-{Slug(title, 64)}-{timestamp.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture)}-{Slug(photoId, 8)}.png";
    }

    internal static string ResolveExportPath(string photoRoot, string fileName)
    {
        string directory = Path.GetFullPath(Path.Combine(photoRoot, "exports"));
        if (fileName.IndexOfAny("<>:\"/\\|?*".ToCharArray()) >= 0 || fileName.Any(char.IsControl)
            || !fileName.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Invalid export filename.", nameof(fileName));
        string path = Path.GetFullPath(Path.Combine(directory, fileName));
        if (Path.GetDirectoryName(path) != directory) throw new ArgumentException("Invalid export directory.");
        string stem = Path.GetFileNameWithoutExtension(path);
        for (int i = 2; File.Exists(path); i++) path = Path.Combine(directory, $"{stem}-{i}.png");
        return path;
    }

    internal static string WriteExport(string photoRoot, string name, byte[] png)
    {
        string path = ResolveExportPath(photoRoot, name);
        string directory = Path.GetDirectoryName(path)!;
        Directory.CreateDirectory(directory);
        string pending = Path.Combine(directory, Guid.NewGuid().ToString("N") + ".pending");
        try
        {
            using (var stream = new FileStream(pending, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                stream.Write(png);
                stream.Flush(true);
            }
            while (true)
            {
                try { File.Move(pending, path); break; }
                catch (IOException) when (File.Exists(path)) { path = ResolveExportPath(photoRoot, name); }
            }
            return "event-photos/exports/" + Path.GetFileName(path);
        }
        finally { File.Delete(pending); }
    }

    // Shared frame layers, from the outer walnut edge to the recessed photo surround.
    internal static readonly (int Inset, uint Rgb)[] PaperLayers = [(0,0x503423), (3,0xb38a52), (6,0xf1dfbc)];
    internal const uint Recess = 0x62452e;

    internal static (byte[] Rgba, int Width, int Height) ComposeFrameRgba(ReadOnlySpan<byte> sourceRgba,
        int srcWidth, int srcHeight, ReadOnlySpan<byte> frameRgba = default)
    {
        if (srcWidth <= 0 || srcHeight <= 0 || sourceRgba.Length != checked(srcWidth * srcHeight * 4))
            throw new ArgumentException("Invalid RGBA dimensions.");
        const int width = CanvasWidth, height = CanvasHeight;
        byte[] rgba = new byte[width * height * 4];
        if (frameRgba.IsEmpty)
        {
            foreach (var (inset, rgb) in PaperLayers) Fill(inset, inset, width - 2 * inset, height - 2 * inset, rgb);
            Fill(PhotoX - 4, PhotoY - 4, PhotoWidth + 8, PhotoHeight + 8, Recess);
        }
        else if (frameRgba.Length != rgba.Length)
            throw new ArgumentException("Invalid frame dimensions.", nameof(frameRgba));
        var crop = PhotoImageLayout.Crop(srcWidth, srcHeight, PhotoWidth, PhotoHeight);
        for (int y = 0; y < PhotoHeight; y++)
            for (int x = 0; x < PhotoWidth; x++)
            {
                int sx = crop.X + (int)((long)x * crop.Width / PhotoWidth);
                int sy = crop.Y + (int)((long)y * crop.Height / PhotoHeight);
                sourceRgba.Slice((sy * srcWidth + sx) * 4, 4).CopyTo(rgba.AsSpan(((PhotoY+y)*width+PhotoX+x)*4, 4));
            }
        for (int i = 0; i < frameRgba.Length; i += 4)
        {
            int alpha = frameRgba[i + 3];
            if (alpha == 0) continue;
            if (alpha == 255)
            {
                frameRgba.Slice(i, 4).CopyTo(rgba.AsSpan(i));
                continue;
            }
            int under = rgba[i + 3] * (255 - alpha);
            int combined = alpha * 255 + under;
            for (int channel = i; channel < i + 3; channel++)
                rgba[channel] = (byte)((frameRgba[channel] * alpha * 255 + rgba[channel] * under + combined / 2) / combined);
            rgba[i + 3] = (byte)((combined + 127) / 255);
        }
        return (rgba, width, height);

        void Fill(int left,int top,int w,int h,uint rgb)
        {
            for (int y = top; y < top+h; y++)
                for (int x = left; x < left+w; x++)
                {
                    int i = (y*width+x)*4;
                    rgba[i] = (byte)(rgb >> 16); rgba[i+1] = (byte)(rgb >> 8); rgba[i+2] = (byte)rgb; rgba[i+3] = 255;
                }
        }
    }
}
