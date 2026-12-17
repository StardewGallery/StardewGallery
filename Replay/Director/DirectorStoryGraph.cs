namespace StardewGallery;

/// <summary>A disjunction of alternatives, or its negation. Never inferred from an arbitrary GSQ subexpression.</summary>
internal sealed record DirectorGate(DirectorFlag[] Any, bool Positive)
{
    internal bool Matches(Func<DirectorFlag, bool> has) => Any.Any(has) == Positive;
}

internal sealed class DirectorNode(GalleryEvent entry, DirectorChoiceGraph choices)
{
    internal GalleryEvent Entry { get; } = entry;
    internal EventIdentity Identity => Entry.Resolved.Identity;
    internal DirectorChoiceGraph Choices { get; } = choices;
    internal int Stage { get; set; }
    internal int Points { get; set; }
    internal string? ParallelGroup { get; set; }
    internal List<DirectorGate> Requirements { get; } = [];
    internal HashSet<DirectorGate> Routes { get; } = [];
    internal HashSet<DirectorFlag> ExpiredTopics { get; } = [];
    internal HashSet<DirectorNode> Parents { get; } = [];
    internal HashSet<DirectorNode> Children { get; } = [];
    internal HashSet<DirectorFlag> Outputs { get; } = [];
    internal bool NeedsHouse { get; set; }
    internal bool Uncertain { get; set; }

    // Only label a native scene when both its identity and an effective route agree.
    internal string? RouteTitleKey => (Entry.LocationName, Entry.EventId) switch
    {
        ("Farm", "55") when OnMailRoute("LeahArtShowSuggestion") => "director.art-invite",
        ("Town", "53") when OnMailRoute("LeahArtShowSuggestion") => "director.art-show",
        ("LeahHouse", "584059") when OnMailRoute("LeahInternet") => "director.art-web",
        _ => null
    };

    private bool OnMailRoute(string id) => Routes.Any(g => g.Positive && g.Any is [{ Kind: DirectorFlagKind.Mail } f] && f.Id == id);
}

/// <summary>Built once per edit/launch from currently resolved entries. Does not change catalog groups or permissions.</summary>
internal sealed class DirectorStoryGraph
{
    private readonly Dictionary<EventIdentity, DirectorNode> nodes = [];
    private readonly Dictionary<DirectorFlag, HashSet<DirectorFlag>> alternatives = [];
    internal IEnumerable<DirectorNode> Nodes => nodes.Values;
    internal DirectorNode? Find(EventIdentity id) => nodes.GetValueOrDefault(id);
    internal IEnumerable<DirectorFlag> Alternatives(DirectorFlag flag)
        => alternatives.TryGetValue(flag, out var options) ? options : Array.Empty<DirectorFlag>();

