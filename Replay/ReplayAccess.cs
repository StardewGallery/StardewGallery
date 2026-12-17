namespace StardewGallery;

internal sealed record ReplayAccess(bool Allowed, string? ReasonKey = null);

internal static class ReplayAccessPolicy
{
    internal static bool IsUnlockedForViewing(StoryKind kind, bool seen, bool unlockAll, bool parallelBranchUnlocked = false)
        => kind != StoryKind.Internal && (seen || unlockAll || kind == StoryKind.Heart && parallelBranchUnlocked);

    // A director request must never infer entitlement from temporary answers, watched events or If routes.
    internal static ReplayAccess DirectorEntry(bool unlockAll, bool multiplayer)
        => multiplayer ? new(false, "replay.multiplayer")
            : !unlockAll ? new(false, "director.locked") : new(true);

    internal static ReplayAccess DirectorAct(StoryKind kind, bool unlockAll, bool protectionReady, bool multiplayer,
        bool busy, bool saveFileReady, bool festivalLocation, bool isWedding, bool isControllerEvent, bool inMine)
    {
        ReplayAccess access = DirectorEntry(unlockAll, multiplayer);
        return !access.Allowed ? access : Evaluate(kind, false, unlockAll, true, protectionReady, multiplayer, busy,
            saveFileReady, festivalLocation, isWedding: isWedding, isControllerEvent: isControllerEvent, inMine: inMine);
    }

    internal static ReplayAccess EvaluateWedding() => new(false, "replay.wedding-unavailable");

    internal static ReplayAccess Evaluate(StoryKind kind, bool seen, bool unlockAll, bool ordinaryEnabled,
        bool protectionReady = true, bool multiplayer = false, bool active = false,
        bool saveFileReady = true, bool festivalLocation = false, bool parallelBranchUnlocked = false,
        bool isWedding = false, bool isControllerEvent = false, bool inMine = false)
    {
        if (isWedding) return new(false, "replay.wedding-unavailable");
        if (kind == StoryKind.Internal) return new(false, "replay.internal");
        if (isControllerEvent) return new(false, "replay.controller-unavailable");
        if (!protectionReady) return new(false, "replay.protection-failed");
        if (multiplayer) return new(false, "replay.multiplayer");
        if (active) return new(false, "replay.already-running");
        if (inMine) return new(false, "replay.leave-mine");
        if (kind == StoryKind.Ordinary && !ordinaryEnabled) return new(false, "replay.ordinary-disabled");
        if (!IsUnlockedForViewing(kind, seen, unlockAll, parallelBranchUnlocked)) return new(false, "event.locked");
        // A brand-new save has no folder to back up until the first night's save.
        if (!saveFileReady) return new(false, "replay.no-save-file");
        // Entering today's festival venue would start, block or end the real festival.
        if (festivalLocation) return new(false, "replay.festival-location");
        return new(true);
    }
}
