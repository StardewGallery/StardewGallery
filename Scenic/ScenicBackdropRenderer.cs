using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewValley;

namespace StardewGallery;

/// <summary>
/// Loads the two native scenic suites and seasonal custom backdrops
/// and draws them at strict screen-space integer pixel zoom.
/// </summary>
internal sealed class ScenicBackdropRenderer(IModContentHelper modContent, IMonitor monitor, IGameContentHelper? gameContent = null, string? root = null, Func<string>? mode = null)
{
    private readonly Dictionary<string, Texture2D> cache = new(StringComparer.OrdinalIgnoreCase);

    private readonly Dictionary<string, long> retryAfterMs = new(StringComparer.OrdinalIgnoreCase);

    private readonly Dictionary<string, Texture2D> owned = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Dictionary<string, CustomBackdropManifestEntry>> catalogs = new();
    private Dictionary<string, CustomBackdropManifestEntry> Catalog(string season)
    {
        season = ScenicWindowRules.NormalizeSeasonCapitalized(season);
        if (catalogs.TryGetValue(season, out var catalog)) return catalog;
        Dictionary<string, CustomBackdropManifestEntry> entries = new();
        try { entries = gameContent?.Load<Dictionary<string, CustomBackdropManifestEntry>>(CustomBackdropCatalog.Manifest) ?? entries; }
        catch (Exception error) { monitor.LogOnce(error.Message, LogLevel.Warn); }
        return catalogs[season] = root == null ? new(StringComparer.OrdinalIgnoreCase) : CustomBackdropCatalog.Build(root, season, entries, msg => monitor.LogOnce(msg, LogLevel.Warn));
    }

    internal bool UsesAsset(IAssetName name) => name.IsEquivalentTo(CustomBackdropCatalog.Manifest) ||
        catalogs.Values.SelectMany(c => c).Where(p => p.Key.StartsWith("cp:")).SelectMany(p =>
            new[] { p.Value.DayAsset, p.Value.DuskAsset, p.Value.NightAsset }).Any(path => !string.IsNullOrWhiteSpace(path) && name.IsEquivalentTo(path));

    internal string[] Pool(string season) => new[] { ScenicWindowRules.Nature, ScenicWindowRules.Festival }
        .Concat(Catalog(season).Keys.OrderBy(k => k, StringComparer.OrdinalIgnoreCase)).ToArray();

    private (string Name, string Season, int Seed, string Mode, string? Preview, string? Pin)? lastSelection;
    private string selected = ScenicWindowRules.Nature;

    internal string Select(string name, string season, string? preview, string? pin)
    {
        int seed = Game1.Date?.TotalDays ?? (int)(Game1.stats?.DaysPlayed ?? 0);
        string rotation = mode?.Invoke() ?? "SmartAffinity";
        var key = (name, season, seed, rotation, preview, pin);
        if (lastSelection == key) return selected;
        var preferred = Catalog(season).Where(p => p.Value.PreferredVillagers?.Contains(name.Trim(), StringComparer.OrdinalIgnoreCase) == true).Select(p => p.Key).OrderBy(k => k, StringComparer.OrdinalIgnoreCase).ToArray();
        selected = ScenicWindowRules.SelectVariant(name, season, seed, rotation, Pool(season), preferred, preview, pin);
        lastSelection = key;
        return selected;
    }

    internal string DisplayName(string season, string id, ITranslationHelper i18n)
    {
        if (Catalog(season).TryGetValue(id, out var entry)) return string.IsNullOrWhiteSpace(entry.DisplayName) ? id[ (id.IndexOf(':') + 1)..] : entry.DisplayName;
        return i18n.Get($"scenic.suite.{ScenicWindowRules.NormalizeSeasonCapitalized(season).ToLowerInvariant()}-{(id == ScenicWindowRules.Festival ? "b" : "a")}");
    }

