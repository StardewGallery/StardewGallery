using System.Globalization;

namespace StardewGallery;

internal sealed class DialogueChoiceInspector
{
    internal IReadOnlyDictionary<string, int?> Friendship { get; }
    internal IReadOnlyList<ReplayForkOption> Forks { get; }
    private readonly string location;
    internal DialogueChoiceInspector(ResolvedEvent entry, Func<string, string[]> parseCommands,
        Func<string, string[]> splitArguments, Func<string, string?>? loadTranslation = null)
    {
        location = entry.LocationName;
        Forks = ReplayBranchControl.ReadForkOptions(entry, parseCommands, splitArguments);
        Dictionary<string, int?> choices = new(StringComparer.Ordinal);
        foreach (string script in entry.Fragments.Scripts.Prepend(entry.ResolvedScript).Distinct(StringComparer.Ordinal))
        foreach (string command in EventCommandEnumerator.EnumerateCommands(script, script == entry.ResolvedScript, parseCommands))
        {
            var args = splitArguments(command);
            if (args.Length < 2) continue;
            foreach (string text in ParallelBranchAnalyzer.DialogueTextsFromCommand(args, loadTranslation))
            foreach (string variant in text.Split("||", StringSplitOptions.None))
            {
                var segments = variant.Split('#');
                for (int i = 0; i < segments.Length; i++)
                {
                    string[] tokens = segments[i].TrimStart().Split(' ', StringSplitOptions.RemoveEmptyEntries);
                    if (tokens.Length < 2 || tokens[0] != "$r") continue;
                    i++; // The next segment is display text.
                    string id = tokens[1];
                    if (id == "-1") continue;
                    int? delta = tokens.Length >= 3 && int.TryParse(tokens[2], NumberStyles.Integer,
                        CultureInfo.InvariantCulture, out int points) ? points : null;
                    choices[id] = choices.TryGetValue(id, out var previous) && previous != delta ? null : delta;
                }
            }
        }
        Friendship = choices;
    }

    internal static string ForkToken(ReplayForkEdge edge) => $"f:{edge.NormalizedLocation}:{edge.RequiredId}:{edge.BranchKey}";
    private string Token(ReplayForkOption option) => option.Mode == ReplayForkMode.MainScript ? "f:main"
        : ForkToken(ReplayForkEdge.Create(option.TargetLocation ?? location, option.RequiredId!, option.TargetBranchKey!, option.IsTranslation));

    private static ReplayForkOption Original(IReadOnlyList<ReplayForkOption> options, IReadOnlySet<string>? answers, IReadOnlySet<string>? mail)
    {
        ReplayForkOption path = ReplayForkOption.MainScript;
        foreach (ReplayForkOption option in options)
        {
            if (option.Mode == ReplayForkMode.ForceBranch && option.ActiveEdges.Count == path.ActiveEdges.Count + 1
                && path.ActiveEdges.IsSubsetOf(option.ActiveEdges)
                && (answers?.Contains(option.RequiredId!) == true || mail?.Contains(option.RequiredId!) == true))
                path = option;
        }
        return path;
    }

    internal static bool IsOriginalSaveForkOption(ReplayForkOption option, IReadOnlyList<ReplayForkOption> allOptions, bool seen,
        IReadOnlySet<string>? dialogueAnswers, IReadOnlySet<string>? mailReceived)
        => seen && allOptions.Count > 0 && option == Original(allOptions, dialogueAnswers, mailReceived);

    internal (int Explored, int Total)? MeasureBranchProgress(bool unlockedForViewing, bool seen,
        IReadOnlySet<string>? dialogueAnswers, IReadOnlySet<string>? mailReceived, IReadOnlySet<string>? storedTokens)
    {
        if (!unlockedForViewing) return null;
        var all = Friendship.Keys.Select(id => "r:" + id).ToHashSet(StringComparer.Ordinal);
        var live = Friendship.Keys.Where(id => dialogueAnswers?.Contains(id) == true).Select(id => "r:" + id).ToHashSet(StringComparer.Ordinal);
        foreach (var fork in Forks)
            if (fork.Mode != ReplayForkMode.FollowSave) all.Add(Token(fork));
        if (seen && Forks.Count > 0) live.Add(Token(Original(Forks, dialogueAnswers, mailReceived)));
        return all.Count == 0 ? null : (all.Count(t => live.Contains(t) || storedTokens?.Contains(t) == true), all.Count);
    }
}
