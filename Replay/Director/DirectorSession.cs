using System.Collections.Immutable;

namespace StardewGallery;

internal enum DirectorExit { Natural, Skip, Previous, Repeat, Stop, Failed }

internal sealed record DirectorBaseline(IReadOnlySet<string> Seen, IReadOnlySet<string> Answers,
    IReadOnlySet<string> Mail, IReadOnlySet<string> Topics)
{
    internal bool Has(DirectorFlag f) => f.Kind switch
    {
        DirectorFlagKind.Answer => Answers.Contains(f.Id),
        DirectorFlagKind.Mail => Mail.Contains(f.Id),
        DirectorFlagKind.Topic => Topics.Contains(f.Id),
        _ => Seen.Contains(f.Id)
    };
}

/// <summary>Differences from the real save. A version forced for one scene never becomes a new permission.</summary>
internal sealed class DirectorStateLedger(DirectorBaseline original)
{
    private ImmutableDictionary<DirectorFlag, bool>.Builder changes = ImmutableDictionary.CreateBuilder<DirectorFlag, bool>();
    internal bool Has(DirectorFlag f) => changes.TryGetValue(f, out bool on) ? on : original.Has(f);
    internal ImmutableDictionary<DirectorFlag, bool> Checkpoint() => changes.ToImmutable();
    internal void Restore(ImmutableDictionary<DirectorFlag, bool> checkpoint) => changes = checkpoint.ToBuilder();
    internal bool Decided(DirectorGate gate) => gate.Any.Any(changes.ContainsKey);

    private static void ApplyRoute(DirectorNode node, DirectorStoryGraph graph, IDictionary<DirectorFlag, bool> target)
    {
        foreach (var gate in node.Routes)
        {
            // An OR clause cannot tell us which one of several options the player intended.
            if (gate.Any.Length != 1 || gate.Any[0].Kind == DirectorFlagKind.Seen) continue;
            var flag = gate.Any[0];
            target[flag] = gate.Positive;
            if (gate.Positive)
                foreach (var other in graph.Alternatives(flag)) target[other] = false;
        }
    }

    internal void StartOnRoute(DirectorNode node, DirectorStoryGraph graph) => ApplyRoute(node, graph, changes);

    internal Dictionary<DirectorFlag, bool> Project(DirectorNode node, DirectorVersion? version, DirectorStoryGraph graph)
    {
        Dictionary<DirectorFlag, bool> projected = new(changes);
        ApplyRoute(node, graph, projected);
        foreach (var topic in node.ExpiredTopics) projected[topic] = false;
        // Re-ask the current event only. In particular, clear BOTH mail outcomes before a fresh choice.
        foreach (var flag in node.Choices.Prompts.SelectMany(p => p.Options).SelectMany(o => o.Writes))
            projected[flag] = false;
        if (version != null)
            foreach (var (flag, value) in version.Flags) projected[flag] = value;
        return projected;
    }

    internal void Complete(DirectorNode node, DirectorExit cause, Func<DirectorFlag, bool> live,
        DirectorStoryGraph graph)
    {
        if (cause is not (DirectorExit.Natural or DirectorExit.Skip)) return;
        // Negative commands only propagate a removal actually observed at handoff.
        foreach (var flag in node.Choices.Removals)
            if (!live(flag) && Has(flag)) changes[flag] = false;
        foreach (var flag in node.Outputs)
        {
            if (flag.Kind == DirectorFlagKind.Seen)
            {
                if (cause == DirectorExit.Natural) changes[flag] = true;
                continue;
            }
            bool on = live(flag);
            if (on || node.Choices.Prompts.Any(p => p.Options.Any(o => o.Writes.Contains(flag))))
                changes[flag] = on;
            if (on) foreach (var other in graph.Alternatives(flag)) changes[other] = false;
        }
    }
}