    internal DirectorStoryGraph(GalleryCatalog catalog, IEnumerable<GalleryEvent> stories, ConditionParser parser,
        Func<string, string?>? translate = null, string? character = null)
    {
        var counts = catalog.AllEntries.GroupBy(e => e.EventId, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.Count(), StringComparer.Ordinal);
        foreach (var e in stories.Where(e => e.IsStory).DistinctBy(e => e.Resolved.Identity))
        {
            var raw = ParallelBranchAnalyzer.ReadFacts(e, parser);
            DirectorNode n = new(e, new DirectorChoiceGraph(e.Resolved, translate))
            {
                ParallelGroup = catalog.ParallelGroups.GetValueOrDefault(e.Resolved.Identity),
                Stage = (int)raw.RomanceStage,
                Points = e.Ownership.Owners.FirstOrDefault(o => o.Name == character)?.FriendshipPoints ?? raw.MaxOwnerPoints
            };
            nodes.Add(n.Identity, n);
            void Require(DirectorFlagKind kind, IEnumerable<string> ids, bool positive)
            {
                var set = ids.Distinct(StringComparer.Ordinal).Select(id => new DirectorFlag(kind, id)).ToArray();
                if (set.Length > 0) n.Requirements.Add(new(set, positive));
            }
            foreach (string id in raw.SingleRequiredEvents) Require(DirectorFlagKind.Seen, [id], true);
            foreach (string id in raw.ForbiddenEvents) Require(DirectorFlagKind.Seen, [id], false);
            foreach (var group in raw.PositiveAnswerDisjunctions) Require(DirectorFlagKind.Answer, group, true);
            foreach (string id in raw.ForbiddenAnswers) Require(DirectorFlagKind.Answer, [id], false);
            foreach (var expr in parser.ParseRawKey(e.EventKey).Conditions)
            {
                switch (expr)
                {
                    case MailCondition mail:
                        Require(DirectorFlagKind.Mail, [mail.MailId], !mail.Negated);
                        break;
                    case ActiveDialogueEventCondition topic:
                        Require(DirectorFlagKind.Topic, [topic.Id], !topic.Negated);
                        break;
                    case InUpgradedHouseCondition or SpouseBedCondition: n.NeedsHouse = true; break;
                    case OpaqueCondition: n.Uncertain = true; break;
                    case NativeQueryCondition query:
                        if (!SafeGameQuery.TryParse(query.Query, out var clauses)) { n.Uncertain = true; break; }
                        if (query.Negated && clauses.Count != 1) break;
                        foreach (var clause in clauses)
                        {
                            string[] a = clause.Arguments;
                            if (a.Length < 2 || a[0].ToLowerInvariant() is not ("current" or "host" or "target" or "0")) continue;
                            bool positive = !(query.Negated ^ clause.Negated);
                            if (clause.Name == "PLAYER_HAS_MAIL" && (a.Length == 2 || a[2].Equals("Received", StringComparison.OrdinalIgnoreCase)))
                                Require(DirectorFlagKind.Mail, [a[1]], positive);
                            if (clause.Name == "PLAYER_HAS_CONVERSATION_TOPIC")
                                Require(DirectorFlagKind.Topic, a.Skip(1), positive);
                            if (clause.Name == "PLAYER_FARMHOUSE_UPGRADE") n.NeedsHouse = true;
                        }
                        break;
                }
            }
            if (counts.GetValueOrDefault(e.EventId) == 1) n.Outputs.Add(new(DirectorFlagKind.Seen, e.EventId));
            n.Outputs.UnionWith(n.Choices.Writes);
            foreach (var prompt in n.Choices.Prompts)
                foreach (var option in prompt.Options)
                    n.Outputs.UnionWith(option.Writes);
        }

        var allOutputs = Nodes.SelectMany(n => n.Outputs).ToHashSet();
        var writers = Nodes.SelectMany(n => n.Outputs.Select(flag => (flag, n)))
            .GroupBy(pair => pair.flag).Where(g => g.Count() == 1).ToDictionary(g => g.Key, g => g.First().n);
        var deliveries = Nodes.SelectMany(n => n.Choices.DeferredMail.Select(flag => (flag, n)))
            .GroupBy(p => p.flag).Where(g => g.Count() == 1).ToDictionary(g => g.Key, g => g.First().n);
        var decisions = new Dictionary<DirectorFlag, DirectorPrompt>();
        var ambiguous = new HashSet<DirectorFlag>();
        foreach (var n in Nodes)
        foreach (var prompt in n.Choices.Prompts)
        {
            // Only disjoint outputs from choices in this same question may cancel one another.
            foreach (var flag in prompt.Options.SelectMany(o => o.Writes).Distinct())
            {
                if (!writers.ContainsKey(flag) || prompt.Options.All(o => o.Writes.Contains(flag))) continue;
                if (!decisions.TryAdd(flag, prompt)) ambiguous.Add(flag);
            }
        }
        foreach (var flag in ambiguous) decisions.Remove(flag);
        foreach (var (flag, prompt) in decisions)
        {
            alternatives[flag] = prompt.Options.SelectMany(o => o.Writes)
                .Where(other => other != flag && decisions.GetValueOrDefault(other) == prompt
                    && !prompt.Options.Any(o => o.Writes.Contains(flag) && o.Writes.Contains(other))).ToHashSet();
        }

        void Connect(DirectorNode parent, DirectorNode child)
        {
            if (parent == child) return;
            child.Parents.Add(parent);
            parent.Children.Add(child);
        }
        foreach (var n in Nodes)
        {
            foreach (var gate in n.Requirements)
            {
                var sources = gate.Any.Select(f => writers.GetValueOrDefault(f)).Distinct().ToArray();
                if (gate.Positive && sources is [DirectorNode parent])
                    Connect(parent, n);
                else if (gate.Positive && gate.Any is [{ Kind: DirectorFlagKind.Mail } letter]
                    && deliveries.TryGetValue(letter, out var sender) && !allOutputs.Contains(letter))
                    Connect(sender, n);
                else if (gate.Positive && gate.Any is [{ Kind: DirectorFlagKind.Seen } marker]
                    && !counts.ContainsKey(marker.Id) && catalog.FindPrerequisite(marker.Id)?.Sources is [var rule]
                    && rule.SetsMarker && rule.SkipCondition is null && SafeGameQuery.TryParse(rule.Condition, out var conditions))
                {
                    // A trigger can suggest chronology. Do not synthesize an executed action or a received letter.
                    foreach (var c in conditions.Where(c => !c.Negated && c.Name == "PLAYER_HAS_SEEN_EVENT"
                        && c.Arguments.Length == 2 && c.Arguments[0].Equals("Current", StringComparison.OrdinalIgnoreCase)))
                        if (writers.TryGetValue(new(DirectorFlagKind.Seen, c.Arguments[1]), out var before)) Connect(before, n);
                }
                // Native A <topic> waits for a temporary topic to expire. It is not the
                // opposite branch of a question which started the intervening wait.
                if (!gate.Positive && gate.Any is [{ Kind: DirectorFlagKind.Topic } expired])
                {
                    if (writers.TryGetValue(expired, out var previous) && n.Requirements.Any(g => g.Positive
                        && g.Any is [{ Kind: DirectorFlagKind.Seen } seen] && seen.Id == previous.Entry.EventId))
                        n.ExpiredTopics.Add(expired);
                    continue;
                }
                if (gate.Any.All(decisions.ContainsKey))
                {
                    n.Routes.Add(gate);
                    foreach (var flag in gate.Any) decisions[flag].Impact = DirectorImpact.Later;
                }
                else if (n.ParallelGroup != null && gate.Any.All(f => f.Kind is DirectorFlagKind.Seen or DirectorFlagKind.Answer))
                {
                    // Same-group mutual k X guards are resolved by the group picker, not as simultaneous requirements.
                    if (!gate.Any.Any(f => writers.TryGetValue(f, out var owner) && owner.ParallelGroup == n.ParallelGroup))
                        n.Routes.Add(gate);
                }
            }
            foreach (var read in n.Choices.Reads)
            foreach (var kind in new[] { DirectorFlagKind.Answer, DirectorFlagKind.Mail })
            {
                DirectorFlag flag = new(kind, read);
                if (!decisions.TryGetValue(flag, out var prompt) || writers[flag] == n) continue;
                prompt.Impact = DirectorImpact.Later;
                Connect(writers[flag], n);
                if (n.Choices.Versions.Any(v => v.Fork?.RequiredId == read)) continue;
                foreach (DirectorOption option in prompt.Options.Where(o => o.Writes.Count > 0))
                {
                    string key = EventHashes.RootDefinition(n.Choices.Fingerprint, prompt.Signature + "/" + Array.IndexOf(prompt.Options, option));
                    if (n.Choices.Versions.Any(v => v.Key == key)) continue;
                    var flags = prompt.Options.SelectMany(o => o.Writes).Distinct()
                        .Where(f => decisions.GetValueOrDefault(f) == prompt).ToDictionary(f => f, f => option.Writes.Contains(f));
                    n.Choices.Versions.Add(new(key, option.Text, null, flags));
                }
            }
            LabelForks(n);
        }

        // Give a flat set of forks its real upstream choices, including a single implicit
        // default (e.g. Elliott's third genre). Leave unrelated or nested forks independent.
        void LabelForks(DirectorNode node)
        {
            var versions = node.Choices.Versions;
            var branches = versions.Where(v => v.Fork?.Mode == ReplayForkMode.ForceBranch).ToArray();
            if (branches.Length == 0 || branches.Any(v => v.Fork!.ActiveEdges.Count != 1)) return;
            DirectorPrompt? source = null;
            Dictionary<DirectorVersion, DirectorOption> options = [];
            foreach (var branch in branches)
            {
                string id = branch.Fork!.RequiredId!;
                var keys = new[] { new DirectorFlag(DirectorFlagKind.Mail, id), new DirectorFlag(DirectorFlagKind.Answer, id) }
                    .Where(decisions.ContainsKey).ToArray();
                if (keys.Length != 1 || writers[keys[0]] == node) return;
                var question = decisions[keys[0]];
                if (source != null && !ReferenceEquals(question, source)) return;
                source = question;
                var rows = question.Options.Where(o => o.Writes.Contains(keys[0])).ToArray();
                if (rows.Length != 1) return;
                options[branch] = rows[0];
            }
            if (source == null) return;
            var rest = source.Options.Except(options.Values).ToArray();
            if (rest.Length == 1 && versions.FirstOrDefault(v => v.Fork?.Mode == ReplayForkMode.MainScript) is { } main)
                options[main] = rest[0];
            var flags = source.Options.SelectMany(o => o.Writes).Distinct()
                .Where(f => decisions.GetValueOrDefault(f) == source).ToArray();
            for (int i = 0; i < versions.Count; i++)
            {
                var v = versions[i];
                if (options.TryGetValue(v, out var row))
                    versions[i] = v with
                    {
                        Key = EventHashes.RootDefinition(v.Key, source.Signature),
                        Label = row.Text,
                        Flags = flags.ToDictionary(f => f, row.Writes.Contains)
                    };
                else if (rest.Length == 0 && v.Fork?.Mode == ReplayForkMode.MainScript)
                    versions[i] = v with { Flags = flags.ToDictionary(f => f, _ => false) };
            }
        }

        // Propagate route membership only along a mandatory, uniquely identified e <parent> chain.
        Queue<DirectorNode> queue = new(Nodes.Where(n => n.Routes.Count > 0));
        while (queue.TryDequeue(out var node))
        foreach (var child in node.Children)
        {
            if (!child.Requirements.Any(g => g.Positive && g.Any is [{ Kind: DirectorFlagKind.Seen } f] && f.Id == node.Entry.EventId))
                continue;
            int before = child.Routes.Count;
            child.Routes.UnionWith(node.Routes);
            if (child.Routes.Count > before) queue.Enqueue(child);
        }
    }

