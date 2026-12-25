using StardewGallery;

internal static class DirectorChecks
{
    internal static void Run()
    {
        int passed = 0;
        void Check(bool condition, string name)
        {
            if (!condition) throw new InvalidOperationException("Director check failed: " + name);
            passed++;
        }
        GalleryEvent Make(string key, string body = "end", int points = 500, string place = "Town")
        {
            string script = "none/0 0/Leah 1 1 2/" + body;
            return new(new ResolvedEvent(new("Data/Events/" + place, key.Split('/')[0]), place,
                key, script, new EventFragments([], []), EventHashes.RootDefinition(key, script), EventHashes.RootScript(script)),
                new(OwnershipKind.Direct, [new("Leah", points)])) { Kind = StoryKind.Heart };
        }
        DirectorStoryGraph Graph(params GalleryEvent[] events) =>
            new(new GalleryCatalog([], events, []), events, new(k => k.Split('/'), GameQuerySplit.Arguments));
        var a = Make("A", """speak Leah "Hello#$q 1/2/3 null#Which?#$r 1 5 one#One#$r 2 -5 two#Two#$r 3 0 three#Three"/end""");
        var b = Make("B/q 1", points: 2000);
        var c = Make("C/q 2", points: 2000);
        var d = Make("D/q 3", points: 2000);
        var graph = Graph(c, d, b, a);
        var script = graph.CharacterScript("Leah", "Leah", null);
        Check(script.Acts.Select(i => i.EventId).SequenceEqual(["A", "B", "C", "D"]), "stable order");
        DirectorBaseline original = new(new HashSet<string>(), new HashSet<string> { "2" }, new HashSet<string>(), new HashSet<string>());
        bool Live(DirectorFlag f) => f.Id == "1";
        var play = new DirectorSession(script, graph, original);
        Check(play.Move(DirectorExit.Natural, Live) && play.Act.EventId == "A", "start");
        var ask = play.Node.Choices.Prompts.Single();
        Check(ask.Impact == DirectorImpact.Later && ask.Options[1].Friendship == -5 && ask.Original(original.Answers, original.Mail) == 1, "classify route");
        Check(!play.Project()[new(DirectorFlagKind.Answer, "2")], "mask old choice");
        Check(play.Move(DirectorExit.Natural, Live) && play.Act.EventId == "B", "live first choice overrides save");
        Check(play.Move(DirectorExit.Repeat, Live) && play.Number == 2 && play.Act.EventId == "B", "repeat");
        Check(play.Move(DirectorExit.Previous, Live) && play.Act.EventId == "A" && !play.CanGoBack, "actual previous");
        Check(play.Move(DirectorExit.Natural, f => f.Id == "3") && play.Act.EventId == "D", "rewind route");
        Check(!play.Move(DirectorExit.Natural, Live), "finish story");
        foreach (var variant in new[] { script with { Order = DirectorOrder.AllRoutes }, script.Move(2, 1) })
        {
            play = new DirectorSession(variant, graph, original);
            var ids = new List<string>();
            while (play.Move(DirectorExit.Natural, Live))
            {
                ids.Add(play.Act.EventId);
                if (play.Act.EventId == "C") Check(play.Project()[new(DirectorFlagKind.Answer, "2")] &&
                    !play.Project()[new(DirectorFlagKind.Answer, "1")], "scene-local projection");
            }
            Check(string.Concat(ids) == (variant.Order == DirectorOrder.Custom ? "ACBD" : "ABCD"), "no repeated prerequisite");
        }
        var preselected = script.Replace(script.Acts[0].Select(ask.Key, ask.Select(1)));
        var preview = graph.PreviewRoutes(preselected);
        Check(preview.Count == 3 && preview[script.Acts[2].Id] && !preview[script.Acts[1].Id] && !preview[script.Acts[3].Id],
            "story preview follows the selected row");
        Check(graph.PreviewRoutes(script).Count == 0 && graph.PreviewRoutes(preselected with { Order = DirectorOrder.Custom }).Count == 0,
            "neither unanswered nor custom playlists silently select a route");
        var doubleIntro = script.Add(script.Acts[0], 0);
        Check(doubleIntro.IncludedActs().Count == 5 && (doubleIntro with { Order = DirectorOrder.AllRoutes }).IncludedActs().Count == 4,
            "shared introductions retained in the draft, played once in all routes");
        var custom = script with { Order = DirectorOrder.Custom };
        play = new(custom, graph, original);
        Check(play.Move(DirectorExit.Natural, Live) && play.Move(DirectorExit.Natural, Live)
            && play.Refresh(Graph(a, c, d), _ => true) && play.Act.EventId == "C"
            && play.Number == 2 && play.Unavailable == 1
            && !play.Project().ContainsKey(new(DirectorFlagKind.Seen, "B")), "removed scene skipped without fabricating history");
        Check(play.Move(DirectorExit.Previous, Live) && play.Act.EventId == "A",
            "previous excludes an unavailable scene");
        play = new(custom, graph, original);
        Check(play.Move(DirectorExit.Natural, Live) && play.Move(DirectorExit.Natural, Live)
            && play.Move(DirectorExit.Natural, Live) && play.Refresh(Graph(a, c, d), _ => true)
            && play.Move(DirectorExit.Previous, Live) && play.Act.EventId == "A", "refresh invalidates older history safely");
        var letter = Make("100", "mail Later/mailToday Today/addMailReceived Removed false/questionAnswered 42 false/end", 1800);
        var nextDay = Graph(Make("50/Hn Later"), letter, Make("60/n Today"));
        Check(nextDay.CharacterScript("Wait", "Leah", null).Acts.Select(i => i.EventId).SequenceEqual(["100", "50", "60"])
            && nextDay.Find(letter.Resolved.Identity)!.Outputs.All(f => f.Kind == DirectorFlagKind.Seen), "scheduled mail orders but never grants");
        var intro = nextDay.CharacterScript("Wait", "Leah", null);
        var saved = original with { Mail = new HashSet<string> { "Removed" }, Answers = new HashSet<string> { "42" } };
        play = new(intro, nextDay, saved);
        Check(play.Move(DirectorExit.Natural, Live) && play.Move(DirectorExit.Natural, Live)
            && !play.Ledger.Has(new(DirectorFlagKind.Answer, "42")) && !play.Ledger.Has(new(DirectorFlagKind.Mail, "Removed"))
            && !play.Ledger.Has(new(DirectorFlagKind.Mail, "Later")), "observed negative effects without faking queued mail");
        var same = Graph(Make("100"), Make("50"), Make("9"), Make("A"));
        Check(same.CharacterScript("Sort", "Leah", null).Acts.Select(i => i.EventId).SequenceEqual(["9", "50", "100", "A"]),
            "numeric ID before stable text tie-breaker");
        var ruleStart = Make("200", points: 2000);
        var ruleEnd = Make("5/e Marker");
        GalleryCatalog rules = new([], [ruleEnd, ruleStart], [])
        {
            Prerequisites = [new("Marker", [new("test", "Current", true, ["DayStarted"],
                "PLAYER_HAS_SEEN_EVENT Current 200", false, true, [])], [], [ruleEnd])]
        };
        var bridged = new DirectorStoryGraph(rules, rules.StoryEntries, new(k => k.Split('/'), GameQuerySplit.Arguments));
        Check(bridged.CharacterScript("Rule", "Leah", null).Acts.Select(i => i.EventId).SequenceEqual(["200", "5"])
            && !bridged.Nodes.SelectMany(n => n.Outputs).Any(f => f.Id == "Marker"), "trigger bridge can order but cannot grant progress");
        var guard = Graph(Make("VeryLate/O Leah", points: 3500), Make("Early/k VeryLate"));
        Check(guard.CharacterScript("Guard", "Leah", null).Acts[0].EventId == "Early", "a negative guard does not force marriage first");
        var forbidden = new[] { Make("C") with { IsControllerEvent = true }, Make("I") with { Kind = StoryKind.Internal } };
        Check(!Graph(forbidden).Nodes.Any(), "no control or internal event enters the director graph");
        Check(!ReplayAccessPolicy.DirectorAct(StoryKind.Heart, true, true, false, false, true, true, false, false, false).Allowed
            && !ReplayAccessPolicy.DirectorAct(StoryKind.Heart, true, true, false, false, true, false, true, false, false).Allowed
            && !ReplayAccessPolicy.DirectorAct(StoryKind.Heart, true, true, false, false, true, false, false, false, true).Allowed
            && !ReplayAccessPolicy.DirectorAct(StoryKind.Heart, true, true, false, false, false, false, false, false, false).Allowed,
            "director never bypasses festival, wedding, mine and first-save protections");
        var stale = script.Acts[0].Select(ask.Key, ask.Select(2) with { Signature = "old" });
        Check(DirectorTiming.Answer(ask, stale, original, DirectorFallback.OriginalOrFirst) == -1, "changed selection requires player");
        Check(DirectorTiming.Answer(ask, script.Acts[0], original, DirectorFallback.OriginalOrFirst) == -1, "key decisions require explicit answer");
        Check(DirectorTiming.Answer(ask, stale.Select(ask.Key, ask.Select(1)), original, DirectorFallback.Manual) == 1, "explicit answer");
        var repeated = new DirectorChoiceGraph(Make("51", """speak Leah "$q 83 null#Why?#$r 83 0 red#Red#$r 83 -10 blue#Blue"/end""").Resolved);
        Check(repeated.Prompts.Single().Original(new HashSet<string> { "83" }, new HashSet<string>()) < 0, "ambiguous answer ID");
        var quick = new DirectorChoiceGraph(Make("Q", """quickQuestion "Pick#First#Second#Third(break)addMailReceived left(break)(break)addMailReceived right"/end""").Resolved);
        Check(quick.Prompts.Single().Options.Length == 3 && quick.Prompts.Single().Options[1].Writes.Count == 0, "empty quick branch");
        var two = new DirectorChoiceGraph(Make("QA", """question fork0 "A#B#C"/question fork1 "D#E#F"/end""").Resolved);
        var good = two.Prompts[1].Select(1);
        var invalid = two.Prompts[0].Select(0) with { Signature = "old" };
        var mixed = stale with { Choices = [invalid, good] };
        Check(two.HasInvalid(mixed) && two.ValidPresetCount(mixed) == 1 && two.Preset(mixed, two.Prompts[1]) == good
            && two.Preset(mixed, two.Prompts[0]) == null, "a stale choice cannot block a sibling preset");
        Check(two.ValidPresetCount(mixed with { VersionKey = "expired" }) == 0
            && two.ValidPresetCount(mixed with { Choices = [good, good] }) == 0, "ambiguous and stale versions never preview as valid");
        var cycle = Graph(Make("Z/e Y", points: 1500), Make("Y/e Z", points: 1000), Make("X/e Y"));
        Check(cycle.CharacterScript("Book", "Leah", null).Acts.Last().EventId == "X", "cycle before downstream");
        Check(Graph(Make("A"), Make("A", place: "Beach")).Nodes.Count() == 2, "identity includes asset");
        Check(DirectorTiming.HighlightTicks == 48 && DirectorTiming.DrawTimeout == 120, "preselection timing");
        Check(DirectorTiming.Answer(ask, stale with { Choices = [ask.Select(0), ask.Select(1)] }, original,
            DirectorFallback.OriginalOrFirst) == -1, "conflicting presets cannot answer");
        Check(!ReplayAccessPolicy.DirectorEntry(false, false).Allowed && !ReplayAccessPolicy.DirectorEntry(true, true).Allowed, "director gate");
        Check(ReplayAccessPolicy.DirectorAct(StoryKind.Ordinary, true, true, false, false, true, false, false, false, false).Allowed
            && !ReplayAccessPolicy.Evaluate(StoryKind.Ordinary, true, true, false).Allowed, "ordinary exception scoped to director");
        Console.WriteLine($"Director checks passed ({passed} assertions).");
    }
}
