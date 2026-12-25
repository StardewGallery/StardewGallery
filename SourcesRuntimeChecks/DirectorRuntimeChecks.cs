using System.Collections;
using System.Reflection;
using System.Linq.Expressions;
using System.Runtime.Serialization;
using System.Text.Json;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
using StardewValley;
using StardewValley.Menus;

/// <summary>Uses the installed game's dictionaries without loading a farm, launching the game or storing scripts.</summary>
internal static class DirectorRuntimeChecks
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private sealed class Services : IServiceProvider { public object? GetService(Type serviceType) => null; }

    internal static void Run(Assembly mod, string game, object coordinator, Func<int> clicks)
    {
        int assertions = 0;
        void Check(bool passed, string message)
        {
            if (!passed) throw new InvalidOperationException("Director: " + message);
            assertions++;
            Console.WriteLine("PASS " + message);
        }
        Type TypeOf(string name) => mod.GetType("StardewGallery." + name, true)!;
        object Make(string type, params object?[] args) => Activator.CreateInstance(TypeOf(type),
            Flags & ~BindingFlags.Static, null, args, null)!;
        static object Get(object obj, string name) => obj.GetType().GetProperty(name, Flags)!.GetValue(obj)!;
        static object Invoke(object obj, string name, params object?[] args) =>
            (obj as Type ?? obj.GetType()).GetMethod(name, Flags)!.Invoke(obj is Type ? null : obj, args)!;
        static object[] Items(object obj, string name) => ((IEnumerable)Get(obj, name)).Cast<object>().ToArray();
        static void Field(object obj, string name, object? value) => AccessTools.Field(obj.GetType(), name)!.SetValue(obj, value);
        Array ListOf(string type, IEnumerable<object> data)
        {
            var values = data.ToArray();
            Array list = Array.CreateInstance(TypeOf(type), values.Length);
            Array.Copy(values, list, list.Length);
            return list;
        }
        Game1.options = (Options)FormatterServices.GetUninitializedObject(typeof(Options));
        Game1.player.Name = "Robin";
        using var manager = new ContentManager(new Services(), Path.Combine(game, "Content"));
        foreach (string locale in new[] { "", ".zh-CN" })
        {
            Dictionary<string, string>? Load(string path)
            {
                var plain = path.Replace('\\', '/');
                string asset = File.Exists(Path.Combine(game, "Content", plain + locale + ".xnb")) ? plain + locale : plain;
                return File.Exists(Path.Combine(game, "Content", asset + ".xnb")) ? manager.Load<Dictionary<string, string>>(asset) : null;
            }
            Func<string, IReadOnlyDictionary<string, string>?> events = loc => Load("Data/Events/" + loc);
            Func<string, string?> translate = key => key.Split(':', 2) is [string path, string name] ? Load(path)?.GetValueOrDefault(name) : null;
            Func<string, string[]> split = Event.SplitPreconditions;
            Func<string, string[]> commands = raw => ArgUtility.SplitQuoteAware(raw, '/', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries, true);
            Func<string, string[]> args = ArgUtility.SplitBySpaceQuoteAware;
            Func<string, string[]> positions = raw => ArgUtility.SplitBySpace(raw);
            (string Location, string Id)[] source =
            [
                ("LeahHouse", "50"), ("LeahHouse", "51"), ("Forest", "52"), ("Farm", "55"), ("Town", "53"),
                ("LeahHouse", "584059"), ("Forest", "54"), ("Farm", "3911124"), ("Forest", "3091462"),
                ("ElliottHouse", "39"), ("ArchaeologyHouse", "1848481"), ("SamHouse", "44"), ("SamHouse", "46"),
                ("Farm", "47"), ("BusStop", "4081148"), ("Town", "15389722"), ("Farm", "992253"),
                ("FarmHouse", "3918600"), ("FarmHouse", "3918601"), ("FarmHouse", "3918602"), ("FarmHouse", "3918603"),
                ("FarmHouse", "4325434"), ("FarmHouse", "4324303"), ("Town", "34"), ("Trailer", "35"),
                ("Trailer", "36"), ("Forest", "181928"), ("BathHouse_Pool", "38")
            ];
            var identities = new Dictionary<string, object>();
            var entries = ListOf("ResolvedEvent", source.Select(pair =>
            {
                var dict = events(pair.Location)!;
                var (key, script) = dict.Single(kv => kv.Key.Split('/')[0] == pair.Id);
                object identity = identities[pair.Id] = Make("EventIdentity", "Data/Events/" + pair.Location, pair.Id);
                var fragments = Invoke(TypeOf("EventFragmentCollector"), "Collect", script, pair.Location, events, commands, args, translate);
                return Make("ResolvedEvent", identity, pair.Location, key, script, fragments, "test", "test");
            }));
            var builder = Make("GalleryCatalogBuilder", split, commands, args, positions, (Func<string?>)(() => null), translate);
            var people = ListOf("GalleryCharacter", new[] { "Leah", "Elliott", "Sam", "Penny" }.Select(n => Make("GalleryCharacter", n, n, true, 3500)));
            object catalog = Get(Invoke(builder, "Build", people, entries), "Catalog");
            object graph = Make("DirectorStoryGraph", catalog, Get(catalog, "StoryEntries"), Make("ConditionParser", split, args), translate, "Leah");
            // Exercise cross-catalog disambiguation as well as focused, deterministic fixtures.
            // Use a single candidate per identity. Assets with the same id at different locations stay distinct.
            var all = new List<object>();
            foreach (string file in Directory.EnumerateFiles(Path.Combine(game, "Content", "Data", "Events"), "*.xnb"))
            {
                string place = Path.GetFileNameWithoutExtension(file);
                if (place.Contains('.') || events(place) is not { } map) continue;
                var unique = new HashSet<string>(StringComparer.Ordinal);
                foreach (var (key, body) in map)
                {
                    string id = key.Split('/')[0];
                    if (!int.TryParse(id, out _) || commands(body).Length < 4 || !unique.Add(id)) continue;
                    object identity = Make("EventIdentity", "Data/Events/" + place, id);
                    var fragments = Invoke(TypeOf("EventFragmentCollector"), "Collect", body, place, events, commands, args, translate);
                    all.Add(Make("ResolvedEvent", identity, place, key, body, fragments, "test", "test"));
                }
            }
            object fullCatalog = Get(Invoke(builder, "Build", people, ListOf("ResolvedEvent", all)), "Catalog");
            using (var diagnostics = JsonSerializer.SerializeToDocument(new { Catalog = fullCatalog }))
            {
                JsonElement exported = diagnostics.RootElement.GetProperty("Catalog");
                var rows = exported.GetProperty("Events").EnumerateArray().Concat(exported.GetProperty("ExcludedEvents").EnumerateArray()).ToArray();
                Check(rows.Length == all.Count && rows.Any(row => row.GetProperty("Resolved").GetProperty("Fragments")
                    .GetProperty("ResolvedTargets").GetArrayLength() > 0), "full catalog diagnostics include resolved branch scripts");
            }
            object full = Make("DirectorStoryGraph", fullCatalog, Get(fullCatalog, "StoryEntries"), Make("ConditionParser", split, args), translate, "Leah");
            Console.WriteLine($"Native {locale} dictionaries: {all.Count} numeric roots, {Items(full, "Nodes").Length} stories");
            Check(Items(full, "Nodes").Length > 100 && Items(Invoke(full, "Find", identities["55"]), "Routes").Length > 0
                && Items(Invoke(full, "Find", identities["584059"]), "Routes").Length > 0
                && Items(Get(Invoke(full, "Find", identities["4081148"]), "Choices"), "Versions").Length == 4,
                "routes survive other numeric event roots in the installed game");
            object Node(string id) => Invoke(graph, "Find", identities[id]) ?? throw new InvalidOperationException($"Not a story: {id}");
            object[] Prompts(string id) => Items(Get(Node(id), "Choices"), "Prompts");
            object[] Versions(string id) => Items(Get(Node(id), "Choices"), "Versions");
            object script = Invoke(graph, "CharacterScript", "Art", "Leah", null);
            string[] order = Items(script, "Acts").Select(a => (string)Get(a, "EventId")).ToArray();
            Console.WriteLine($"Installed {locale} sequence: {string.Join(", ", order)}");
            Check(order.Contains("53") && order.Contains("584059") && Array.IndexOf(order, "55") < Array.IndexOf(order, "53")
                && Array.IndexOf(order, "53") < Array.IndexOf(order, "54") && order[^1] == "3091462",
                "Leah invitation, exhibition, online gallery, picnic and married continuation");
            string[] Story(string npc) => Items(Invoke(graph, "CharacterScript", npc, npc, null), "Acts")
                .Select(a => (string)Get(a, "EventId")).ToArray();
            Check(Story("Penny").SequenceEqual(["34", "35", "36", "181928", "38", "4325434", "4324303"]),
                "Penny's married continuation follows the decorating question");
            Check(Story("Sam").TakeLast(4).SequenceEqual(["3918600", "3918601", "3918602", "3918603"]),
                "Sam's four married acts remain in causal order");
            Check(order.Contains("992253") && Array.IndexOf(order, "992253") < Array.IndexOf(order, "55"),
                "second Leah six-heart scene precedes the exhibition invitation");
            Check(new[] { "55", "53", "584059" }.Select(id => (string)Get(Node(id), "RouteTitleKey"))
                .SequenceEqual(["director.art-invite", "director.art-show", "director.art-web"]), "route names require the active mail dependency");
            object[] questions = Prompts("50");
            Check(questions.Length == 2 && (bool)Get(Items(questions[0], "Options")[2], "Forks")
                && Get(questions[1], "Impact").ToString() == "Later", "Leah response tag, %fork and route question");
            Check(Items(Prompts("51")[0], "Options").Count(o => Get(o, "AnswerId") as string == "83") == 5
                && Versions("51").Length >= 3 && Versions("54").Length >= 2, "five 83s and multiple performances within one event");
            Check(Versions("1848481").Length == 3 && Get(Prompts("39")[0], "Impact").ToString() == "Later",
                "Elliott's two explicit reading branches and default third genre");
            Check(Versions("54").Select(v => Get(v, "Label")).ToHashSet().SetEquals(Items(questions[1], "Options").Select(o => Get(o, "Text")))
                && Versions("1848481").Select(v => Get(v, "Label")).ToHashSet().SetEquals(Items(Prompts("39")[0], "Options").Select(o => Get(o, "Text"))),
                "upstream text labels both explicit forks and implicit defaults");
            Check(Versions("4081148").Length == 4 && Get(Prompts("44")[0], "Impact").ToString() == "Later",
                "Sam band performance and four genre choices");
            Check(Items(Prompts("46")[0], "Options").Select(o => Get(o, "AnswerId")).SequenceEqual(new[] { "80", "80", "81" }),
                "Sam's repeated answer values have independent rows");
            Check(Prompts("3091462").Length >= 2 && Prompts("15389722").Length >= 1,
                "actual quick questions survive nested command parsing");
            Game1.player.mailReceived.Clear();
            Game1.player.mailReceived.Add("LeahInternet");
            Game1.player.dialogueQuestionsAnswered.Clear();
            var snapshot = Invoke(TypeOf("ReplaySnapshot"), "Capture", Game1.currentLocation);
            var baseline = Get(snapshot, "OriginalFlags");
            var flagType = TypeOf("DirectorFlag");
            var reader = TypeOf("ReplayCoordinator").GetMethod("ReadFlag", Flags)!.CreateDelegate(typeof(Func<,>).MakeGenericType(flagType, typeof(bool)));
            bool Move(object session, string cause = "Natural") => (bool)Invoke(session, "Move",
                Enum.Parse(TypeOf("DirectorExit"), cause), reader, null);
            foreach (string pick in new[] { "LeahArtShowSuggestion", "LeahInternet", "" })
            {
                var session = Make("DirectorSession", script, graph, baseline);
                List<string> shown = [];
                while (Move(session))
                {
                    Invoke(snapshot, "RestorePlayer");
                    Invoke(snapshot, "VerifyDirectorState", false);
                    Invoke(TypeOf("ReplayCoordinator"), "ProjectFlags", Invoke(session, "Project"));
                    string id = (string)Get(Get(session, "Act"), "EventId");
                    shown.Add(id);
                    if (id == "50")
                    {
                        Check(!Game1.player.mailReceived.Contains("LeahInternet"), "new choice masks old mail for current scene");
                        if (pick.Length > 0) Game1.player.mailReceived.Add(pick);
                    }
                    if (id == "54") Check(Game1.player.mailReceived.Contains("LeahInternet") == (pick == "LeahInternet"),
                        "picnic receives this run's choice");
                }
                Check(shown.Contains("55") == (pick == "LeahArtShowSuggestion") && shown.Contains("53") == shown.Contains("55")
                    && shown.Contains("584059") == (pick == "LeahInternet") && shown.Count(i => i == "50") == 1,
                    "live choice routes invitation and exhibition together, or website, or neither");
                Invoke(snapshot, "RestorePlayer");
                Check(Game1.player.mailReceived.SetEquals(["LeahInternet"]), "real farmer's original mail restored");
            }
            foreach (string start in new[] { "55", "53", "584059" })
            {
                var from = Invoke(graph, "CharacterScript", "Start", "Leah", identities[start]);
                var partial = Make("DirectorSession", from, graph, baseline);
                List<string> shown = [];
                while (Move(partial))
                {
                    Invoke(snapshot, "RestorePlayer");
                    Invoke(TypeOf("ReplayCoordinator"), "ProjectFlags", Invoke(partial, "Project"));
                    string id = (string)Get(Get(partial, "Act"), "EventId");
                    shown.Add(id);
                    if (id == "54") Check(Game1.player.mailReceived.Contains("LeahInternet") == (start == "584059"),
                        "start at route seeds the later shared performance");
                }
                Check(shown[0] == start && shown.Contains("54") && !shown.Contains("50")
                    && shown.Contains("584059") == (start == "584059"), "mid-story start never backfills another route");
                Invoke(snapshot, "RestorePlayer");
            }
            foreach (bool noQuilt in new[] { false, true })
            {
                var penny = Invoke(graph, "CharacterScript", "House", "Penny", identities["4325434"]);
                var session = Make("DirectorSession", penny, graph, baseline);
                Check(Move(session), "Penny 14 hearts begins");
                Invoke(TypeOf("ReplayCoordinator"), "ProjectFlags", Invoke(session, "Project"));
                if (noQuilt) Game1.player.mailReceived.Add("noQuilt");
                else
                {
                    Game1.player.mailReceived.Add("pennyQuilt0");
                    Game1.player.activeDialogueEvents["pennyRedecorating"] = 2;
                }
                bool next = Move(session);
                Check(next != noQuilt, "Penny continuation depends on noQuilt, not waiting for two real days");
                Invoke(snapshot, "RestorePlayer");
                if (next)
                {
                    Invoke(TypeOf("ReplayCoordinator"), "ProjectFlags", Invoke(session, "Project"));
                    Check(Game1.player.mailReceived.Contains("pennyQuilt0")
                        && !Game1.player.activeDialogueEvents.ContainsKey("pennyRedecorating"), "chosen decor persists past the waiting topic");
                    Invoke(snapshot, "RestorePlayer");
                }
            }
            // A ready native question box must highlight without clicking for exactly the first 47 real ticks.
            var first = Items(script, "Acts")[0];
            var choice = Invoke(questions[1], "Select", 1);
            var preset = Invoke(first, "Select", Get(questions[1], "Key"), choice);
            var cinemaScript = Invoke(script, "Replace", preset);
            var cinema = Make("DirectorSession", cinemaScript, graph, baseline);
            Check(Move(cinema), "cinema first scene");
            var responder = Make("DirectorAutoResponder");
            var playing = (Event)FormatterServices.GetUninitializedObject(typeof(Event));
            playing.eventCommands = [(string)Get(questions[1], "Command")];
            Game1.currentLocation.lastQuestionKey = "fork1";
            var box = (DialogueBox)FormatterServices.GetUninitializedObject(typeof(DialogueBox));
            box.isQuestion = true;
            box.selectedResponse = -1;
            box.characterIndexInDialogue = 900;
            box.dialogues = [""];
            box.responses = Items(questions[1], "Options").Select((o, i) => new Response(i.ToString(), (string)Get(o, "Text"))).ToArray();
            int initial = clicks();
            var previousViewport = Game1.uiViewport;
            Game1.uiViewport = new xTile.Dimensions.Rectangle(0, 0, 1280, 720);
            void LayoutRows() => box.responseCC = box.responses.Select((_, i) =>
                new ClickableComponent(new Rectangle(20, 50 + 55 * i, 620, 50), "") { myID = i }).ToList();
            LayoutRows();
            var originalMenu = Game1.activeClickableMenu;
            var originalEvent = Game1.currentLocation.currentEvent;
            var stageType = coordinator.GetType().GetNestedType("DirectorStage", Flags)!;
            var menuField = AccessTools.Field(typeof(Game1), "_activeClickableMenu");
            Field(coordinator, "snapshot", snapshot);
            Field(coordinator, "activeReplayEvent", playing);
            Field(coordinator, "observed", true);
            Field(coordinator, "directorStage", Enum.Parse(stageType, "Playing"));
            Field(coordinator, "cinema", responder);
            ReplayStage2Checks.ObserveMenu = () => Invoke(coordinator, "ObserveDirectorChoices", box);
            void Tick(int n, bool render = true, string mode = "Cinema", int speed = 4, bool single = false)
            {
                cinema.GetType().GetProperty("Mode", Flags)!.SetValue(cinema, Enum.Parse(TypeOf("DirectorMode"), mode));
                Field(coordinator, "director", cinema);
                for (int i = 0; i < n; i++)
                {
                    Invoke(responder, "Update", single ? null : cinema, playing, box, speed);
                    if (!render) continue;
                    menuField.SetValue(null, box);
                    Game1.currentLocation.currentEvent = playing;
                    try { Game1.game1.DrawMenu(new GameTime(), null!); }
                    finally
                    {
                        Game1.currentLocation.currentEvent = originalEvent;
                        menuField.SetValue(null, originalMenu);
                    }
                }
            }
            Tick(119, render: false);
            Check(clicks() == initial && !(bool)Get(responder, "Waiting"), "allow delayed first highlight");
            Tick(1, render: false);
            Check(clicks() == initial && (bool)Get(responder, "Waiting"), "no rendered preselection hands control to the player");
            Invoke(responder, "Reset");
            box.responseCC[1].bounds = new Rectangle(-10000, -10000, 1, 1);
            Tick(120);
            Check(clicks() == initial && (bool)Get(responder, "Waiting"), "scrolled-out bubble choices cannot be submitted");
            Invoke(responder, "Reset");
            LayoutRows();
            Tick(47);
            Check(clicks() == initial && (int)Invoke(responder, "HighlightFor", box) == 1 && box.selectedResponse == -1, "0.8 second preselection highlight is independent of speed");
            Tick(15);
            Check(clicks() == initial + 1 && box.selectedResponse == 1, "exactly one native choice submission");
            Invoke(responder, "Reset");
            box.responses[0].responseText += "!";
            Tick(70);
            Check(clicks() == initial + 1 && (bool)Get(responder, "Waiting"), "changed row falls back to manual");
            box.isQuestion = false;
            box.responses = null;
            box.dialogues = ["same", "same"];
            Tick(26);
            Check(clicks() == initial + 1, "short pages retain a minimum reading interval at 4x");
            Tick(200);
            Check(clicks() == initial + 2, "one advance per page even when a native click is delayed");
            box.dialogues.RemoveAt(0);
            Tick(200);
            Check(clicks() == initial + 3, "consecutive identical pages advance separately");

            // The native NPC question path formats the title and responses differently from question forkN.
            object dialogueQuestion = Prompts("51")[0];
            object second = Items(script, "Acts").Single(a => (string)Get(a, "EventId") == "51");
            var selected = Invoke(second, "Select", Get(dialogueQuestion, "Key"), Invoke(dialogueQuestion, "Select", 3));
            cinema = Make("DirectorSession", Invoke(script, "Replace", selected), graph, baseline);
            Check(Move(cinema) && Move(cinema) && Get(Get(cinema, "Act"), "EventId").Equals("51"), "Leah's four-heart scene");
            playing.eventCommands = [(string)Get(dialogueQuestion, "Command")];
            NPC speaker = (NPC)FormatterServices.GetUninitializedObject(typeof(NPC));
            typeof(Character).GetField("name", Flags)!.SetValue(speaker, new Netcode.NetString("Leah"));
            speaker.displayName = locale.Length > 0 ? "莉亚" : "Leah";
            box.characterDialogue = new Dialogue(speaker, null, args(playing.eventCommands[0])[2]);
            box.responses = box.characterDialogue.getResponseOptions().ToArray();
            LayoutRows();
            box.characterDialoguesBrokenUp = new();
            box.isQuestion = true;
            box.selectedResponse = -1;
            Game1.options.showPortraits = false;
            Tick(46);
            Check((int)Invoke(responder, "HighlightFor", box) == 3 && clicks() == initial + 3,
                "formatted NPC question without portraits identifies the fourth of five duplicate IDs");
            box.selectedResponse = 2; // Pointer hovers a different answer before the player clicks.
            Tick(1);
            Check(box.selectedResponse == 2 && (int)Invoke(responder, "HighlightFor", box) == 3, "auto highlight leaves pointer choice intact");
            Invoke(responder, "Cancel", box);
            Tick(80);
            Check(clicks() == initial + 3 && (bool)Get(responder, "Waiting") && box.selectedResponse == 2, "player takeover cancels a pending answer");
            Game1.options.showPortraits = true;
            Invoke(responder, "Reset");
            Tick(70);
            Check(clicks() == initial + 4, "native NPC question with portraits submits exactly once");
            // DialogueBox.checkDialogue keeps the old NPC responses after advancing to the reply.
            box.isQuestion = false;
            box.characterDialogue = new Dialogue(speaker, null, "Reply after the selected option.");
            box.questionFinishPauseTimer = 200;
            Tick(60);
            Check(clicks() == initial + 4, "the native answer pause cannot be skipped");
            box.questionFinishPauseTimer = 0;
            Tick(90);
            Check(clicks() == initial + 5 && !(bool)Get(responder, "Waiting"),
                "stale NPC responses do not block the reply or request a second answer");
            // 1× uses the same clock for single scenes and interactive playlists. No click before first draw.
            int count = clicks();
            foreach (bool single in new[] { false, true })
            {
                Invoke(responder, "Reset");
                responder.GetType().GetProperty("AutoRead", Flags)!.SetValue(responder, false);
                Tick(500, mode: "Interactive", speed: 1, single: single);
                Check(clicks() == count, "opt-out stays manual at normal speed");
                Invoke(responder, "Reset");
                responder.GetType().GetProperty("AutoRead", Flags)!.SetValue(responder, true);
                Tick(500, render: false, mode: "Interactive", speed: 1, single: single);
                Check(clicks() == count, "unseen 1x pages never advance");
                Tick(88, mode: "Interactive", speed: 1, single: single);
                Check(clicks() == count, "normal speed preserves the minimum reading time");
                Tick(500, mode: "Interactive", speed: 1, single: single);
                Check(clicks() == ++count, "1x advances once without changing speed");
            }
            responder.GetType().GetProperty("AutoRead", Flags)!.SetValue(responder, false);
            box.characterDialogue = new Dialogue(speaker, null, args(playing.eventCommands[0])[2]);
            box.responses = box.characterDialogue.getResponseOptions().ToArray();
            box.isQuestion = true;
            box.selectedResponse = -1;
            LayoutRows();
            Invoke(responder, "Reset");
            Tick(25, mode: "Interactive", speed: 1);
            Invoke(responder, "Suspend");
            Tick(25, mode: "Interactive", speed: 2);
            Check(clicks() == count && (int)Invoke(responder, "HighlightFor", box) == 3, "resuming rechecks visibility without cancelling the preset");
            Invoke(responder, "Cancel", box);
            Invoke(responder, "Restart");
            Tick(90, mode: "Interactive", speed: 4);
            Check(clicks() == count && (bool)Get(responder, "Waiting"), "mode and speed changes keep player takeover");
            Invoke(responder, "Reset");
            Tick(4, mode: "Interactive", speed: 1);
            Tick(125, render: false, mode: "Interactive", speed: 1);
            Check(clicks() == count && (bool)Get(responder, "Waiting"), "one initial draw does not prove sustained visibility");
            Invoke(responder, "Reset");
            Tick(48, mode: "Interactive", speed: 1);
            Check(clicks() == count, "requires 48 visible ticks after first draw");
            Tick(1, mode: "Interactive", speed: 1);
            Check(clicks() == count + 1 && box.selectedResponse == 3, "interactive preset commits even with auto-read off at 1x");
            ReplayStage2Checks.ObserveMenu = null;
            Field(coordinator, "activeReplayEvent", null);
            Field(coordinator, "observed", false);
            Field(coordinator, "directorStage", Enum.Parse(stageType, "Interlude"));
            Field(coordinator, "cinema", null);
            Game1.uiViewport = previousViewport;
            Field(coordinator, "snapshot", snapshot);
            Field(coordinator, "director", cinema);
            Check((bool)Get(coordinator, "BlocksSaving") && !Game1.shouldTimePass(), "interlude guard and game clock");
            Field(coordinator, "snapshot", null);
            Field(coordinator, "director", null);
            if (locale.Length == 0)
            {
                // Exercise the real drain, hand-off, timeout and restore paths. A missing backup at
                // the final integrity check must keep the save guard active and go to title.
                var nodeType = TypeOf("DirectorNode");
                var access = Expression.Lambda(typeof(Func<,>).MakeGenericType(nodeType, TypeOf("ReplayAccess")),
                    Expression.Constant(Make("ReplayAccess", true, null)), Expression.Parameter(nodeType)).Compile();
                var refresh = Expression.Lambda(typeof(Func<>).MakeGenericType(graph.GetType()), Expression.Default(graph.GetType())).Compile();
                var request = Make("DirectorRequest", script, graph, access, refresh, (Func<bool>)(() => true));
                var show = Make("DirectorSession", script, graph, baseline);
                var stage = coordinator.GetType().GetNestedType("DirectorStage", Flags)!;
                object? Read(string name) => AccessTools.Field(coordinator.GetType(), name).GetValue(coordinator);
                bool Control(string cause) => (bool)Invoke(coordinator, "ControlDirector", Enum.Parse(TypeOf("DirectorExit"), cause));
                Game1.player.FarmerSprite = new FarmerSprite();
                Game1.currentLocation.lastQuestionKey = "prior";
                Game1.isQuestion = false;
                Game1.afterDialogues = null;
                int funds = Game1.player.Money;
                var original = Invoke(TypeOf("ReplaySnapshot"), "Capture", Game1.currentLocation);
                var secondMap = new StardewValley.Locations.DecoratableLocation { name = { Value = "Forest" }, lastQuestionKey = "forest-old" };
                var thirdMap = new StardewValley.Locations.DecoratableLocation { name = { Value = "Cabin" } };
                var firstFire = new StardewValley.Objects.Furniture();
                var otherFire = new StardewValley.Objects.Furniture();
                firstFire.furniture_type.Value = otherFire.furniture_type.Value = StardewValley.Objects.Furniture.fireplace;
                firstFire.IsOn = false;
                otherFire.IsOn = true;
                secondMap.furniture.Add(firstFire);
                thirdMap.furniture.Add(otherFire);
                Invoke(original, "TrackScene", thirdMap);
                Invoke(original, "TrackScene", secondMap);
                Check(Move(show), "first scene of real hand-off");
                Field(coordinator, "snapshot", original);
                Field(coordinator, "directorRequest", request);
                Field(coordinator, "director", show);
                void MarkPlaying()
                {
                    Field(coordinator, "directorStage", Enum.Parse(stage, "Playing"));
                    Field(coordinator, "observed", true);
                    Field(coordinator, "activeIdentity", Get(Get(show, "Act"), "Identity"));
                    Game1.player.Money = funds + 830;
                    Game1.player.mailReceived.Remove("LeahInternet");
                    Game1.player.mailReceived.Add("LeahArtShowSuggestion");
                    Game1.currentLocation.lastQuestionKey = "during";
                    secondMap.lastQuestionKey = "forest-during";
                    firstFire.IsOn = true;
                    otherFire.IsOn = false;
                    Invoke(original, "TrackScene", thirdMap);
                    Game1.isQuestion = true;
                    Game1.afterDialogues = () => throw new Exception("stale callback ran");
                }
                void Advance(int n)
                {
                    for (int i = 0; i < n; i++) { Game1.ticks++; Invoke(coordinator, "Update"); }
                }
                void Drain(string expectedAct, int count)
                {
                    Advance(1);
                    Check(Read("directorStage")?.ToString() == "Draining" && (bool)Get(coordinator, "BlocksSaving"), "stable drain before hand-off");
                    Advance(1);
                    if (Read("directorStage")?.ToString() != "Interlude")
                        Console.WriteLine(string.Join(Environment.NewLine, ((FakeProxy)Read("monitor")!).Messages.TakeLast(2)));
                    Check((bool)Get(coordinator, "DirectorCard") && ReferenceEquals(original, Read("snapshot"))
                        && (int)Get(show, "Number") == count && Get(Get(show, "Act"), "EventId").Equals(expectedAct),
                        "same protected snapshot handed off to " + expectedAct);
                    Check(!firstFire.IsOn && otherFire.IsOn, "both tracked fireplaces restored, including a revisited map");
                    Check(Game1.player.Money == funds && Game1.player.mailReceived.SetEquals(["LeahInternet"])
                        && !Game1.isQuestion && Game1.afterDialogues == null && Game1.currentLocation.lastQuestionKey == "prior"
                        && secondMap.lastQuestionKey == "forest-old", "handoff restores money, mail and questions on both maps");
                }
                MarkPlaying();
                Advance(15);
                Drain("51", 2);
                MarkPlaying();
                Check(Control("Repeat"), "repeat accepted");
                Drain("51", 2);
                MarkPlaying();
                Check(Control("Previous"), "previous accepted");
                Drain("50", 1);
                MarkPlaying();
                Invoke(coordinator, "ObserveSkip");
                Advance(15);
                Drain("51", 2);
                Check(Control("Stop") && (bool)Read("restoring")!, "stop on a title card starts protected restoration");
                Advance(1);
                Check((bool)Read("restorePlayerApplied")! && (bool)Get(coordinator, "BlocksSaving"), "restore waits for the original map");
                Advance(2);
                Check(Game1.exitToTitle && (bool)Get(coordinator, "BlocksSaving") && !(bool)Get(coordinator, "IsActive")
                    && !Game1.freezeControls && Game1.player.Money == funds, "missing final backup refuses reload and retains guard");
                Invoke(coordinator, "OnReturnedToTitle");
                Game1.exitToTitle = false;
                Check(!(bool)Get(coordinator, "BlocksSaving"), "title transition resets the guard");
            }
        }
        Console.WriteLine($"Director runtime checks passed ({assertions} assertions).");
    }
}