internal sealed class DirectorSession(DirectorScript script, DirectorStoryGraph graph, DirectorBaseline baseline)
{
    // Structurally shared checkpoints keep long playlists from duplicating the entire ledger per act.
    private sealed record History(int Index, ImmutableDictionary<DirectorFlag, bool> Ledger, ImmutableHashSet<string> Groups);
    private readonly List<History> history = [];
    private readonly HashSet<Guid> included = script.IncludedActs();
    private ImmutableHashSet<string> groups = ImmutableHashSet.Create<string>(StringComparer.Ordinal);
    internal DirectorBaseline Original => baseline;
    internal DirectorScript Script => script;
    internal DirectorStoryGraph Graph => graph;
    // Called only at a quiet boundary, before projecting or starting the queued act.
    internal bool Refresh(DirectorStoryGraph updated, Func<DirectorNode, bool> allowed)
    {
        graph = updated;
        if (graph.Find(Act.Identity) is { } current && allowed(current) && OnRouteBeforeStart(current))
        {
            groups = GroupsBeforeCurrent();
            if (current.ParallelGroup is { } group) groups = groups.Add(group);
            if (history.Count == 1)
            {
                Ledger.Restore(ImmutableDictionary<DirectorFlag, bool>.Empty);
                if (script.Order == DirectorOrder.Story) Ledger.StartOnRoute(current, graph);
            }
            history[^1] = new(Index, Ledger.Checkpoint(), groups);
            return true;
        }
        // This entry never played. Do not create a "seen" flag or a previous-act checkpoint for it.
        int next = Index + 1;
        Unavailable++;
        Generation++;
        groups = GroupsBeforeCurrent();
        history.RemoveAt(history.Count - 1);
        Index = history.Count == 0 ? -1 : history[^1].Index;
        if (Index == -1) Ledger.Restore(ImmutableDictionary<DirectorFlag, bool>.Empty);
        return FindNext(next, allowed);
    }

    private ImmutableHashSet<string> GroupsBeforeCurrent() =>
        history.Count > 1 ? history[^2].Groups : ImmutableHashSet.Create<string>(StringComparer.Ordinal);
    private bool OnRouteBeforeStart(DirectorNode node) => history.Count == 1 || OnRoute(node, GroupsBeforeCurrent());
    internal DirectorStateLedger Ledger { get; } = new(baseline);
    internal DirectorMode Mode { get; set; } = script.Mode;
    internal int Index { get; private set; } = -1;
    internal int Number => history.Count;
    internal bool CanGoBack => history.Count > 1;
    internal DirectorAct Act => script.Acts[Index];
    internal DirectorNode Node => graph.Find(Act.Identity)!;
    internal DirectorVersion? Version => Node.Choices.Version(Act.VersionKey);
    internal int Remaining => Candidates(Index + 1).Count();
    internal int Total => Number + Remaining;
    internal int SkippedRoutes { get; private set; }
    internal int Unavailable { get; private set; }
    internal int Generation { get; private set; }
    internal bool VersionMismatch => Node.Choices.VersionMismatch(Act);
    internal int AnswerFor(DirectorPrompt prompt)
    {
        if (VersionMismatch) return -1;
        // A removed or moved question must not turn a stale preset into an implicit first choice.
        bool unmatched = Act.Choices.Any(c => !Node.Choices.Prompts.Any(p => p.Key == c.Prompt));
        return DirectorTiming.Answer(prompt, Act, Original, Mode == DirectorMode.Cinema && !unmatched
            ? Script.Fallback : DirectorFallback.Manual);
    }

    private bool OnRoute(DirectorNode node, IReadOnlySet<string> used)
    {
        if (script.Order != DirectorOrder.Story) return true;
        if (node.ParallelGroup is string group && used.Contains(group)) return false;
        if (Index == -1) return true; // The requested start can itself be a parallel / mid-story act.
        foreach (var gate in node.Routes)
        {
            if (gate.Matches(Ledger.Has)) continue;
            if (Ledger.Decided(gate) || gate.Any.Any(f => graph.Alternatives(f).Any(Ledger.Has))
                || node.ParallelGroup != null) return false;
        }
        return true;
    }

