using System.Collections.Concurrent;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewValley;

namespace StardewGallery;

internal sealed class GalleryPhotos(IModHelper helper, IMonitor monitor, Action<string, bool> notify) : IDisposable
{
    private EventPhotoStore? store;
    private CaptureRequest? request;
    private EventPhotoStore? nextStore;
    private (Event Target, bool Skippable)? hiddenSkip;
    private Task writer = Task.CompletedTask;
    private readonly ConcurrentQueue<(EventPhotoStore Store, EventIdentity Identity, bool Silent, Exception? Error)> completed = new();
    private readonly Dictionary<string, long> retryAfterMs = [];
    private readonly Dictionary<string, CachedTexture> thumbnails = [];
    private readonly Dictionary<string, CachedTexture> previews = [];
    private long cacheClock;
    private sealed record CaptureRequest(EventPhotoStore Store, EventIdentity Identity, Event Event,
        bool Silent = false, WeddingDateRecord? WeddingDate = null)
    {
        internal CaptureRequest(EventPhotoStore store, EventIdentity identity, Event playing)
            : this(store, identity, playing, false, null) { }
    }
    private sealed class CachedTexture(Texture2D? texture, long used)
    {
        internal Texture2D? Texture { get; } = texture;
        internal long Used { get; set; } = used;
    }

    private Texture2D? polaroidFrame;
    internal Texture2D? PolaroidFrame()
    {
        if (polaroidFrame is { IsDisposed: false }) return polaroidFrame;
        try { return polaroidFrame = helper.ModContent.Load<Texture2D>("assets/PolaroidCardFrame.png"); }
        catch (Exception error)
        {
            monitor.LogOnce($"Could not load the Polaroid frame: {error.Message}", LogLevel.Warn);
            return null;
        }
    }

    internal bool Pending => request is not null;
    internal bool Ready => store is not null;
    internal string RootDirectory => store?.RootDirectory ?? Path.Combine(helper.DirectoryPath, "event-photos");
    internal string? ProfileDirectory => store?.ProfileDirectory;
    internal string? EventDirectory(EventIdentity identity) => store?.EventDirectory(identity);
    internal string DisplaySubdirectory(EventIdentity identity) => store?.RelativeSubdirectory(identity) ?? "event-photos";

    internal void Load(SaveProfileKey profile)
    {
        Dispose();
        var loaded = new EventPhotoStore(Path.Combine(helper.DirectoryPath, "event-photos"), profile, text => monitor.Log(text, LogLevel.Warn));
        // A timed-out writer may still be committing to this same profile.
        if (writer.IsCompleted) store = loaded;
        else nextStore = loaded;
    }

    internal EventPhotoSet Read(EventIdentity identity) => store?.Read(identity) ?? new([], null, ReadOnly: true);

    internal IReadOnlyList<(EventIdentity Identity, EventPhotoSet Photos)> ReadWeddingMemories()
        => store?.ReadWeddingMemories() ?? [];

    internal void Adopt(EventIdentity current, EventIdentity former)
    {
        if (store?.Adopt(current, former) == true)
        {
            InvalidateTextures(current);
            InvalidateTextures(former);
        }
    }

    internal void Request(EventIdentity identity, Event playing)
    {
        if (store is null)
            return;
        if (request is null)
        {
            if (writer.IsCompleted)
                request = new(store, identity, playing);
        }
        else if (request.Silent && ReferenceEquals(request.Event, playing) && request.Identity == identity)
            request = request with { Silent = false };
    }

    internal void RequestSilent(EventIdentity identity, Event playing, WeddingDateRecord? weddingDate = null)
    {
        if (store is not null && request is null)
            request = new(store, identity, playing, Silent: true, WeddingDate: weddingDate);
    }

    internal void Update(Event? playing)
    {
        DrainCompleted();
        if (nextStore is not null && writer.IsCompleted)
        {
            store = nextStore;
            nextStore = null;
        }
        if (request is not null && (!ReferenceEquals(request.Event, playing) || !ReferenceEquals(request.Store, store)))
        {
            RestoreHiddenSkip();
            request = null;
        }
    }

    internal void Capture(SpriteBatch batch, Event? playing)
    {
        CaptureRequest? capture = request;
        if (capture is null)
            return;
        request = null;
        try
        {
            CaptureWorld(batch, playing, capture);
        }
        finally
        {
            RestoreHiddenSkip();
        }
    }

    private void RestoreHiddenSkip()
    {
        if (hiddenSkip is { } hidden)
            hidden.Target.skippable = hidden.Skippable;
        hiddenSkip = null;
    }

    /// <summary>Hide the event's skip button for the frame being photographed; it is drawn with the world.</summary>
    internal void PrepareCapture(Event? playing)
    {
        if (request is null || playing is null || !ReferenceEquals(request.Event, playing) || hiddenSkip is not null)
            return;
        hiddenSkip = (playing, playing.skippable);
        playing.skippable = false;
    }

