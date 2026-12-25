using StardewGallery;

/// <summary>Replay portrait settings, original sheet resolution, safe frames and localized controls.</summary>
internal static class ReplayPortraitChecks
{
    private static int assertions;

    internal static void Run()
    {
        assertions = 0;
        CheckAssetCandidatesAndResolution();
        CheckFrameCountingAndClamping();
        Check(ReplayPortraitRules.NormalizeMode(" vanilla ") == "Vanilla", "Vanilla is a stable configuration value");
        foreach (string? value in new string?[] { null, "", "Modded", "Split", "V", "unknown" })
            Check(ReplayPortraitRules.NormalizeMode(value) == "Modded", "Default or unknown mode follows the current portrait");
        CheckLocaleKeys();
        Console.WriteLine($"Replay portrait checks passed ({assertions} assertions).");
    }

    private static void CheckAssetCandidatesAndResolution()
    {
        Check(ReplayPortraitRules.NormalizeAssetPath("  /Portraits\\Abigail_Winter.xnb ") == "Portraits/Abigail_Winter",
            "NormalizeAssetPath strips leading slash, normalizes separators, and removes .xnb");
        Check(ReplayPortraitRules.NormalizeAssetPath(null) == string.Empty
            && ReplayPortraitRules.NormalizeAssetPath("   ") == string.Empty,
            "NormalizeAssetPath handles null and whitespace");

        IReadOnlyList<string> winter = ReplayPortraitRules.BuildVanillaAssetCandidates(
            "Portraits\\Abigail_Winter.xnb", "Abigail", "Abigail", "Winter");
        Check(winter.SequenceEqual(["Portraits/Abigail_Winter", "Portraits/Abigail"]),
            "Winter variant builds seasonal candidate before base and deduplicates case-insensitively");

        IReadOnlyList<string> beach = ReplayPortraitRules.BuildVanillaAssetCandidates(
            "Portraits/Abigail_Beach", "Abigail", "Abigail", "Winter");
        Check(beach.SequenceEqual(["Portraits/Abigail_Beach", "Portraits/Abigail_Winter", "Portraits/Abigail"]),
            "Current portrait asset takes priority over LastAppearanceId and base asset");

        IReadOnlyList<string> appearanceOnly = ReplayPortraitRules.BuildVanillaAssetCandidates(
            "Mods/HdPortraits/Abigail_Winter", "Abigail", "Abigail", "Winter");
        Check(appearanceOnly.SequenceEqual(["Portraits/Abigail_Winter", "Portraits/Abigail"]),
            "Non-vanilla current asset falls back to Portraits/<Base>_<Appearance> and base Portraits/<Name>");

        IReadOnlyList<string> hdOnly = ReplayPortraitRules.BuildVanillaAssetCandidates(
            "Mods/HdPortraits/Abigail_Winter", "Abigail");
        Check(hdOnly.SequenceEqual(["Portraits/Abigail"]),
            "Non-Portraits asset without appearance falls back to Portraits/<CharacterName>");

        IReadOnlyList<string> dedup = ReplayPortraitRules.BuildVanillaAssetCandidates(
            "Portraits/abigail", "Abigail", "Portraits/Abigail");
        Check(dedup.Count == 1 && dedup[0] == "Portraits/abigail",
            "Duplicate candidates across arguments collapse case-insensitively");

        IReadOnlyList<string> suffixTrim = ReplayPortraitRules.BuildVanillaAssetCandidates(
            "Portraits/Abigail_Winter", null);
        Check(suffixTrim.SequenceEqual(["Portraits/Abigail_Winter", "Portraits/Abigail"]),
            "Underscore suffix fallback trims when characterName and textureName are omitted");

        IReadOnlyList<string> empty = ReplayPortraitRules.BuildVanillaAssetCandidates(null, null);
        Check(empty.Count == 0, "Null inputs yield empty candidate list");

        HashSet<string> vanillaContent = new(StringComparer.OrdinalIgnoreCase)
        {
            "Portraits/Abigail",
            "Portraits/Abigail_Beach"
        };
        string? Resolver(string candidate) => vanillaContent.FirstOrDefault(v => string.Equals(v, candidate, StringComparison.OrdinalIgnoreCase));

        Check(ReplayPortraitRules.ResolveVanillaAsset("Portraits/Abigail_Winter", "Abigail", Resolver, "Abigail", "Winter") == "Portraits/Abigail",
            "Missing seasonal .xnb safely falls back to base Portraits/Abigail");
        Check(ReplayPortraitRules.ResolveVanillaAsset("Portraits/Abigail_Beach", "Abigail", Resolver) == "Portraits/Abigail_Beach",
            "Existing seasonal/beach .xnb resolves directly");
        Check(ReplayPortraitRules.ResolveVanillaAsset("Mods/CustomPack/Mateo", "Mateo", Resolver, "Mods/CustomPack/Mateo") is null,
            "Custom NPC with no vanilla .xnb resolves to null");
        Check(ReplayPortraitRules.ResolveVanillaAsset(null, null, Resolver) is null,
            "Empty resolution yields null");
    }

