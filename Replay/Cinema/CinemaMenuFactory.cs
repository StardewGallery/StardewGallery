using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;

namespace StardewGallery;

/// <summary>Only change the constructor at the game's seven dialogue entry points.
/// Leave the game's menu lifecycle, normal gameplay and every DialogueBox.draw patch intact.</summary>
internal static class CinemaMenuFactory
{
    private static CinemaPresentation? presentation;
    private static IMonitor? log;
    internal static readonly (string Name, Type[] Args)[] Sites =
    [
        ("drawDialogue", [typeof(NPC)]),
        ("DrawDialogue", [typeof(Dialogue)]),
        ("multipleDialogues", [typeof(string[])]),
        ("drawObjectDialogue", [typeof(string)]),
        ("drawObjectDialogue", [typeof(List<string>)]),
        ("drawObjectQuestionDialogue", [typeof(string), typeof(Response[])]),
        ("drawObjectQuestionDialogue", [typeof(string), typeof(Response[]), typeof(int)])
    ];

    internal static void Install(string mod, CinemaPresentation service, IMonitor monitor)
    {
        presentation = service;
        log = monitor;
        var harmony = new Harmony(mod + ".Cinema");
        foreach (var site in Sites)
        {
            try
            {
                var target = AccessTools.DeclaredMethod(typeof(Game1), site.Name, site.Args)
                    ?? throw new MissingMethodException(site.Name);
                harmony.Patch(target, transpiler: new HarmonyMethod(typeof(CinemaMenuFactory), nameof(UseFactory)));
            }
            catch (Exception ex)
            {
                monitor.Log($"[Cinema] {site.Name} retained native dialogue construction: {ex.GetType().Name}", LogLevel.Warn);
            }
        }
    }

    private static IEnumerable<CodeInstruction> UseFactory(IEnumerable<CodeInstruction> instructions, MethodBase original)
    {
        var code = instructions.ToList();
        var sites = code.Where(i => i.opcode == OpCodes.Newobj && i.operand is ConstructorInfo ctor
            && ctor.DeclaringType == typeof(DialogueBox)).ToArray();
        if (sites.Length == 1 && sites[0].operand is ConstructorInfo source
            && AccessTools.DeclaredMethod(typeof(CinemaMenuFactory), nameof(Create),
                source.GetParameters().Select(p => p.ParameterType).ToArray()) is { } factory)
        {
            sites[0].opcode = OpCodes.Call;
            sites[0].operand = factory;
        }
        else log?.LogOnce($"[Cinema] Unexpected dialogue constructor in {original}. Native UI retained.", LogLevel.Warn);
        return code;
    }

    private static CinemaPresentation? Active => presentation?.CanCreate == true ? presentation : null;

    // Never run the game's constructor twice: it may consume a dialogue or mutate question state.
    private static DialogueBox Create(Dialogue dialogue) => Active is { } p ? new CinemaDialogueBox(p, dialogue) : new DialogueBox(dialogue);
    private static DialogueBox Create(string message) => Active is { } p ? new CinemaDialogueBox(p, message) : new DialogueBox(message);
    private static DialogueBox Create(List<string> pages) => Active is { } p ? new CinemaDialogueBox(p, pages) : new DialogueBox(pages);
    private static DialogueBox Create(string prompt, Response[] rows, int width) =>
        Active is { } p ? new CinemaDialogueBox(p, prompt, rows, width) : new DialogueBox(prompt, rows, width);
}
