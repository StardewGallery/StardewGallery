using System.Reflection;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;

namespace StardewGallery;

internal static class ReplaySpeedPatches
{
    private static ReplayCoordinator replay = null!;
    [ThreadStatic]
    private static int eventUpdateDepth;

    internal static void Apply(IModHelper helper, ReplayCoordinator coordinator)
    {
        replay = coordinator;
        Harmony harmony = new(helper.ModRegistry.ModID + ".ReplaySpeed");
        try
        {
            Install(harmony);
        }
        catch
        {
            harmony.UnpatchAll(harmony.Id);
            throw;
        }
    }

    internal static void Unpatch(string modId)
    {
        Harmony harmony = new(modId + ".ReplaySpeed");
        harmony.UnpatchAll(harmony.Id);
    }

    private static void Install(Harmony harmony)
    {
        MethodInfo eventUpdate = AccessTools.Method(typeof(Event), nameof(Event.Update));
        MethodInfo dialogueUpdate = AccessTools.Method(typeof(DialogueBox), nameof(DialogueBox.update));
        MethodInfo drawMenu = AccessTools.Method(typeof(Game1), nameof(Game1.DrawMenu), [typeof(GameTime), typeof(RenderTarget2D)])
            ?? throw new MissingMethodException(nameof(Game1), nameof(Game1.DrawMenu));
        MethodInfo dialogueGetPortraitIndex = AccessTools.Method(typeof(Dialogue), nameof(Dialogue.getPortraitIndex), Type.EmptyTypes)
            ?? throw new MissingMethodException(nameof(Dialogue), nameof(Dialogue.getPortraitIndex));
        MethodInfo dialogueLeftClick = AccessTools.Method(typeof(DialogueBox), nameof(DialogueBox.receiveLeftClick), [typeof(int), typeof(int), typeof(bool)])
            ?? throw new MissingMethodException(nameof(DialogueBox), nameof(DialogueBox.receiveLeftClick));
        MethodInfo dialogueRightClick = AccessTools.Method(typeof(DialogueBox), nameof(DialogueBox.receiveRightClick), [typeof(int), typeof(int), typeof(bool)])
            ?? throw new MissingMethodException(nameof(DialogueBox), nameof(DialogueBox.receiveRightClick));
        MethodInfo dialogueKeyPress = AccessTools.Method(typeof(DialogueBox), nameof(DialogueBox.receiveKeyPress), [typeof(Keys)])
            ?? throw new MissingMethodException(nameof(DialogueBox), nameof(DialogueBox.receiveKeyPress));
        MethodInfo eventDrawAfterMap = AccessTools.Method(typeof(Event), nameof(Event.drawAfterMap), [typeof(SpriteBatch)])
            ?? throw new MissingMethodException(nameof(Event), nameof(Event.drawAfterMap));

        harmony.Patch(eventUpdate,
            prefix: new HarmonyMethod(typeof(ReplaySpeedPatches), nameof(BeforeEventUpdate)),
            finalizer: new HarmonyMethod(typeof(ReplaySpeedPatches), nameof(AfterEventUpdate)));
        harmony.Patch(dialogueUpdate,
            prefix: new HarmonyMethod(typeof(ReplaySpeedPatches), nameof(BeforeDialogueUpdate)) { priority = Priority.First },
            finalizer: new HarmonyMethod(typeof(ReplaySpeedPatches), nameof(AfterDialogueUpdate)));
        // A replacing prefix on DialogueBox.draw disables Unboxed globally, even when it
        // returns true. Keep the entire native/third-party draw chain intact.
        harmony.Patch(drawMenu,
            prefix: new HarmonyMethod(typeof(ReplaySpeedPatches), nameof(BeforeMenuDraw)) { priority = Priority.First },
            finalizer: new HarmonyMethod(typeof(ReplaySpeedPatches), nameof(AfterMenuDraw)));
        harmony.Patch(dialogueGetPortraitIndex,
            postfix: new HarmonyMethod(typeof(ReplaySpeedPatches), nameof(AfterDialogueGetPortraitIndex)));
        HarmonyMethod dialogueInputPrefix = new(typeof(ReplaySpeedPatches), nameof(BeforeDialogueInput));
        harmony.Patch(dialogueLeftClick, prefix: dialogueInputPrefix);
        harmony.Patch(dialogueRightClick, prefix: dialogueInputPrefix);
        harmony.Patch(dialogueKeyPress, prefix: dialogueInputPrefix);
        harmony.Patch(eventDrawAfterMap,
            prefix: new HarmonyMethod(typeof(ReplaySpeedPatches), nameof(BeforeEventDrawAfterMap)),
            finalizer: new HarmonyMethod(typeof(ReplaySpeedPatches), nameof(AfterEventDrawAfterMap)));
        harmony.Patch(AccessTools.Method(typeof(Event), nameof(Event.receiveMouseClick), [typeof(int), typeof(int)]),
            prefix: new HarmonyMethod(typeof(ReplaySpeedPatches), nameof(BeforeEventDrawAfterMap)),
            finalizer: new HarmonyMethod(typeof(ReplaySpeedPatches), nameof(AfterEventDrawAfterMap)));
        string owner = harmony.Id;
        if (Harmony.GetPatchInfo(eventUpdate)?.Prefixes.Any(patch => patch.owner == owner) != true
            || Harmony.GetPatchInfo(eventUpdate)?.Finalizers.Any(patch => patch.owner == owner) != true
            || Harmony.GetPatchInfo(dialogueUpdate)?.Prefixes.Any(patch => patch.owner == owner) != true
            || Harmony.GetPatchInfo(dialogueUpdate)?.Finalizers.Any(patch => patch.owner == owner) != true
            || Harmony.GetPatchInfo(drawMenu)?.Prefixes.Any(patch => patch.owner == owner) != true
            || Harmony.GetPatchInfo(drawMenu)?.Finalizers.Any(patch => patch.owner == owner) != true
            || Harmony.GetPatchInfo(dialogueGetPortraitIndex)?.Postfixes.Any(patch => patch.owner == owner) != true
            || Harmony.GetPatchInfo(dialogueLeftClick)?.Prefixes.Any(patch => patch.owner == owner) != true
            || Harmony.GetPatchInfo(dialogueRightClick)?.Prefixes.Any(patch => patch.owner == owner) != true
            || Harmony.GetPatchInfo(dialogueKeyPress)?.Prefixes.Any(patch => patch.owner == owner) != true
            || Harmony.GetPatchInfo(eventDrawAfterMap)?.Prefixes.Any(patch => patch.owner == owner) != true)
            throw new InvalidOperationException("回放倍速、定格与对话 Harmony 补丁验证失败。");
    }