    private static void CheckFrameCountingAndClamping()
    {
        Check(ReplayPortraitRules.CountSheetFrames(128, 256) == 8, "128x256 sheet holds 8 64x64 frames");
        Check(ReplayPortraitRules.CountSheetFrames(128, 320) == 10, "128x320 seasonal sheet holds 10 frames");
        Check(ReplayPortraitRules.CountSheetFrames(64, 64) == 1, "64x64 sheet holds 1 frame");
        Check(ReplayPortraitRules.CountSheetFrames(0, 0) == 0
            && ReplayPortraitRules.CountSheetFrames(63, 64) == 0
            && ReplayPortraitRules.CountSheetFrames(64, 63) == 0
            && ReplayPortraitRules.CountSheetFrames(-64, 128) == 0,
            "Sheets smaller than 64x64 report 0 frames");

        for (int frame = 0; frame < 8; frame++)
            Check(ReplayPortraitRules.ClampPortraitFrame(128, 256, frame) == frame, $"Valid frame {frame} preserved");

        Check(ReplayPortraitRules.ClampPortraitFrame(128, 256, -1) == 0
            && ReplayPortraitRules.ClampPortraitFrame(128, 256, int.MinValue) == 0
            && ReplayPortraitRules.ClampPortraitFrame(128, 256, 8) == 0
            && ReplayPortraitRules.ClampPortraitFrame(128, 256, 99) == 0
            && ReplayPortraitRules.ClampPortraitFrame(128, 256, int.MaxValue) == 0,
            "Negative and out-of-range frames clamp safely to frame 0");

        Check(ReplayPortraitRules.ClampPortraitFrame(64, 64, 0) == 0
            && ReplayPortraitRules.ClampPortraitFrame(64, 64, 1) == 0,
            "Single-frame 64x64 sheet clamps frame 1 to 0");

        Check(ReplayPortraitRules.TryGetPortraitSourceRegion(128, 256, 5, out var rect5)
            && rect5 == (64, 128, 64, 64),
            "Frame 5 in 2x4 sheet maps to (64, 128, 64, 64)");
        Check(ReplayPortraitRules.TryGetPortraitSourceRegion(128, 256, 9, out var rectClamped)
            && rectClamped == (0, 0, 64, 64),
            "Out-of-range frame 9 falls back to (0, 0, 64, 64)");
        Check(ReplayPortraitRules.TryGetPortraitSourceRegion(128, 320, 9, out var rect9)
            && rect9 == (64, 256, 64, 64),
            "Frame 9 in 2x5 seasonal sheet maps to (64, 256, 64, 64)");
        Check(!ReplayPortraitRules.TryGetPortraitSourceRegion(63, 64, 0, out _),
            "Sub-64px sheet returns false for TryGetPortraitSourceRegion");
    }