    // Show only what earlier, unambiguous presets imply. A live answer still takes priority.
    internal Dictionary<Guid, bool> PreviewRoutes(DirectorScript script)
    {
        Dictionary<Guid, bool> preview = [];
        if (script.Order != DirectorOrder.Story) return preview;
        Dictionary<DirectorFlag, bool> known = [];
        var included = script.IncludedActs();
        foreach (var act in script.Acts)
        {
            if (!included.Contains(act.Id) || Find(act.Identity) is not { } node) continue;
            var gates = node.Routes.Where(g => g.Any.All(known.ContainsKey)).ToArray();
            if (gates.Length != 0)
            {
                if (gates.Any(g => !g.Matches(f => known[f]))) { preview[act.Id] = false; continue; }
                if (gates.Length == node.Routes.Count) preview[act.Id] = true;
            }
            foreach (var prompt in node.Choices.Prompts)
            {
                var selected = act.Choices.FirstOrDefault(prompt.Valid);
                foreach (var f in prompt.Options.SelectMany(o => o.Writes).Distinct())
                    if (selected == null) known.Remove(f);
                    else known[f] = prompt.Options[selected.Option].Writes.Contains(f);
            }
        }
        return preview;
    }

    internal DirectorScript CharacterScript(string name, string character, EventIdentity? start)
    {
        var ordered = DirectorPlaylistBuilder.Order(Nodes.Where(n => n.Entry.Kind == StoryKind.Heart
            && n.Entry.Ownership.Owners.Any(o => o.Name == character)));
        int index = start == null ? 0 : ordered.FindIndex(n => n.Identity == start.Value);
        var acts = ordered.Skip(Math.Max(index, 0)).Select(n => DirectorAct.Create(n.Identity)).ToArray();
        return new(Guid.NewGuid(), name, character, acts) { Order = DirectorOrder.Story };
    }
}

