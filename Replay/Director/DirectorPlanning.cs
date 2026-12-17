using StardewModdingAPI;
using StardewValley;

namespace StardewGallery;

internal static class DirectorPlanning
{
    internal static DirectorStoryGraph Build(GalleryCatalog catalog, string? character)
    {
        Dictionary<string, string?> text = new(StringComparer.Ordinal);
        string? Translate(string key)
        {
            if (!text.TryGetValue(key, out var loaded)) text[key] = loaded = SafeTranslationLoader.TryLoad(Game1.content, key);
            return loaded;
        }
        return new(catalog, catalog.StoryEntries, new ConditionParser(Event.SplitPreconditions, ArgUtility.SplitBySpaceQuoteAware),
            Translate, character);
    }

    internal static string? Warning(DirectorNode node)
    {
        if (node.Stage >= 2 && !node.Entry.Ownership.Owners.Any(o => o.Name == Game1.player.spouse)
            || node.NeedsHouse && Game1.player.HouseUpgradeLevel < 1) return "director.risk-home";
        if (node.Uncertain || node.Choices.Incomplete || node.Choices.Commands.Any(command =>
                !Event.TryGetEventCommandHandler(command, out var handler)
                || handler.GetInvocationList().Any(h => h.Method.DeclaringType != typeof(Event.DefaultCommands))))
            return "director.risk-mod";
        return null;
    }
}

internal sealed record DirectorRequest(DirectorScript Script, DirectorStoryGraph Graph,
    Func<DirectorNode, ReplayAccess> Access, Func<DirectorStoryGraph?> Refresh, Func<bool> Authorized);
