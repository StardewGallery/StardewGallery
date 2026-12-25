using System.Globalization;

namespace StardewGallery;

internal enum DirectorFlagKind { Answer, Mail, Topic, Seen }
internal readonly record struct DirectorFlag(DirectorFlagKind Kind, string Id);
internal enum DirectorQuestion { Inline, Question, Quick }
internal enum DirectorImpact { Ordinary, Local, Later }

internal sealed record DirectorOption(string Text, string? AnswerId, string? Tag, int? Friendship,
    IReadOnlySet<DirectorFlag> Writes, bool Forks = false);

internal sealed record DirectorPrompt(string Key, string Signature, string Path, string Command,
    DirectorQuestion Kind, string QuestionKey, string Text, DirectorOption[] Options, bool Branching)
{
    internal DirectorImpact Impact { get; set; } = Branching ? DirectorImpact.Local : DirectorImpact.Ordinary;
    internal DirectorSelection Select(int option) => new(Key, Signature, option);
    internal bool Valid(DirectorSelection choice) => choice.Prompt == Key && choice.Signature == Signature
        && (uint)choice.Option < Options.Length;

    internal DirectorSelection? Preset(DirectorAct act)
    {
        var choice = act.Choices.FirstOrDefault(c => c.Prompt == Key);
        return choice != null && Valid(choice) && act.Choices.Count(c => c.Prompt == Key) == 1 ? choice : null;
    }

    internal int Original(IReadOnlySet<string> answers, IReadOnlySet<string> mail)
    {
        int result = -1;
        for (int i = 0; i < Options.Length; i++)
        {
            if (!Options[i].Writes.Any(f => f.Kind == DirectorFlagKind.Answer ? answers.Contains(f.Id)
                    : f.Kind == DirectorFlagKind.Mail && mail.Contains(f.Id))) continue;
            if (result != -1) return -1; // The save may only identify an equivalence class, not the selected row.
            result = i;
        }
        return result;
    }
}

internal sealed record DirectorVersion(string Key, string Label, ReplayForkOption? Fork,
    IReadOnlyDictionary<DirectorFlag, bool> Flags)
{
    internal string? RouteLabelKey => Flags.GetValueOrDefault(new(DirectorFlagKind.Mail, "LeahInternet")) ? "director.art-web"
        : Flags.GetValueOrDefault(new(DirectorFlagKind.Mail, "LeahArtShowSuggestion")) ? "director.art-show" : null;
}

/// <summary>Inspects the effective script and its referenced fragments. Does not invoke event commands or GSQ resolvers.</summary>
internal sealed class DirectorChoiceGraph
{
    internal List<DirectorPrompt> Prompts { get; } = [];
    internal HashSet<DirectorFlag> Writes { get; } = [];
    // A delivered or scheduled letter is useful for ordering, never evidence of receipt.
    internal HashSet<DirectorFlag> DeferredMail { get; } = [];
    internal HashSet<DirectorFlag> Removals { get; } = [];
    internal HashSet<string> Reads { get; } = new(StringComparer.Ordinal);
    internal List<DirectorVersion> Versions { get; } = [];
    internal HashSet<string> Commands { get; } = new(StringComparer.OrdinalIgnoreCase);
    internal HashSet<string> Locations { get; } = new(StringComparer.OrdinalIgnoreCase);
    internal bool Incomplete { get; private set; }
    internal string Fingerprint { get; }
    internal DirectorVersion? Version(string? key) => key is null ? null : Versions.FirstOrDefault(v => v.Key == key);

    internal bool VersionMismatch(DirectorAct act) => act.VersionKey != null && Version(act.VersionKey) == null;
    internal DirectorSelection? Preset(DirectorAct act, DirectorPrompt prompt) => VersionMismatch(act) ? null : prompt.Preset(act);
    internal int ValidPresetCount(DirectorAct act) => VersionMismatch(act) ? 0 : Prompts.Count(p => p.Preset(act) != null);
    internal bool HasInvalid(DirectorAct act) => VersionMismatch(act) || act.Choices.Length != ValidPresetCount(act);

    // Preserve quoted slashes and escapes without expanding third-party text tokens.
    internal static string[] Split(string raw) => GameQuerySplit.SplitQuoteAware(raw, '/',
        StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries, keepQuotesAndEscapes: true);

