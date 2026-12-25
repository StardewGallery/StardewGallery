using System.Globalization;
using StardewGallery;

internal static class CinemaChecks
{
    internal static void Run()
    {
        static void Assert(bool ok, string message)
        {
            if (!ok) throw new Exception("Cinema: " + message);
        }
        var settings = new CinemaSettings();
        Assert(settings.CinemaAnimation == "Fade" && settings.CinemaReadingSpeed == 100, "upgrade animation defaults");
        var viewport = CinemaViewport.Resolve(settings, 2560, 1369, 2560, 1369, 1);
        Assert(viewport == new CinemaViewport(2560, 1369, 149), "player's scope frame");
        for (int i = 0; i < 180; i++)
            Assert(CinemaViewport.Resolve(settings, 2560 + i % 2, 1369 + i % 3, 2560, 1369, 1) == viewport, "world camera jitter");
        Assert(CinemaViewport.Resolve(settings, 1280, 720, 1920, 1080, 1.5f) == new CinemaViewport(1280, 720, 92), "physical resize");
        foreach (var (w, h) in new[] { (1280, 720), (1280, 800), (1920, 1080), (2560, 1369), (2560, 1440), (3440, 1440) })
        foreach (var zoom in new[] { .75f, 1f, 1.25f, 1.5f })
        {
            int logicalW = (int)Math.Ceiling(w / (double)zoom), logicalH = (int)Math.Ceiling(h / (double)zoom);
            var expected = CinemaViewport.Resolve(settings, logicalW, logicalH, w, h, zoom);
            for (int offset = -2; offset <= 2; offset++)
                Assert(CinemaViewport.Resolve(settings, logicalW - offset, logicalH + offset, w, h, zoom) == expected,
                    "UI scaling remains stable during camera rounding");
            Assert(Math.Abs(expected.Bar * zoom - settings.BarHeight(w, h)) <= 1, "bar follows the physical output");
            Assert(CinemaViewport.Resolve(settings, logicalW + 30, logicalH + 20, w, h, zoom).Height == logicalH + 20,
                "preserve genuine custom render targets");
        }
        Assert(CinemaViewport.Resolve(settings, 1281, 722, 2560, 1369, 1, 1280, 720)
            == new CinemaViewport(1280, 720, 78), "rounded UI target during an output transition");
        int Time(string text, string? translation = null, int speed = 1, bool camera = false) =>
            CinemaReading.Ticks(new(text, translation, 0, 0), "zh", "en-zh", settings, speed, camera);
        Assert(Time("嗯。") == 90 && Time(new string('长', 300)) == 360, "single reading bounds");
        Assert(Time("嗯。", "one two three four five six seven") > Time("one two three four five six seven")
            && Time(new string('长', 200), "yes") == 414, "slower track with 15% allowance");
        Assert(Time("Hello!", speed: 4) == 27 && Time("Hello!", camera: true) == Time("Hello!") + 21, "speed floor and camera change");
        var sample = new CinemaSegment("Hello world!", "你好，世界。", 0, 0);
        var fx = new CinemaReveal(settings, sample, null, 1);
        Assert(fx.Alpha(0) == 0 && fx.Alpha(60) == .5f && fx.Alpha(120) == 1 && fx.FadeOut == 80, "fade");
        Assert(new CinemaReveal(settings, sample, null, 4).Duration == 0, "fast forward");
        var words = new CinemaReveal(new() { CinemaAnimation = "Word" }, sample, null, 1);
        Assert(words.Visible(sample, 0).Main.Trim() == "Hello" && words.Visible(sample, words.Duration) == sample, "word reveal");
        var held = new CinemaReveal(settings, sample with { Other = "再见", OtherOffset = 5 }, sample, 1);
        Assert(held.HoldMain && !held.HoldOther, "unchanged track does not blink");
        var typed = new CinemaReveal(new() { CinemaAnimation = "Typewriter" }, new("🌠a", null, 0, 0), null, 1);
        Assert(typed.Visible(new("🌠a", null, 0, 0), 0).Main == "🌠", "typewriter respects graphemes");
        Assert(settings.Enabled(true) && !settings.Enabled(false) && settings.CinemaDialogueEnabled, "independent defaults");
        Assert(settings.Speaker(false) == (false, false) && settings.Speaker(true) == (true, false), "speaker defaults");
        settings.CinemaSingleCustom = "Both";
        settings.CinemaMultipleSpeakers = "Custom";
        settings.CinemaMultipleCustom = "None";
        Assert(settings.Speaker(false) == (true, true) && settings.Speaker(true) == default, "independent markers");
        settings.CinemaSingleSpeaker = "Name";
        Assert(settings.Speaker(false) == (false, true), "name shortcut");
        settings.CinemaSingleSpeaker = "Custom";
        Assert(settings.Speaker(false) == (true, true), "custom preserved");
        Assert(settings.BarHeight(1280, 720) == 92 && settings.BarHeight(1280, 800) == 132
            && settings.BarHeight(1920, 1080) == 138 && settings.BarHeight(3440, 1440) == 0, "scope aspect");
        settings.CinemaAspectRatio = "Percent";
        Assert(settings.BarHeight(1000, 1000) == 90, "custom bars");
        settings.CinemaAspectRatio = "16:9";
        Assert(settings.BarHeight(1920, 1080) == 0, "native frame");
        settings.CinemaAspectRatio = "Custom";
        settings.CinemaCustomRatio = 2;
        Assert(settings.BarHeight(1200, 900) == 150, "custom frame");
        settings.CinemaBars = false;
        Assert(settings.BarHeight(1200, 900) == 0, "bars off");
        Assert(settings.Placement(96, x => x) == (95, true) && settings.Placement(79, x => x) == (100, false)
            && settings.Placement(0, x => x) == (100, false), "automatic size and placement");
        settings.CinemaAutoSize = false;
        settings.CinemaSubtitleScale = 135;
        Assert(settings.Placement(130, x => x) == (135, false), "manual size preserved");
        settings.CinemaSubtitlePosition = "Letterbox";
        Assert(settings.Placement(30, x => x) == (135, true) && settings.Placement(0, x => x) == (135, false), "forced bar");
        settings.CinemaAutoSize = true;
        Assert(settings.Placement(30, x => x) == (80, true), "thin forced bar uses minimum automatic size");
        settings.CinemaAutoSize = false;
        settings.CinemaSubtitlePosition = "Picture";
        Assert(settings.Placement(300, x => x) == (135, false), "forced picture");
        settings.CinemaCustomRatio = float.NaN;
        settings.CinemaOutlineWidth = 17;
        settings.CinemaSubtitlePosition = "???";
        settings.CinemaSubtitleScale = 999;
        settings.NormalizeCinema();
        Assert(settings.CinemaCustomRatio == 2.39f && settings.CinemaOutlineWidth == 3
            && settings.CinemaSubtitlePosition == "Auto" && settings.CinemaSubtitleScale == 140, "bounds");
        foreach (string theme in CinemaSettings.Themes)
        {
            settings.CinemaTheme = theme;
            Assert(CinemaColors.Resolve(settings).Count == 18, "all color channels");
        }
        var draft = settings.Copy();
        draft.CinemaColors["Name"] = "#01a3FF";
        draft.CinemaColors["Text"] = "oops";
        List<string> invalid = [];
        var colors = CinemaColors.Resolve(draft, invalid.Add);
        Assert(colors["Name"] == 0x01A3FF && colors["Text"] == 0xFFFFFF && invalid.SequenceEqual(["Text"])
            && settings.CinemaColors.Count == 0, "isolated draft with per-field fallback");

        var editor = new CinemaPaletteDraft(settings);
        editor.Start("Name");
        editor.Inherit("Name", false);
        editor.Adjust("Name", 16, 2);
        uint custom = editor.Effective("Name");
        editor.Clear(true);
        Assert(editor.Count == 0 && editor.Effective("Name") != custom, "clear only the draft");
        editor.Clear(false);
        Assert(editor.Effective("Name") == custom && settings.CinemaColors.Count == 0, "undo clear preserves unsaved edits");
        editor.Values.CinemaTheme = "Forest";
        Assert(editor.Effective("Name") == custom, "custom palette survives theme change");
        editor.Inherit("Name", true);
        Assert(editor.Effective("Name") == 0x9CE1C0, "restore one inherited color");
        editor.Load(settings);
        Assert(editor.Values.CinemaTheme == settings.CinemaTheme && !editor.Clearing, "discard edits");
        var samples = new Dictionary<string, string>
        {
            ["en"] = "Hello", ["zh"] = "你好", ["de"] = "Hallo", ["ja"] = "こんにちは", ["ko"] = "안녕하세요",
            ["es"] = "Hola", ["fr"] = "Bonjour", ["ru"] = "Привет", ["pt"] = "Olá", ["tr"] = "Merhaba",
            ["hu"] = "Szia", ["it"] = "Ciao"
        };
        foreach (string mode in new[] { "en-zh", "de-en", "ja-zh", "ko-zh", "en-ja", "es-en", "fr-en",
            "ru-en", "pt-en", "tr-en", "hu-en", "it-en" })
        {
            string a = samples[mode[..2]], b = samples[mode[3..]], line = a + " / " + b;
            Assert(CinemaText.Tracks(line, mode, mode[..2], true) == new CinemaTracks(a, b)
                && CinemaText.Tracks(line, mode, mode[3..], true) == new CinemaTracks(b, a)
                && CinemaText.Tracks(line, mode, mode[3..], false) == new CinemaTracks(b, null)
                && CinemaText.Tracks(a, mode, mode[3..], true) == new CinemaTracks(a, null), "pair order and missing track: " + mode);
        }
        const string pair = "Hello / 你好";
        Assert(CinemaText.Tracks(pair, "en-zh", "zh", true) == new CinemaTracks("你好", "Hello")
            && CinemaText.Tracks(pair, "en-zh", "zh", false) == new CinemaTracks("你好", null)
            && CinemaText.Tracks(pair, "en-zh", "ja", false) == new CinemaTracks("Hello", null), "language order");
        foreach (var (text, mode) in new[] { (pair, (string?)null), (pair, "off"), (pair, "en-missing"),
            ("a/b", "en-zh"), ("a / b / c", "en-zh"), ("x / ", "en-zh"), (" / y", "en-zh"),
            ("1 / 2", "de-en"), ("and / or", "en-zh"), ("明天 / 后天", "en-zh") })
            Assert(CinemaText.Tracks(text, mode, "zh", true) == new CinemaTracks(text, null), "preserve ambiguous input");
        static int Length(string s) => StringInfo.ParseCombiningCharacters(s).Length;
        foreach (string text in new[] { "太阳快下山了。那，我们现在回去吗？", "星光🌠e\u0301👩‍🌾🌾a\u0327", "“Ouch!” So, when now?",
            "一二三四五六七八九十", new string('x', 430), "Why?  Yes.  Ok!", "first^second\r\nthird" })
            foreach (int width in new[] { 1, 4, 8, 56 })
            {
                var segments = CinemaText.Split(text, s => Length(s) <= width);
                Assert(segments.All(s => Length(s.Text) <= width), "no wrapping");
                Assert(string.Concat(segments.Select(s => s.Text)) == text.Replace("^", "").Replace("\r", "").Replace("\n", ""),
                    "no dropped punctuation or graphemes");
                foreach (var seg in segments)
                    Assert(text.AsSpan(seg.Offset).StartsWith(seg.Text), "source offsets");
            }
        Assert(CinemaText.Prefix("👩‍🌾e\u0301", 1) == "👩‍🌾" && CinemaText.Prefix("e\u0301a", 1) == "e\u0301", "safe reveal");
        Assert(CinemaText.Split("甲乙，丙丁。戊己庚", s => s.Length <= 7)[0].Text == "甲乙，丙丁。", "sentence before comma");
        var tracks = new CinemaTracks("Hello. A long day!", "好。好长的一天！");
        var narrow = CinemaText.Layout(tracks, s => Length(s) <= 5, s => Length(s) <= 3);
        var wide = CinemaText.Layout(tracks, _ => true, _ => true);
        Assert(narrow.Count > 1 && wide.Count == 1 && narrow.All(c => c.Other != null && Length(c.Main) <= 5
            && Length(c.Other) <= 3) && CinemaText.Relocate(wide, narrow[^1]) == 0, "paired layout and reflow");
        var uneven = CinemaText.Layout(new("x", "123456789"), s => s.Length <= 4, s => s.Length <= 4);
        Assert(uneven.Count == 3 && uneven.All(s => s.Main == "x") && uneven.Last().Other == "9", "hold the short track");

        var word = CinemaText.Layout(new("Wonderful!", "一二三四五六七八九十"), _ => true, s => s.Length <= 4);
        Assert(word.Count == 3 && word.All(s => s.Main == "Wonderful!"), "short track holds a whole word");
        var limits = new CinemaSettings { CinemaAnimation = "wrong", CinemaReadingSpeed = 0, CinemaBilingualExtra = 80,
            CinemaFadeInMs = -1, CinemaFadeOutMs = 400, CinemaCameraBufferMs = 1300 };
        limits.NormalizeCinema();
        Assert(limits.CinemaAnimation == "Fade" && limits.CinemaReadingSpeed == 50 && limits.CinemaBilingualExtra == 50
            && limits.CinemaFadeInMs == 0 && limits.CinemaFadeOutMs == 300 && limits.CinemaCameraBufferMs == 1000, "animation bounds");
        Assert(CinemaReading.Ticks(new(new string('字', 60), "hold", 0, 0), "zh", "en-zh", limits, 1) == 840,
            "seven-second bilingual ceiling before the reading speed multiplier");
        foreach (var code in new[] { "de", "fr", "es", "it", "ru", "hu", "pt", "tr" })
            Assert(CinemaReading.Ticks(new("a b c d e f", null, 0, 0), code, null, new(), 1) == 168, "European word timing");
        var hud = new TheaterHudState();
        object scene = new();
        for (int i = 0; i <= 120; i++) hud.UpdateCinema(scene, false, 0, 50, true, true);
        Assert(hud.Opacity == 1, "cinema idle delay");
        for (int i = 0; i < 30; i++) hud.UpdateCinema(scene, false, 0, 50, true, true);
        Assert(!hud.IsVisible, "cinema fades after 30 ticks");
        hud.UpdateCinema(scene, true, 0, 50, true, false);
        Assert(!hud.IsVisible, "hidden start wins");
        hud.UpdateCinema(scene, true, 1, 50, true, false);
        for (int i = 0; i < 250; i++) hud.UpdateCinema(scene, true, 1, 400, false, false);
        Assert(hud.IsVisible, "disable fading after wake");
        Console.WriteLine("Cinema framing, captions, speaker settings, colors and controls passed.");
    }
}