    private void CaptureWorld(SpriteBatch batch, Event? playing, CaptureRequest capture)
    {
        if (!ReferenceEquals(capture.Event, playing) || !ReferenceEquals(capture.Store, store)
            || !AutoMementoRules.IsTransitionClear(
                Game1.locationRequest is not null,
                Game1.isWarping,
                Game1.fadeToBlackAlpha,
                Game1.globalFade,
                Game1.fadeToBlack,
                Game1.nonWarpFade))
        {
            if (!capture.Silent)
                notify("photo.unavailable", true);
            return;
        }
        try
        {
            RenderTargetBinding[] targets = batch.GraphicsDevice.GetRenderTargets();
            if (targets.Length != 1 || targets[0].RenderTarget is not RenderTarget2D target)
                throw new InvalidOperationException("No current world render target.");
            if (target.Width > 8192 || target.Height > 8192 || (long)target.Width * target.Height > 16_777_216)
                throw new InvalidOperationException("World render target exceeds the capture limit.");
            // Read only the completed world pass. HUD, dialogue and gallery controls are drawn later.
            Color[] pixels = new Color[target.Width * target.Height];
            target.GetData(pixels);
            if (Array.TrueForAll(pixels, pixel => pixel.A == 0))
                throw new InvalidOperationException($"The bound render target ({target.Name}) holds no world image.");
            byte[] rgba = new byte[pixels.Length * 4];
            for (int i = 0; i < pixels.Length; i++)
            {
                rgba[i * 4] = pixels[i].R;
                rgba[i * 4 + 1] = pixels[i].G;
                rgba[i * 4 + 2] = pixels[i].B;
                rgba[i * 4 + 3] = pixels[i].A;
            }
            QueueWrite(capture.Store, capture.Identity, capture.Silent, capture.WeddingDate, rgba, target.Width, target.Height);
        }
        catch (Exception error)
        {
            CaptureFailed(capture.Identity, capture.Silent, error);
        }
    }

    private void QueueWrite(EventPhotoStore destination, EventIdentity identity, bool silent, WeddingDateRecord? weddingDate,
        byte[] rgba, int width, int height)
    {
        writer = writer.ContinueWith(_ =>
        {
            Exception? failure = null;
            try
            {
                byte[] reduced = ManagedPngEncoder.ResizeRgba(rgba, width, height, 512, 288, out int w, out int h);
                destination.Add(identity, ManagedPngEncoder.EncodeRgba(rgba, width, height),
                    ManagedPngEncoder.EncodeRgba(reduced, w, h), weddingDate);
            }
            catch (Exception error) { failure = error; }
            completed.Enqueue((destination, identity, silent, failure));
        }, CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.Default);
    }

    private void DrainCompleted()
    {
        while (completed.TryDequeue(out var result))
        {
            bool current = ReferenceEquals(result.Store, store);
            if (result.Error is { } error)
                CaptureFailed(result.Identity, result.Silent || !current, error);
            else if (current)
            {
                InvalidateTextures(result.Identity);
                if (!result.Silent)
                {
                    notify("photo.captured", false);
                    Game1.playSound("cameraNoise");
                }
            }
        }
    }

    private void CaptureFailed(EventIdentity identity, bool silent, Exception error)
    {
        if (silent)
            monitor.LogOnce($"Auto-memento capture skipped for {identity}: {error.Message}", LogLevel.Warn);
        else
            ReportFailure(error);
    }

    internal void FlushPending()
    {
        if (!writer.Wait(TimeSpan.FromSeconds(5)))
            monitor.Log("Photo write is still finishing in the background.", LogLevel.Warn);
        DrainCompleted();
    }

    internal Texture2D? Cover(EventIdentity identity)
    {
        string? id = Read(identity).CoverId;
        return id is null ? null : Image(identity, id, preview: false);
    }

    internal string? SourceImagePath(EventIdentity identity, string id)
    {
        if (store == null) return null;
        string original = store.ImagePath(identity, id, thumbnail: false);
        if (File.Exists(original)) return original;
        string thumbnail = store.ImagePath(identity, id, thumbnail: true);
        return File.Exists(thumbnail) ? thumbnail : null;
    }

    internal void ReportExportFailure(Exception error)
        => monitor.Log($"Polaroid export failed ({error.GetType().Name}, HRESULT {error.HResult:X8}).", LogLevel.Error);

