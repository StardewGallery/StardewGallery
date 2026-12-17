namespace StardewGallery;

internal enum EncounterClue
{
    None,
    ReadyForTiming,
    AvailableToday
}

/// <summary>
/// Pure read-only two-tier "Encounter Clue" classifier for unseen stories that are not already opened If-routes.
/// Never invokes external GSQ delegates or trigger actions; any unknown condition or unmet long-term progression
/// gate yields <see cref="EncounterClue.None"/>.
/// </summary>
internal static class EncounterClueClassifier
{
    // Each bit represents one reachable game clock value from 06:00 through 26:00 inclusive.
    // Build ranges from the two endpoints so no game facts get re-evaluated for each tick.
    private readonly record struct Times(ulong Early, ulong Late)
    {
        private static readonly int[] Clock = Enumerable.Range(0, 121)
            .Select(i => (6 + i / 6) * 100 + i % 6 * 10).ToArray();
        internal static readonly Times All = First(Clock.Length);
        internal bool Empty => (Early | Late) == 0;

        public static Times operator &(Times a, Times b) => new(a.Early & b.Early, a.Late & b.Late);
        public static Times operator |(Times a, Times b) => new(a.Early | b.Early, a.Late | b.Late);
        public static Times operator ~(Times a) => new Times(~a.Early, ~a.Late) & All;

        internal static Times Range(int min, int max) => Through(max, inclusive: true) & ~Through(min, inclusive: false);

        private static Times Through(int time, bool inclusive)
        {
            int index = Array.BinarySearch(Clock, time);
            return First(index < 0 ? ~index : inclusive ? index + 1 : index);
        }

        private static Times First(int count) => count < 64
            ? new((1UL << count) - 1, 0)
            : new(ulong.MaxValue, (1UL << (count - 64)) - 1);
    }

    // Possible ignores daily gates but keeps time and progression requirements in the same branch.
    private readonly record struct Windows(Times Today, Times Possible)
    {
        internal static readonly Windows All = new(Times.All, Times.All);
        internal static readonly Windows OtherDay = new(default, Times.All);
        public static Windows operator &(Windows a, Windows b) => new(a.Today & b.Today, a.Possible & b.Possible);
        public static Windows operator |(Windows a, Windows b) => new(a.Today | b.Today, a.Possible | b.Possible);

        internal static Windows Time(int min, int max, bool negated)
        {
            Times range = Times.Range(min, max);
            if (negated) range = ~range;
            return new(range, range);
        }
    }

    internal static EncounterClue Classify(
        GalleryEvent entry,
        ConditionSet conditions,
        CurrentStateSnapshot state,
        ConditionEvaluator evaluator,
        bool parallelBranchUnlocked = false,
        bool locationAvailable = true)
    {
        if (entry.Kind == StoryKind.Internal
            || entry.IsControllerEvent
            || parallelBranchUnlocked
            || !locationAvailable
            || state.EventsSeen?.Contains(entry.EventId) == true)
            return EncounterClue.None;

        ConditionEvaluationContext context = state.ToConditionContext();
        Windows windows = Windows.All;
        foreach (ConditionExpression expression in conditions.Conditions)
        {
            if (expression is NativeQueryCondition query)
            {
                if (context.Details?.Errors?.Contains(query.RawSegment) == true
                    || !SafeGameQuery.TryParse(query.Query, out IReadOnlyList<SafeQueryClause> clauses))
                    return EncounterClue.None;
                windows &= Conjunction(clauses, query.Negated, context);
            }
            else
            {
                ConditionEvaluation evaluation = evaluator.Evaluate(expression, context);
                // Entry tiles are only known on site. Missing data elsewhere is expected.
                if (expression is TileCondition
                    && evaluation.Knowledge is ConditionKnowledge.Known or ConditionKnowledge.MissingData)
                    continue;
                if (evaluation.Knowledge != ConditionKnowledge.Known || evaluation.Truth == ConditionTruth.Unknown)
                    return EncounterClue.None;

                if (expression is TimeCondition time)
                    windows &= Windows.Time(time.Min, time.Max, time.Negated);
                else if (evaluation.Truth == ConditionTruth.False)
                {
                    if (expression is NpcVisibleCondition { CurrentLocationOnly: true })
                        continue;
                    if (expression is SeasonCondition or DayOfMonthCondition or DayOfWeekCondition or WeatherCondition
                        or FestivalDayCondition or UpcomingFestivalCondition)
                        windows &= Windows.OtherDay;
                    else
                        return EncounterClue.None;
                }
            }
            if (windows.Possible.Empty)
                return EncounterClue.None;
        }

        Times remaining = context.Time is int now ? Times.Range(now, 2600) : Times.All;
        return (windows.Today & remaining).Empty ? EncounterClue.ReadyForTiming : EncounterClue.AvailableToday;
    }

    private static Windows Conjunction(IReadOnlyList<SafeQueryClause> clauses, bool negated, ConditionEvaluationContext context)
    {
        // Push negation to the leaves. !(A && B) is !A || !B and !ANY(A, B) is !A && !B.
        Windows result = negated ? default : Windows.All;
        foreach (SafeQueryClause clause in clauses)
        {
            Windows part = Clause(clause, negated ^ clause.Negated, context);
            result = negated ? result | part : result & part;
        }
        return result;
    }

    private static Windows Clause(SafeQueryClause clause, bool negated, ConditionEvaluationContext context)
    {
        if (clause.SubQueries is { } branches)
        {
            Windows result = negated ? Windows.All : default;
            foreach (IReadOnlyList<SafeQueryClause> branch in branches)
            {
                Windows part = Conjunction(branch, negated, context);
                result = negated ? result & part : result | part;
            }
            return result;
        }
        if (clause.Name == "TIME")
            return context.Time is null ? default : Windows.Time(SafeGameQuery.ParseInt(clause.Arguments[0]),
                SafeGameQuery.OptionalMax(clause.Arguments, 1), negated);

        bool? raw = SafeGameQuery.EvaluateClause(clause, context);
        if (raw is null) return default;
        if (raw.Value != negated) return Windows.All;
        return clause.Name is "SEASON" or "LOCATION_SEASON" or "SEASON_DAY" or "DAY_OF_MONTH" or "DAY_OF_WEEK"
            or "WEATHER" or "IS_GREEN_RAIN_DAY" or "IS_FESTIVAL_DAY" or "IS_PASSIVE_FESTIVAL_TODAY" or "IS_VISITING_ISLAND"
            ? Windows.OtherDay : default;
    }
}
