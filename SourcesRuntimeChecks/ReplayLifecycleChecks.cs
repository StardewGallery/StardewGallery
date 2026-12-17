using System.Reflection;
using System.Runtime.Serialization;
using HarmonyLib;
using StardewValley;

/// <summary>Drives the built coordinator's real update loop without graphics, a save or Mod.Entry.</summary>
internal static class ReplayLifecycleChecks
{
    private static int failSafes;
    private static int exitCalls;
    private static bool exitSawProtectionActive;
    private static object? activeCoordinatorForExit;
    private static GameLocation? activeLocationForExit;

    internal static void Run(Assembly mod)
    {
        Type coordinatorType = mod.GetType("StardewGallery.ReplayCoordinator", true)!;
        Type snapshotType = mod.GetType("StardewGallery.ReplaySnapshot", true)!;
        var harmony = new Harmony("StardewGallery.ReplayLifecycleChecks");
        int assertions = 0;
        void Check(bool condition, string message)
        {
            assertions++;
            if (!condition) throw new InvalidOperationException(message);
            Console.WriteLine("PASS " + message);
        }
        try
        {
            failSafes = 0;
            exitCalls = 0;
            exitSawProtectionActive = false;
            // Backup verification and the load/title handoff have separate fixtures. Count timeout requests here.
            harmony.Patch(AccessTools.Method(coordinatorType, "FailSafe"), prefix: new HarmonyMethod(typeof(ReplayLifecycleChecks), nameof(CountFailSafe)));
            object coordinator = FormatterServices.GetUninitializedObject(coordinatorType);
            AccessTools.Field(coordinatorType, "snapshot").SetValue(coordinator, FormatterServices.GetUninitializedObject(snapshotType));
            AccessTools.Field(coordinatorType, "restoring").SetValue(coordinator, true);
            // A warp home that cannot complete while the unfocused game is paused.
            Game1.locationRequest = (LocationRequest)FormatterServices.GetUninitializedObject(typeof(LocationRequest));
            typeof(Game1).GetField("screenFade", BindingFlags.NonPublic | BindingFlags.Static)!
                .SetValue(null, new StardewValley.BellsAndWhistles.ScreenFade(() => true, () => { }));
            Game1.ticks = 1000;
            // Older builds have no game-tick gate; tolerate that so a negative control can run.
            AccessTools.Field(coordinatorType, "lastGameTick")?.SetValue(coordinator, Game1.ticks);
            MethodInfo update = AccessTools.Method(coordinatorType, "Update");
            for (int i = 0; i < 5000; i++) update.Invoke(coordinator, null);
            Check(failSafes == 0, "UpdateTicked while the game is paused never counts toward the restore timeout");
            for (int i = 0; i < 899; i++) { Game1.ticks++; update.Invoke(coordinator, null); }
            Check(failSafes == 0, "a pending restore waits for 900 advancing game ticks");
            Game1.ticks++; update.Invoke(coordinator, null);
            Check(failSafes == 1, "a genuinely stuck restore still falls back once after 900 game ticks");

            // P1 regression: restore must never finish and disarm protection while an event is still attached to a location.
            Game1.locationRequest = null;
            Game1.eventUp = false;
            var home = new GameLocation();
            var other = new GameLocation();
            var stuckEvent = (Event)FormatterServices.GetUninitializedObject(typeof(Event));
            Game1.currentLocation = home;
            home.currentEvent = stuckEvent;

            object sameLocSnapshot = Activator.CreateInstance(snapshotType, nonPublic: true)!;
            AccessTools.Property(snapshotType, "Location").SetValue(sameLocSnapshot, home);
            object sameLocCoord = FormatterServices.GetUninitializedObject(coordinatorType);
            AccessTools.Field(coordinatorType, "snapshot").SetValue(sameLocCoord, sameLocSnapshot);
            AccessTools.Field(coordinatorType, "activeReplayEvent").SetValue(sameLocCoord, stuckEvent);
            AccessTools.Field(coordinatorType, "restoring").SetValue(sameLocCoord, true);
            AccessTools.Field(coordinatorType, "restorePlayerApplied").SetValue(sameLocCoord, true);
            AccessTools.Field(coordinatorType, "lastGameTick").SetValue(sameLocCoord, Game1.ticks);
            PropertyInfo isActive = AccessTools.Property(coordinatorType, "IsActive");

            for (int i = 0; i < 20; i++) { Game1.ticks++; update.Invoke(sameLocCoord, null); }
            Check((bool)isActive.GetValue(sameLocCoord)! && ReferenceEquals(home.currentEvent, stuckEvent) && failSafes == 1,
                "restore never finishes early while replay event remains attached to the current location");
            for (int i = 0; i < 880; i++) { Game1.ticks++; update.Invoke(sameLocCoord, null); }
            Check(failSafes == 2 && (bool)isActive.GetValue(sameLocCoord)!,
                "restore escalates to FailSafe instead of disarming protection if the event stays stuck");

            // Cross-location residue: current location is clear, but replay event still hangs on another map.
            home.currentEvent = null;
            other.currentEvent = stuckEvent;
            object crossLocCoord = FormatterServices.GetUninitializedObject(coordinatorType);
            AccessTools.Field(coordinatorType, "snapshot").SetValue(crossLocCoord, sameLocSnapshot);
            AccessTools.Field(coordinatorType, "activeReplayEvent").SetValue(crossLocCoord, stuckEvent);
            AccessTools.Field(coordinatorType, "replayEventLocation").SetValue(crossLocCoord, other);
            AccessTools.Field(coordinatorType, "restoring").SetValue(crossLocCoord, true);
            AccessTools.Field(coordinatorType, "restorePlayerApplied").SetValue(crossLocCoord, true);
            AccessTools.Field(coordinatorType, "lastGameTick").SetValue(crossLocCoord, Game1.ticks);
            for (int i = 0; i < 20; i++) { Game1.ticks++; update.Invoke(crossLocCoord, null); }
            Check((bool)isActive.GetValue(crossLocCoord)!,
                "restore never finishes while replay event remains attached to another location");

            // Entering Restore() proactively exits an attached current replay event while protection is active
            // and detaches any stale reference on non-current maps.
            harmony.Patch(AccessTools.Method(typeof(Event), nameof(Event.exitEvent)),
                prefix: new HarmonyMethod(typeof(ReplayLifecycleChecks), nameof(FakeExitEvent)));
            home.currentEvent = stuckEvent;
            other.currentEvent = stuckEvent;
            Game1.eventUp = true;
            object abortCoord = FormatterServices.GetUninitializedObject(coordinatorType);
            foreach (FieldInfo field in coordinatorType.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance))
                if (field.FieldType == typeof(Func<bool>))
                    field.SetValue(abortCoord, (Func<bool>)(() => false));
            AccessTools.Field(coordinatorType, "snapshot").SetValue(abortCoord, sameLocSnapshot);
            AccessTools.Field(coordinatorType, "activeReplayEvent").SetValue(abortCoord, stuckEvent);
            AccessTools.Field(coordinatorType, "replayEventLocation").SetValue(abortCoord, other);
            AccessTools.Field(coordinatorType, "observed").SetValue(abortCoord, true);
            activeCoordinatorForExit = abortCoord;
            activeLocationForExit = home;
            AccessTools.Method(coordinatorType, "Restore").Invoke(abortCoord, [null]);
            Check(exitCalls == 1 && exitSawProtectionActive && home.currentEvent is null && other.currentEvent is null
                && !Game1.eventUp && (bool)isActive.GetValue(abortCoord)!,
                "Restore exits attached replay event under active protection and detaches other-map residue");

            Console.WriteLine($"Replay lifecycle checks passed ({assertions} assertions).");
        }
        finally
        {
            harmony.UnpatchAll(harmony.Id);
            activeCoordinatorForExit = null;
            activeLocationForExit = null;
            Game1.currentLocation = null;
            Game1.eventUp = false;
            Game1.locationRequest = null;
        }
    }

    private static bool CountFailSafe(Exception __0)
    {
        failSafes++;
        Console.WriteLine("FailSafe requested: " + __0.GetType().Name + ": " + __0.Message);
        if (__0 is not TimeoutException)
            Console.WriteLine(__0.StackTrace);
        return false;
    }

    private static bool FakeExitEvent()
    {
        exitCalls++;
        if (activeCoordinatorForExit is not null)
            exitSawProtectionActive = (bool)AccessTools.Property(activeCoordinatorForExit.GetType(), "IsActive").GetValue(activeCoordinatorForExit)!;
        if (activeLocationForExit is not null)
            activeLocationForExit.currentEvent = null;
        Game1.eventUp = false;
        return false;
    }
}