internal static class DirectorPlaylistBuilder
{
    // Condense cycles before Kahn sorting. This keeps even cyclic mod stories ahead of their dependents.
    internal static List<DirectorNode> Order(IEnumerable<DirectorNode> source)
    {
        var nodes = source.ToHashSet();
        var visited = new HashSet<DirectorNode>();
        var finish = new Stack<DirectorNode>();
        foreach (var n in nodes)
        {
            var walk = new Stack<(DirectorNode Node, bool Finish)>();
            walk.Push((n, false));
            while (walk.TryPop(out var item))
            {
                if (item.Finish) { finish.Push(item.Node); continue; }
                if (!visited.Add(item.Node)) continue;
                walk.Push((item.Node, true));
                foreach (var child in item.Node.Children.Where(nodes.Contains)) walk.Push((child, false));
            }
        }
        var component = new Dictionary<DirectorNode, int>();
        var members = new List<List<DirectorNode>>();
        while (finish.TryPop(out var root))
        {
            if (component.ContainsKey(root)) continue;
            List<DirectorNode> group = [];
            Stack<DirectorNode> stack = new();
            stack.Push(root);
            while (stack.TryPop(out var node))
            {
                if (!component.TryAdd(node, members.Count)) continue;
                group.Add(node);
                foreach (var p in node.Parents.Where(nodes.Contains)) stack.Push(p);
            }
            members.Add(group);
        }
        int count = members.Count;
        var stage = members.Select(g => g.Max(n => n.Stage)).ToArray();
        var points = members.Select(g => g.Max(n => n.Points)).ToArray();
        var edges = members.Select((g, i) => g.SelectMany(n => n.Children).Where(nodes.Contains)
            .Select(n => component[n]).Where(k => k != i).Distinct().ToArray()).ToArray();
        var degree = new int[count];
        foreach (var target in edges.SelectMany(list => list)) degree[target]++;
        int Compare(DirectorNode a, DirectorNode b)
        {
            int ai = component[a], bi = component[b];
            int cmp = stage[ai].CompareTo(stage[bi]);
            if (cmp == 0) cmp = (points[ai] == 0 ? int.MaxValue : points[ai]).CompareTo(points[bi] == 0 ? int.MaxValue : points[bi]);
            long Number(string id) => long.TryParse(id, System.Globalization.NumberStyles.None,
                System.Globalization.CultureInfo.InvariantCulture, out long num) ? num : long.MaxValue;
            if (cmp == 0) cmp = Number(a.Entry.EventId).CompareTo(Number(b.Entry.EventId));
            if (cmp == 0) cmp = string.CompareOrdinal(a.Entry.EventId, b.Entry.EventId);
            return cmp != 0 ? cmp : string.CompareOrdinal(a.Entry.AssetName, b.Entry.AssetName);
        }
        var ready = new SortedSet<DirectorNode>(Comparer<DirectorNode>.Create(Compare));
        for (int i = 0; i < count; i++)
        {
            members[i].Sort(Compare);
            if (degree[i] == 0) ready.Add(members[i][0]);
        }
        List<DirectorNode> ordered = [];
        while (ready.Count > 0)
        {
            var node = ready.Min!;
            ready.Remove(node);
            int from = component[node];
            ordered.AddRange(members[from]);
            foreach (int to in edges[from])
            {
                stage[to] = Math.Max(stage[to], stage[from]);
                points[to] = Math.Max(points[to], points[from]);
                if (--degree[to] == 0) ready.Add(members[to][0]);
            }
        }
        return ordered;
    }
}