    internal Texture2D? Image(EventIdentity identity, string id, bool preview)
    {
        if (store is null)
            return null;
        string path = store.ImagePath(identity, id, thumbnail: !preview);
        Dictionary<string, CachedTexture> cache = preview ? previews : thumbnails;
        if (cache.TryGetValue(path, out CachedTexture? hit))
        {
            hit.Used = ++cacheClock;
            return hit.Texture;
        }
        if (retryAfterMs.TryGetValue(path, out long retry) && Environment.TickCount64 < retry)
            return null;
        Texture2D texture;
        try
        {
            string targetPath = path;
            if (!File.Exists(targetPath))
                targetPath = store.ImagePath(identity, id, thumbnail: preview);
            using FileStream file = File.OpenRead(targetPath);
            EventPhotoStore.ValidatePng(file);
            file.Position = 0;
            using Texture2D source = Texture2D.FromStream(Game1.graphics.GraphicsDevice, file);
            Color[] pixels = new Color[source.Width * source.Height];
            source.GetData(pixels);
            texture = Reduced(source.GraphicsDevice, pixels, source.Width, source.Height, preview ? 1280 : 512, preview ? 720 : 288);
        }
        catch (Exception error)
        {
            // A missing or damaged photo is reported once per session, not on every cache refresh.
            monitor.LogOnce($"Photo unavailable; using placeholder: {Path.GetFileName(path)}: {error.Message}", LogLevel.Warn);
            retryAfterMs[path] = Environment.TickCount64 + 3000;
            return null;
        }
        retryAfterMs.Remove(path);
        cache[path] = new(texture, ++cacheClock);
        int limit = preview ? 2 : 24;
        if (cache.Count > limit)
        {
            var oldest = cache.MinBy(pair => pair.Value.Used);
            oldest.Value.Texture?.Dispose();
            cache.Remove(oldest.Key);
        }
        return texture;
    }

    internal void SetCover(EventIdentity identity, string? id)
    {
        try { (store ?? throw new InvalidOperationException("No save loaded.")).SetCover(identity, id); }
        finally { InvalidateTextures(identity); }
    }

    internal void Archive(EventIdentity identity, string id)
    {
        try { (store ?? throw new InvalidOperationException("No save loaded.")).Archive(identity, id); }
        finally { InvalidateTextures(identity); }
    }

    internal void ReportFailure(Exception error)
    {
        monitor.Log($"Photo operation failed: {error}", LogLevel.Error);
        notify("photo.failed", true);
    }

    internal static void DrawCover(SpriteBatch batch, Texture2D texture, Rectangle destination, Color tint)
    {
        var crop = PhotoImageLayout.Crop(texture.Width, texture.Height, destination.Width, destination.Height);
        batch.Draw(texture, destination, new Rectangle(crop.X, crop.Y, crop.Width, crop.Height), tint);
    }

    internal static void DrawContained(SpriteBatch batch, Texture2D texture, Rectangle destination)
    {
        float scale = Math.Min(destination.Width / (float)texture.Width, destination.Height / (float)texture.Height);
        int width = (int)Math.Round(texture.Width * scale), height = (int)Math.Round(texture.Height * scale);
        batch.Draw(texture, new Rectangle(destination.Center.X - width / 2, destination.Center.Y - height / 2, width, height), Color.White);
    }

    internal static Texture2D Reduced(GraphicsDevice device, Color[] pixels, int width, int height, int maxWidth, int maxHeight)
    {
        var size = PhotoImageLayout.Fit(width, height, maxWidth, maxHeight);
        Color[] reduced = new Color[size.Width * size.Height];
        for (int y = 0; y < size.Height; y++)
            for (int x = 0; x < size.Width; x++)
                reduced[y * size.Width + x] = pixels[(int)((long)y * height / size.Height) * width + (int)((long)x * width / size.Width)];
        Texture2D texture = new(device, size.Width, size.Height);
        texture.SetData(reduced);
        return texture;
    }

    internal void InvalidateTextures(EventIdentity identity)
    {
        if (store is null) return;
        string directory = store.EventDirectory(identity);
        bool InDirectory(string path) => Path.GetDirectoryName(path) == directory;
        foreach (var cache in new[] { thumbnails, previews })
        {
            foreach (string path in cache.Keys.Where(InDirectory).ToArray())
            {
                cache[path].Texture?.Dispose();
                cache.Remove(path);
            }
        }
        foreach (string path in retryAfterMs.Keys.Where(InDirectory).ToArray())
            retryAfterMs.Remove(path);
    }

    internal void ReleasePreviews() => Clear(previews);
    internal void ClearTextures() { Clear(thumbnails); Clear(previews); retryAfterMs.Clear(); }
    private static void Clear(Dictionary<string, CachedTexture> cache)
    {
        foreach (CachedTexture item in cache.Values)
            item.Texture?.Dispose();
        cache.Clear();
    }
    public void Dispose()
    {
        RestoreHiddenSkip();
        request = null;
        FlushPending();
        store = null;
        nextStore = null;
        ClearTextures();
    }
}