    private IEnumerable<int> Candidates(int start)
    {
        HashSet<string> used = new(groups, StringComparer.Ordinal);
        for (int i = start; i < script.Acts.Length; i++)
        {
            var act = script.Acts[i];
            if (!included.Contains(act.Id) || graph.Find(act.Identity) is not { } node || !OnRoute(node, used)) continue;
            if (node.ParallelGroup is string group) used.Add(group);
            yield return i;
        }
    }

    internal bool Move(DirectorExit cause, Func<DirectorFlag, bool> live, Func<DirectorNode, bool>? allowed = null)
    {
        Generation++;
        SkippedRoutes = Unavailable = 0;
        if (cause is DirectorExit.Stop or DirectorExit.Failed) return false;
        if (cause is DirectorExit.Repeat or DirectorExit.Previous)
        {
            if (history.Count == 0) return false;
            if (cause == DirectorExit.Previous && CanGoBack)
            {
                int target = history.Count - 2;
                while (target >= 0 && (graph.Find(script.Acts[history[target].Index].Identity) is not { } earlier
                    || allowed?.Invoke(earlier) == false)) { target--; Unavailable++; }
                if (target >= 0) history.RemoveRange(target + 1, history.Count - target - 1);
            }
            var checkpoint = history[^1];
            Ledger.Restore(checkpoint.Ledger);
            groups = checkpoint.Groups;
            Index = checkpoint.Index;
            return graph.Find(Act.Identity) is { } current && allowed?.Invoke(current) != false;
        }
        if (Index >= 0) Ledger.Complete(Node, cause, live, graph);
        return FindNext(Index + 1, allowed);
    }

    private bool FindNext(int start, Func<DirectorNode, bool>? allowed)
    {
        for (int i = start; i < script.Acts.Length; i++)
        {
            DirectorAct act = script.Acts[i];
            if (!included.Contains(act.Id)) continue;
            if (graph.Find(act.Identity) is not { } node || allowed?.Invoke(node) == false)
            {
                Unavailable++;
                continue;
            }
            if (!OnRoute(node, groups))
            {
                SkippedRoutes++;
                continue;
            }
            // Starting from a specific branch is an explicit route choice. Custom/all-routes only
            // override the current scene and never silently rewrite a subsequent shared scene.
            if (Index == -1 && script.Order == DirectorOrder.Story) Ledger.StartOnRoute(node, graph);
            Index = i;
            if (node.ParallelGroup is string group) groups = groups.Add(group);
            history.Add(new(Index, Ledger.Checkpoint(), groups));
            return true;
        }
        return false;
    }

    internal Dictionary<DirectorFlag, bool> Project() => Ledger.Project(Node, Version, graph);

    internal string? WeddingCharacter()
    {
        if (!script.Wedding || !CanGoBack || Node.Stage < 2) return null;
        var last = graph.Find(script.Acts[history[^2].Index].Identity);
        if (last is null || last.Stage >= 2) return null;
        return Node.Entry.Ownership.Owners.Select(o => o.Name)
            .FirstOrDefault(name => last.Entry.Ownership.Owners.Any(o => o.Name == name));
    }
}

internal static class DirectorTiming
{
    internal const int DrawTimeout = 120;
    internal const int HighlightTicks = 48;
    internal const int InterludeTicks = 84;
    internal const int WeddingTicks = 150;

    internal static int Answer(DirectorPrompt prompt, DirectorAct act, DirectorBaseline original, DirectorFallback fallback)
    {
        if (act.Choices.Any(c => c.Prompt == prompt.Key)) return prompt.Preset(act)?.Option ?? -1;
        if (fallback == DirectorFallback.Manual || prompt.Impact != DirectorImpact.Ordinary || prompt.Options.Length == 0) return -1;
        int chosen = prompt.Original(original.Answers, original.Mail);
        if (chosen >= 0) return chosen;
        return prompt.Options.Any(o => o.Writes.Any(original.Has)) ? -1 : 0;
    }
}
