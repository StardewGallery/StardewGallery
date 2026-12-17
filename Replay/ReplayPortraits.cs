using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;

namespace StardewGallery;

/// <summary>Loads the game's original portraits in a separate cache owned by one replay scene.</summary>
internal sealed class ReplayPortraits(IMonitor monitor)
{
    private readonly record struct Key(string? Asset, string Name, string? Texture, string? Appearance);
    private readonly Dictionary<Key, Texture2D?> cache = new();
    private readonly HashSet<Texture2D> originals = new(ReferenceEqualityComparer.Instance);
    private ContentManager? content;
    private bool warned;

    // The same native dialogue can be inspected by UI mods both on update and on draw.
    // Never swap the NPC's shared texture, or leave our override on the player's dialogue.
    internal readonly struct Override(Dialogue? dialogue, Texture2D? previous, Texture2D? applied)
    {
        internal void Restore()
        {
            if (dialogue is not null && ReferenceEquals(dialogue.overridePortrait, applied))
                dialogue.overridePortrait = previous;
        }
    }

    internal Override Apply(DialogueBox box)
    {
        if (box.characterDialogue is not { showPortrait: true, speaker: { } speaker } dialogue
            || Game1.options?.showPortraits != true
            || dialogue.indexesWithoutPortrait?.Contains(dialogue.currentDialogueIndex) == true)
            return default;

        try
        {
            if (string.IsNullOrWhiteSpace(speaker.Name)) return default;
            var key = new Key(speaker.Portrait?.Name, speaker.Name, ReadTextureNameForCharacter(speaker.Name), speaker.LastAppearanceId);
            if (!cache.TryGetValue(key, out Texture2D? texture))
            {
                // A broken XNB should only be tried once per scene, including on exceptions.
                cache[key] = null;
                cache[key] = texture = Load(key);
            }
            if (texture is null || texture.IsDisposed) return default;
            var state = new Override(dialogue, dialogue.overridePortrait, texture);
            dialogue.overridePortrait = texture;
            return state;
        }
        catch (Exception error)
        {
            if (!warned)
            {
                warned = true;
                monitor.Log($"回放原版立绘暂不可用，沿用当前立绘。{error.Message}", LogLevel.Debug);
            }
            return default;
        }
    }

    private Texture2D? Load(Key key)
    {
        string? asset = ReplayPortraitRules.ResolveVanillaAsset(key.Asset, key.Name,
            candidate => PackFiles.ResolveContentAsset(Constants.ContentPath, candidate, ".xnb"), key.Texture, key.Appearance);
        if (asset is null) return null;

        content ??= new ContentManager(Game1.content.ServiceProvider, Constants.ContentPath);
        Texture2D texture = content.Load<Texture2D>(asset);
        if (texture.IsDisposed || ReplayPortraitRules.CountSheetFrames(texture.Width, texture.Height) == 0) return null;
        // A private texture is not a game asset request. Don't let a second portrait lookup
        // substitute an HD pack for the explicitly selected original, e.g. in Unboxed.
        texture.Name = null;
        originals.Add(texture);
        return texture;
    }

    internal int ClampFrame(Dialogue dialogue, int frame) =>
        dialogue.overridePortrait is { IsDisposed: false } texture && originals.Contains(texture)
            ? ReplayPortraitRules.ClampPortraitFrame(texture.Width, texture.Height, frame)
            : frame;

    internal void Reset()
    {
        cache.Clear();
        originals.Clear();
        warned = false;
        ContentManager? old = content;
        content = null;
        try { old?.Dispose(); }
        catch (Exception error) { monitor.Log($"释放回放立绘资源失败。{error.Message}", LogLevel.Debug); }
    }

    private static string? ReadTextureNameForCharacter(string characterName)
    {
        try
        {
            return NPC.getTextureNameForCharacter(characterName);
        }
        catch
        {
            // Headless checks or uninitialized character data still resolve via speaker.Name.
            return null;
        }
    }
}