    internal DirectorChoiceGraph(ResolvedEvent entry, Func<string, string?>? translate = null)
    {
        var fragments = entry.Fragments;
        Incomplete = fragments.MissingKeys.Count != 0;
        Locations.Add(entry.LocationName);
        Fingerprint = EventHashes.RootScript(string.Join('\u001f', fragments.Scripts.Prepend(entry.ResolvedScript)
            .Prepend(entry.RawEventKey)));
        Scan(Split(entry.ResolvedScript).Skip(3).ToArray(), "root", entry.LocationName, 0);
        if (fragments.ResolvedTargets is { } targets)
        {
            foreach ((var target, string script) in targets)
                Scan(Split(script), $"{target.IsTranslation}/{target.NormalizedLocation}/{target.Key}",
                    target.NormalizedLocation.Length == 0 ? entry.LocationName : target.NormalizedLocation, 0);
        }
        else if (fragments.ScriptsByKey is { } scripts)
        {
            foreach ((string key, string script) in scripts) Scan(Split(script), key, entry.LocationName, 0);
        }
        else
        {
            int index = 0;
            foreach (string script in fragments.Scripts) Scan(Split(script), $"part{index++}", entry.LocationName, 0);
        }
        foreach (ReplayForkOption fork in ReplayBranchControl.ReadForkOptions(entry, Split, GameQuerySplit.Arguments))
        {
            if (fork.Mode == ReplayForkMode.FollowSave) continue;
            string path = string.Join('\n', fork.ActiveEdges.Select(e =>
                $"{e.NormalizedLocation}\t{e.RequiredId}\t{e.BranchKey}\t{e.IsTranslation}").OrderBy(e => e, StringComparer.Ordinal));
            Versions.Add(new(EventHashes.RootDefinition(Fingerprint, $"{fork.Mode}/{path}/{fork.TargetBranchKey}"),
                fork.TargetBranchKey ?? "", fork, new Dictionary<DirectorFlag, bool>()));
        }

        void Scan(string[] commands, string path, string location, int depth)
        {
            if (depth > 12) { Incomplete = true; return; }
            for (int index = 0; index < commands.Length; index++)
            {
                string raw = commands[index];
                string[] args = GameQuerySplit.Arguments(raw);
                if (args.Length == 0) continue;
                string op = args[0].ToLowerInvariant();
                Commands.Add(args[0]);
                if (args.Length < 2) continue;
                if (op == "changelocation") Locations.Add(location = args[1]);
                if (op == "fork" && args.Length >= 3) Reads.Add(args[1]);
                if ((op == "cutscene" && args[1] == "bandFork") || (op == "playmusic" && args[1] == "samBand"))
                    Reads.UnionWith(["76", "77", "78", "79"]);
                if (Write(args) is { } effect) Writes.Add(effect);
                if (op is "mail" or "mailtoday") DeferredMail.Add(new(DirectorFlagKind.Mail, args[1]));
                if (op is "addmailreceived" or "questionanswered" && args.Length >= 3
                    && args[2].Equals("false", StringComparison.OrdinalIgnoreCase) && args[1] != "-1")
                    Removals.Add(new(op == "questionanswered" ? DirectorFlagKind.Answer : DirectorFlagKind.Mail, args[1]));
                string address = $"{path}/{index}";
                int ordinal = 0;
                void Add(DirectorQuestion kind, string promptKey, string text, DirectorOption[] options, bool branching)
                {
                    if (options.Length == 0) { Incomplete = true; return; }
                    string key = EventHashes.RootScript($"{address}/{ordinal++}/{kind}/{promptKey}");
                    string signature = EventHashes.RootDefinition(Fingerprint, $"{key}/{raw}/{text}/" + string.Join('\n',
                        options.Select(o => $"{o.Tag}/{o.AnswerId}/{o.Text}/{o.Forks}")));
                    Prompts.Add(new(key, signature, path, raw, kind, promptKey, text, options, branching));
                }

                if (op == "quickquestion")
                {
                    string[] parts = raw[(raw.IndexOf(' ') + 1)..].Split("(break)", StringSplitOptions.None);
                    string[] texts = parts[0].Trim().Trim('"').Split('#', StringSplitOptions.TrimEntries);
                    List<DirectorOption> options = [];
                    for (int j = 1; j < texts.Length; j++)
                    {
                        // Empty branches must retain their option number.
                        string[] branch = j < parts.Length ? parts[j].Split('\\', StringSplitOptions.RemoveEmptyEntries) : [];
                        options.Add(new(texts[j], null, null, null, DirectWrites(branch), branch.Length != 0));
                        Scan(branch, $"{address}/quick/{j}", location, depth + 1);
                    }
                    Add(DirectorQuestion.Quick, "quickQuestion", texts[0], options.ToArray(), true);
                    continue;
                }
                if (op == "question" && args.Length >= 3)
                {
                    // Native Question consumes exactly args[2], without loading a translation asset.
                    string[] texts = args[2].Split('#', StringSplitOptions.TrimEntries);
                    int jump = -1;
                    if (args[1].StartsWith("fork", StringComparison.OrdinalIgnoreCase)
                        && int.TryParse(args[1].AsSpan(4), out int branchIndex)) jump = branchIndex;
                    var effects = ForkEffects(commands, index, location);
                    var options = texts.Skip(1).Select((label, n) => new DirectorOption(label, null, null, null,
                        jump < 0 ? new HashSet<DirectorFlag>() : n == jump ? effects.Branch : effects.Main, n == jump)).ToArray();
                    Add(DirectorQuestion.Question, args[1], texts[0], options, true);
                    continue;
                }
                foreach (string text in ParallelBranchAnalyzer.DialogueTextsFromCommand(args, translate))
                foreach (string variant in text.Split("||", StringSplitOptions.RemoveEmptyEntries))
                {
                    string[] tokens = variant.Split('#');
                    for (int j = 0; j < tokens.Length; j++)
                    {
                        string[] header = GameQuerySplit.Arguments(tokens[j].Trim());
                        if (header.Length < 2) continue;
                        if (header[0] == "$p") Reads.Add(header[1]);
                        if (header[0] != "$q" || j + 1 >= tokens.Length) continue;
                        string question = tokens[++j];
                        List<DirectorOption> options = [];
                        while (j + 2 < tokens.Length && tokens[j + 1].TrimStart().StartsWith("$r ", StringComparison.Ordinal))
                        {
                            string[] r = GameQuerySplit.Arguments(tokens[++j].Trim());
                            string label = tokens[++j];
                            if (r.Length < 2) { Incomplete = true; break; }
                            string? id = r[1] == "-1" ? null : r[1];
                            string? tag = r.ElementAtOrDefault(3);
                            int? points = int.TryParse(r.ElementAtOrDefault(2), NumberStyles.Integer, CultureInfo.InvariantCulture, out int delta)
                                ? delta : null;
                            bool fork = false;
                            if (tag != null && (op is "speak" or "splitspeak") && translate != null
                                && !args[1].Contains("..") && args[1].IndexOfAny(['/', '\\', ':']) < 0)
                            {
                                string? response = translate($"Characters/Dialogue/{args[1]}:{tag}");
                                fork = response?.Contains("%fork", StringComparison.OrdinalIgnoreCase) == true;
                            }
                            HashSet<DirectorFlag> writes = [];
                            if (id != null) writes.Add(new(DirectorFlagKind.Answer, id));
                            options.Add(new(label, id, tag, points, writes, fork));
                        }
                        if (options.Any(o => o.Forks))
                        {
                            var effects = ForkEffects(commands, index, location);
                            options = options.Select(o => o with { Writes = o.Writes.Concat(o.Forks ? effects.Branch : effects.Main).ToHashSet() }).ToList();
                        }
                        Add(DirectorQuestion.Inline, header[1], question, options.ToArray(), options.Any(o => o.Forks));
                    }
                }
            }
        }

        (HashSet<DirectorFlag> Main, HashSet<DirectorFlag> Branch) ForkEffects(string[] commands, int question, string location)
        {
            for (int i = question + 1; i < commands.Length; i++)
            {
                string[] args = GameQuerySplit.Arguments(commands[i]);
                if (args.Length == 0) continue;
                if (args[0].Equals("changeLocation", StringComparison.OrdinalIgnoreCase) && args.Length > 1) location = args[1];
                if (args[0].Equals("fork", StringComparison.OrdinalIgnoreCase) && args.Length == 2)
                {
                    string? sub = fragments.ResolvedTargets?.GetValueOrDefault(EventFragmentTarget.Create(location, args[1], false))
                        ?? (fragments.ResolvedTargets is null ? fragments.ScriptsByKey?.GetValueOrDefault(args[1]) : null);
                    return (DirectWrites(commands.Skip(i + 1)), sub == null ? [] : DirectWrites(Split(sub)));
                }
                if (IsBoundary(args)) break;
            }
            return ([], []);
        }
    }

