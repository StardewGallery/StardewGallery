using System.Text.Json.Serialization;

namespace StardewGallery;

internal enum DirectorOrder { Story, AllRoutes, Custom }
internal enum DirectorMode { Interactive, Cinema }
internal enum DirectorFallback { Manual, OriginalOrFirst }

/// <summary>Only structural keys are persistent. No scripts, dialogue, arbitrary flags or player state.</summary>
internal sealed record DirectorSelection(string Prompt, string Signature, int Option);

internal sealed record DirectorAct(Guid Id, string Asset, string EventId)
{
    [JsonIgnore] internal EventIdentity Identity => new(Asset, EventId);
    public bool Enabled { get; init; } = true;
    public string? VersionKey { get; init; }
    public DirectorSelection[] Choices { get; init; } = [];

    internal static DirectorAct Create(EventIdentity id) => new(Guid.NewGuid(), id.AssetName, id.StorageEventId);

    internal DirectorAct Select(string prompt, DirectorSelection? choice)
    {
        var rest = Choices.Where(c => c.Prompt != prompt);
        return this with { Choices = (choice == null ? rest : rest.Append(choice)).ToArray() };
    }
}

internal sealed record DirectorScript(Guid Id, string Name, string? Character, DirectorAct[] Acts)
{
    public DirectorOrder Order { get; init; } = DirectorOrder.Custom;
    public DirectorMode Mode { get; init; }
    public DirectorFallback Fallback { get; init; }
    public bool Wedding { get; init; } = true;
    public DateTimeOffset UpdatedUtc { get; init; }

    // Keep repeated rows editable when switching out of a custom playlist, but shared
    // prerequisites and identical presentations only play once in the two story modes.
    internal HashSet<Guid> IncludedActs()
    {
        HashSet<(EventIdentity, string?)> seen = [];
        return Acts.Where(a => a.Enabled && (Order == DirectorOrder.Custom || seen.Add((a.Identity, a.VersionKey))))
            .Select(a => a.Id).ToHashSet();
    }

    internal DirectorScript Replace(DirectorAct act)
        => this with { Acts = Acts.Select(item => item.Id == act.Id ? act : item).ToArray() };

    internal DirectorScript Move(int from, int to)
    {
        if ((uint)from >= Acts.Length || (uint)to >= Acts.Length || from == to) return this;
        List<DirectorAct> list = [.. Acts];
        list.RemoveAt(from);
        list.Insert(to, Acts[from]);
        return this with { Order = DirectorOrder.Custom, Acts = list.ToArray() };
    }

    internal DirectorScript Add(DirectorAct act, int? after = null)
    {
        List<DirectorAct> list = [.. Acts];
        list.Insert(after is int i ? Math.Clamp(i + 1, 0, list.Count) : list.Count, act with { Id = Guid.NewGuid() });
        return this with { Order = DirectorOrder.Custom, Acts = list.ToArray() };
    }

    internal DirectorScript Remove(Guid id)
        => this with { Order = DirectorOrder.Custom, Acts = Acts.Where(act => act.Id != id).ToArray() };
}