    private static void CheckLocaleKeys()
    {
        string? i18nDir = null;
        for (DirectoryInfo? dir = new(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            string candidate = Path.Combine(dir.FullName, "i18n");
            if (File.Exists(Path.Combine(candidate, "default.json")))
            {
                i18nDir = candidate;
                break;
            }
        }
        if (i18nDir is null)
            return;

        string[] localeFiles = Directory.GetFiles(i18nDir, "*.json");
        Check(localeFiles.Length == 12, "All 12 official locale files present");

        Dictionary<string, string> defaultDoc = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>(
            File.ReadAllText(Path.Combine(i18nDir, "default.json")))!;
        const int expectedKeys = 687 + 106 + 101;
        Check(defaultDoc.Keys.Count(k => k.StartsWith("cinema.", StringComparison.Ordinal)) == 101, "cinema labels");
        Check(defaultDoc.Count == expectedKeys, $"default.json contains expected {expectedKeys} keys (actual {defaultDoc.Count})");
        Check(defaultDoc.Keys.Count(k => k.StartsWith("director.", StringComparison.Ordinal)) == 106, "director labels");

        string[] requiredKeys =
        [
            "config.scenic-mode.name",
            "config.scenic-mode.tooltip",
            "config.scenic-mode.smart-affinity",
            "config.scenic-mode.random",
            "config.scenic-mode.nature-only",
            "config.scenic-mode.festival-only",
            "config.scenic-mode.custom-only",
            "scenic.suite.spring-a",
            "scenic.suite.spring-b",
            "scenic.suite.summer-a",
            "scenic.suite.summer-b",
            "scenic.suite.fall-a",
            "scenic.suite.fall-b",
            "scenic.suite.winter-a",
            "scenic.suite.winter-b",
            "scenic.hotspot-unpinned",
            "scenic.hotspot-pinned",
            "replay.leave-mine",
            "replay.recovery-title",
            "config.replay-portrait.name",
            "config.replay-portrait.tooltip",
            "config.replay-portrait.modded",
            "config.replay-portrait.vanilla",
            "config.hide-replay-controls.name",
            "config.hide-replay-controls.tooltip",
            "config.auto-dialogue.name",
            "config.auto-dialogue.tooltip",
            "cinema.motion", "cinema.value.Fade", "cinema.value.Word", "cinema.value.Typewriter", "cinema.value.Instant",
            "cinema.advanced", "cinema.inherit", "cinema.buffer", "cinema.bars-conflict", "cinema.dialogue-conflict",
            "director.preset-count", "director.to-cinema", "director.to-interactive", "director.answering", "director.changed"
        ];
        string[] removedKeys =
        [
            "replay.portrait-vanilla",
            "replay.portrait-modded",
            "replay.portrait-split",
            "replay.portrait-no-vanilla",
            "config.portrait-key.name",
            "config.portrait-key.tooltip",
            "replay.cinema-enter",
            "replay.cinema-exit",
            "config.cinema-key.name",
            "config.cinema-key.tooltip",
            "config.cinema-default.name",
            "config.cinema-default.tooltip",
            "config.cinema-pace.name",
            "config.cinema-pace.tooltip",
            "clue.map-pin-single",
            "clue.map-pin-many",
            "clue.map-window-any",
            "clue.map-fold-label",
            "clue.map-fold-header",
            "clue.map-fold-item",
            "config.map-pins.name",
            "config.map-pins.tooltip",
            "scenic.weather-sync",
            "scenic.weather-preview",
            "scenic.underground-calm"
        ];

        foreach (string localeFile in localeFiles)
        {
            Dictionary<string, string> doc = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>(
                File.ReadAllText(localeFile))!;
            string fileName = Path.GetFileName(localeFile);
            Check(doc.Count == expectedKeys, $"{fileName} contains {expectedKeys} keys (actual {doc.Count})");
            Check(doc.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(defaultDoc.Keys),
                $"{fileName} keys match default.json");
            foreach (var (key, source) in defaultDoc)
            {
                static string[] Tokens(string value) => System.Text.RegularExpressions.Regex.Matches(value, @"\{\{[^}]+\}\}")
                    .Select(m => m.Value).OrderBy(s => s, StringComparer.Ordinal).ToArray();
                Check(!string.IsNullOrWhiteSpace(doc[key]) && Tokens(source).SequenceEqual(Tokens(doc[key])),
                    $"{fileName} translation and placeholders for {key}");
            }
            foreach (string key in requiredKeys)
                Check(doc.TryGetValue(key, out string? val) && !string.IsNullOrWhiteSpace(val),
                    $"{fileName} contains non-empty key {key}");
            Check(doc["replay.recovery-title"].Split("{{path}}").Length == 2,
                $"{fileName} preserves the recovery backup path placeholder exactly once");
            foreach (string key in new[] { "scenic.hotspot-unpinned", "scenic.hotspot-pinned" })
                Check(doc[key].Split("{{scene}}").Length == 2, $"{fileName} preserves the scene placeholder for {key}");
            foreach (string removed in removedKeys)
                Check(!doc.ContainsKey(removed), $"{fileName} does not contain removed key {removed}");
        }
    }

    private static void Check(bool condition, string message, [System.Runtime.CompilerServices.CallerLineNumber] int line = 0)
    {
        assertions++;
        if (!condition)
            throw new Exception($"Replay portrait check failed (line {line}): {message}");
    }
}
