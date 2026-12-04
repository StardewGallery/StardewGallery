using StardewGallery;

internal static class JukeboxChecks
{
    internal static void Run()
    {
        static void Check(bool ok) { if (!ok) throw new InvalidOperationException("Jukebox access or search regression"); }
        bool Access(bool seen, bool all, bool parallel) => GalleryJukeboxRules.CanAccessBgm(StoryKind.Heart, seen, all, parallel, "spring");
        Check(!Access(false, false, false) && Access(true, false, false) && Access(false, true, false) && Access(false, false, true));
        Check(!GalleryJukeboxRules.CanAccessBgm(StoryKind.Heart, true, true, true, " "));
        GalleryEvent Story(string id) => new(new(new("Data/Events/Town", id), "Town", id, "none", new(["none"], []), "", ""),
            new(OwnershipKind.Direct, [])) { Kind = StoryKind.Heart };
        var known = Story("1");
        var hidden = Story("2");
        var index = new StorySearchIndex(new([], [known, hidden], []), _ => "", id => id,
            pinyin: PinyinTable.Parse(["chun 春", "yu 雨"]), bgmCueFor: e => e == known ? "spring" : throw new Exception("locked music extracted"),
            bgmTitleFor: _ => "春雨", isUnlocked: e => e == known);
        Check(index.Rows.Single(r => r.Event == hidden) is { BgmCue: null, BgmTitle: "" });
        Check(index.Search("", new QueryFilter { Bgm = "SPRING" }).Single().Event == known);
        Check(index.Search("chunyu").Single().Event == known);
    }
}