    private static DirectorFlag? Write(string[] args) => args.Length < 2 ? null : args[0].ToLowerInvariant() switch
    {
        "addmailreceived" when args.Length == 2 || args[2].Equals("true", StringComparison.OrdinalIgnoreCase)
            => new(DirectorFlagKind.Mail, args[1]),
        "addconversationtopic" => new(DirectorFlagKind.Topic, args[1]),
        "questionanswered" when args[1] != "-1" && (args.Length == 2 || args[2].Equals("true", StringComparison.OrdinalIgnoreCase)) => new(DirectorFlagKind.Answer, args[1]),
        _ => null // Deferred mail, trigger actions and suppressed commands are not immediate grants.
    };

    private static bool IsBoundary(string[] args) => args[0].ToLowerInvariant() is "question" or "quickquestion"
        or "fork" or "choose" or "switchevent" or "end" || args.Any(a => a.Contains("$q ", StringComparison.Ordinal));

    private static HashSet<DirectorFlag> DirectWrites(IEnumerable<string> commands)
    {
        HashSet<DirectorFlag> flags = [];
        foreach (string command in commands)
        {
            string[] args = GameQuerySplit.Arguments(command);
            if (args.Length == 0) continue;
            if (IsBoundary(args)) break;
            if (Write(args) is { } flag) flags.Add(flag);
        }
        return flags;
    }
}