    internal void Draw(SpriteBatch b, ScenicStageLayout layout, string? rawSeason, int timeOfDay, ScenicWeatherKind weather, string variant = ScenicWindowRules.Nature)
    {
        if (b is null)
            return;

        var phase = ScenicWindowRules.ResolveTimePhase(timeOfDay);
        bool tint = false;
        Texture2D? texture = null;
        if (Catalog(rawSeason ?? "Spring").TryGetValue(variant, out var entry))
        {
            string path = new[] { phase == ScenicTimePhase.Night ? entry.NightAsset : phase == ScenicTimePhase.Dusk ? entry.DuskAsset : entry.DayAsset,
                entry.DayAsset, entry.DuskAsset, entry.NightAsset }.First(s => !string.IsNullOrWhiteSpace(s));
            texture = LoadBackdrop(path, variant.StartsWith("local:") ? "local" : "cp");
            tint = texture != null && string.IsNullOrWhiteSpace(entry.DuskAsset) && string.IsNullOrWhiteSpace(entry.NightAsset);
        }
        texture ??= LoadBackdrop(ScenicWindowRules.ResolveAssetPath(rawSeason, timeOfDay, variant));
        Rectangle stageRect = new(layout.StageX, layout.StageY, layout.StageWidth, layout.StageHeight);

        if (texture is not null && !texture.IsDisposed)
        {
            b.Draw(texture, stageRect, Color.White);
            if (tint && Game1.staminaRect is { } wash && phase != ScenicTimePhase.Day)
                b.Draw(wash, stageRect, phase == ScenicTimePhase.Dusk ? new Color(255, 138, 72) * .20f : new Color(24, 36, 84) * .38f);
        }
        else if (Game1.staminaRect is { } fallbackRect)
        {
            b.Draw(fallbackRect, stageRect, FallbackColor(rawSeason, ScenicWindowRules.ResolveTimePhase(timeOfDay)));
        }

        (byte r, byte g, byte bl, float alpha) = ScenicWindowRules.WeatherWashOverlay(weather);
        if (alpha > 0.005f && Game1.staminaRect is { } washRect)
            b.Draw(washRect, stageRect, new Color(r, g, bl) * alpha);
    }

    internal void Invalidate()
    {
        foreach (var texture in owned.Values) texture.Dispose();
        owned.Clear();
        catalogs.Clear();
        lastSelection = null;
        cache.Clear();
        retryAfterMs.Clear();
    }

    private Texture2D? LoadBackdrop(string assetPath, string source = "builtin")
    {
        var textures = source == "local" ? owned : cache;
        string key = source + ":" + assetPath;
        if (textures.TryGetValue(key, out Texture2D? existing))
        {
            if (!existing.IsDisposed)
                return existing;
            textures.Remove(key);
        }

        if (retryAfterMs.TryGetValue(key, out long retry) && Environment.TickCount64 < retry)
            return null;
        try
        {
            Texture2D loaded;
            if (source == "local")
            {
                using var stream = File.OpenRead(assetPath);
                if (!CustomBackdropCatalog.ValidHeader(stream)) throw new InvalidDataException("Invalid backdrop header.");
                stream.Position = 0;
                loaded = Texture2D.FromStream(Game1.graphics.GraphicsDevice, stream);
            }
            else loaded = source == "cp" ? gameContent!.Load<Texture2D>(assetPath) : modContent.Load<Texture2D>(assetPath);
            if (!CustomBackdropCatalog.ValidSize(loaded.Width, loaded.Height))
            {
                if (source == "local") loaded.Dispose();
                throw new InvalidDataException("Invalid backdrop dimensions.");
            }
            if (loaded is null || loaded.IsDisposed)
                throw new InvalidDataException("Backdrop texture is unavailable.");
            retryAfterMs.Remove(key);
            textures[key] = loaded;
            return loaded;
        }
        catch (Exception error)
        {
            retryAfterMs[key] = Environment.TickCount64 + 3000;
            monitor.LogOnce($"Could not load scenic backdrop '{assetPath}': {error.Message}", LogLevel.Warn);
            return null;
        }
    }

    internal static Color FallbackColor(string? rawSeason, ScenicTimePhase phase)
    {
        string season = WeddingDateRecord.NormalizeSeason(rawSeason) ?? "spring";
        if (phase == ScenicTimePhase.Night)
            return season == "winter" ? new Color(24, 39, 89) : new Color(26, 38, 80);
        if (phase == ScenicTimePhase.Dusk)
            return new Color(150, 89, 133);
        return season switch
        {
            "summer" => new Color(72, 167, 244),
            "fall" => new Color(110, 176, 232),
            "winter" => new Color(139, 194, 240),
            _ => new Color(106, 187, 244)
        };
    }
}