    internal static bool IsChoice(DialogueBox dialogue)
    {
        if (dialogue.isQuestion || dialogue.questionFinishPauseTimer > 0) return true;
        if (dialogue.responses is not { Length: > 0 } rows) return false;
        // checkDialogue clears isQuestion but leaves the preceding NPC responses on
        // the reply page. Keep treating unknown/custom response menus as interactive.
        return rows[0] is not NPCDialogueResponse || dialogue.characterDialogue is not { } spoken
            || spoken.isCurrentDialogueAQuestion();
    }

    private static bool BeforeEventUpdate(Event __instance, ref GameTime time, out bool __state)
    {
        if (replay.IsScenePaused && replay.OwnsEvent(__instance))
        {
            __state = false;
            return false;
        }
        // Native commands such as jump and showFrame synchronously call Update again
        // with this already-scaled time. Only the outer call applies the multiplier.
        __state = true;
        if (eventUpdateDepth++ == 0)
            Scale(ref time, replay.EffectiveSpeedMultiplier);
        return true;
    }

    private static void AfterEventUpdate(ref bool __state)
    {
        // A finalizer also runs when a command/patch throws. A skipped prefix has no
        // matching entry, so it must not release another call's depth.
        if (__state)
        {
            __state = false;
            eventUpdateDepth--;
        }
    }

    private static bool BeforeDialogueUpdate(DialogueBox __instance, ref GameTime time, out ReplayPortraits.Override __state)
    {
        __state = default;
        if (replay.ShouldFreezeDialogue)
            return false;
        if (!IsChoice(__instance))
            Scale(ref time, replay.EffectiveSpeedMultiplier);
        if (replay.PlayingEvent != null && ReferenceEquals(__instance, Game1.activeClickableMenu) && replay.UseVanillaPortraits())
            __state = replay.Portraits.Apply(__instance);
        return true;
    }

    private static void AfterDialogueUpdate(ReplayPortraits.Override __state) => __state.Restore();

    private readonly record struct MenuDrawState(
        ReplayPortraits.Override Portrait, DialogueBox? Box, Response[]? Rows, int Previous, int Highlight);

    private static bool BeforeMenuDraw(out MenuDrawState __state)
    {
        __state = default;
        if (replay.PlayingEvent == null || Game1.activeClickableMenu is not DialogueBox box || box.GetChildMenu() != null)
            return true;
        if (replay.ShouldHideSceneUi)
            return false;

        int highlight = replay.DirectorHighlight(box);
        var portrait = replay.UseVanillaPortraits() ? replay.Portraits.Apply(box) : default;
        __state = new(portrait, box, box.responses, box.selectedResponse, highlight);
        if (highlight >= 0) box.selectedResponse = highlight;
        return true;
    }

    private static void AfterMenuDraw(MenuDrawState __state)
    {
        __state.Portrait.Restore();
        if (__state.Highlight >= 0 && __state.Box is { } box && ReferenceEquals(box.responses, __state.Rows)
            && box.selectedResponse == __state.Highlight)
            box.selectedResponse = __state.Previous;
    }

    private static void AfterDialogueGetPortraitIndex(Dialogue __instance, ref int __result)
    {
        if (replay.IsActive && __instance.overridePortrait is not null)
            __result = replay.Portraits.ClampFrame(__instance, __result);
    }

    private static bool BeforeDialogueInput() => !replay.ShouldHideSceneUi;

    private static void BeforeEventDrawAfterMap(Event __instance, out bool? __state)
    {
        __state = (replay.ShouldHideSceneUi || replay.CinemaEnabled) && replay.OwnsEvent(__instance)
            ? __instance.skippable : null;
        if (__state.HasValue)
            __instance.skippable = false;
    }

    private static void AfterEventDrawAfterMap(Event __instance, bool? __state)
    {
        if (__state.HasValue)
            __instance.skippable = __state.Value;
    }

    private static void Scale(ref GameTime time, int multiplier)
    {
        if (multiplier > 1)
            time = new GameTime(time.TotalGameTime, TimeSpan.FromTicks(time.ElapsedGameTime.Ticks * multiplier), time.IsRunningSlowly);
    }
}
