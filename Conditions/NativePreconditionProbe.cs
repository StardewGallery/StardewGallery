namespace StardewGallery;

internal enum NativePreconditionProbeStatus
{
    Matched,
    NotMatched,
    NotSafelyEvaluated,
    Error
}

internal sealed record NativePreconditionProbeResult(NativePreconditionProbeStatus Status, string? Detail = null);

internal sealed class NativePreconditionProbe(Func<string, string[]> splitPreconditions, Func<string, string[]> splitArguments)
{
    private readonly ConditionParser parser = new(splitPreconditions, splitArguments);
    private readonly ConditionEvaluator evaluator = new(checkNativeQuery: null);

    /// <summary>
    /// Evaluates event preconditions purely read-only without calling <c>GameLocation.checkEventPrecondition</c>
    /// or <c>Event.CheckPrecondition</c>, so third-party delegates overriding built-in keys or patching native
    /// precondition dispatch can never run while browsing the gallery.
    /// </summary>
    internal NativePreconditionProbeResult Evaluate(string rawKey, Func<ConditionSet, ConditionEvaluationContext> contextFor)
    {
        try
        {
            ConditionSet parsed = parser.ParseRawKey(rawKey);
            if (parsed.Conditions.Count == 0)
                return new(NativePreconditionProbeStatus.Matched);

            ConditionExpression? malformed = parsed.Conditions.FirstOrDefault(condition =>
                condition is OpaqueCondition { Kind: OpaqueConditionKind.MalformedSyntax });
            if (malformed is not null)
                return new(NativePreconditionProbeStatus.NotSafelyEvaluated, malformed.RawSegment);

            ConditionEvaluationContext context = contextFor(parsed);
            string? unknownDetail = null;
            foreach (ConditionExpression condition in parsed.Conditions)
            {
                ConditionEvaluation evaluation = evaluator.Evaluate(condition, context);
                if (evaluation.Knowledge == ConditionKnowledge.Error)
                    return new(NativePreconditionProbeStatus.Error, condition.RawSegment);
                if (evaluation.Truth == ConditionTruth.False)
                    return new(NativePreconditionProbeStatus.NotMatched);
                if (evaluation.Truth == ConditionTruth.Unknown && unknownDetail is null)
                    unknownDetail = condition.RawSegment;
            }
            return unknownDetail is not null
                ? new(NativePreconditionProbeStatus.NotSafelyEvaluated, unknownDetail)
                : new(NativePreconditionProbeStatus.Matched);
        }
        catch (Exception error)
        {
            return new(NativePreconditionProbeStatus.Error, error.Message);
        }
    }
}