internal sealed record DirectorResponse(string Text, string Tag, string? Id, int? Friendship);

internal static class DirectorMatcher
{
    internal static DirectorPrompt? Resolve(IEnumerable<DirectorPrompt> prompts, string? command, string? questionKey,
        string title, IReadOnlyList<DirectorResponse> responses, string? player = null, bool male = true)
    {
        if (string.IsNullOrWhiteSpace(command) || responses.Count == 0) return null;
        static string Text(string value) => string.Concat(value.Where(c => !char.IsWhiteSpace(c)));
        bool SameLine(string source, string actual) =>
            Text(source) == Text(actual) || Text(StoryQuoteExtractor.CleanSpokenLine(source, player, male)) == Text(actual)
            || (source.Contains('@') && Text(StoryQuoteExtractor.CleanSpokenLine(source, "@", male)) == Text(actual));
        DirectorPrompt? found = null;
        foreach (var prompt in prompts)
        {
            if (prompt.Command != command || responses.Count != prompt.Options.Length
                || (prompt.Kind == DirectorQuestion.Inline ? questionKey != null : questionKey != prompt.QuestionKey))
                continue;
            if (!string.IsNullOrWhiteSpace(prompt.Text) && Text(prompt.Text) != Text(title)
                && (prompt.Kind != DirectorQuestion.Inline || !SameLine(prompt.Text, title)))
                continue;
            bool matches = true;
            for (int i = 0; i < responses.Count; i++)
            {
                var observed = responses[i];
                var option = prompt.Options[i];
                if (Text(observed.Text) != Text(option.Text) && (prompt.Kind != DirectorQuestion.Inline || !SameLine(option.Text, observed.Text))
                    || (prompt.Kind == DirectorQuestion.Inline
                        ? observed.Tag != option.Tag || observed.Id != (option.AnswerId ?? "-1") || observed.Friendship != option.Friendship
                        : observed.Tag != i.ToString(CultureInfo.InvariantCulture) || observed.Id != null))
                {
                    matches = false;
                    break;
                }
            }
            if (!matches) continue;
            if (found != null) return null;
            found = prompt;
        }
        return found;
    }
}
