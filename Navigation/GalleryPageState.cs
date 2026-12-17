namespace StardewGallery;

internal enum GalleryBookTab
{
    Villagers = 0,
    StoryIndex = 1,
    Moments = 2
}

internal enum GalleryPage { Home, Album, Query, Moments, Detail, Photos, Prerequisite, Rename, Filters, Director }

internal sealed class GalleryPageState(GalleryPage page)
{
    internal GalleryPage Page { get; } = page;
    internal GalleryBookTab OriginTab { get; init; }
    internal string? CharacterName { get; init; }
    internal EventIdentity? Event { get; init; }
    internal string SearchText { get; set; } = "";
    internal int Scroll { get; set; }
    internal bool ChronicleView { get; set; }
    internal bool SourceExpanded { get; set; }
    internal int ConditionScroll { get; set; }
    internal int SourceScroll { get; set; }
    internal int ForkOptionIndex { get; set; }
    internal int Focus { get; set; } = -1;
    internal string? LocationFilter { get; set; }
    internal StoryKind? KindFilter { get; set; }
    internal string? HomeVolumeKey { get; set; }
    internal string? PrerequisiteId { get; init; }
    // Filter is applied on Query pages and is an isolated draft on Filters pages.
    internal QueryFilter Filter { get; set; } = new();
    internal string? FilterPicker { get; set; }
    internal int FilterReturnFocus { get; set; }
    // Null means the editor has not loaded its initial value; empty is an intentional draft.
    internal string? RenameText { get; set; }
    internal DirectorDraft? Director { get; set; }
}

internal enum DirectorPanel { Book, Library, Manage, Add, Save, SaveAs, Settings, Version, Extra, Questions, Answers, Delete, Discard }
internal sealed class DirectorDraft
{
    internal DirectorScript? Script { get; set; }
    internal EventIdentity? Start { get; init; }
    internal int Selected { get; set; }
    internal bool Dirty { get; set; }
    internal bool AllQuestions { get; set; }
    internal int Question { get; set; }
    internal DirectorPanel Panel { get; set; }
    internal DirectorScript? Pending { get; set; }
    internal Guid? PromptAct { get; set; }
    internal string? PromptKey { get; set; }
    internal int Offset { get; set; }
    internal int ReturnFocus { get; set; }
}

internal sealed class GalleryPageHistory
{
    private readonly List<GalleryPageState> pages = [];
    internal GalleryPageState? Current => pages.LastOrDefault();
    internal int Count => pages.Count;
    internal void Reset() { pages.Clear(); pages.Add(new(GalleryPage.Home)); }
    internal void ResetTo(GalleryPageState root) { pages.Clear(); pages.Add(root); }

    internal void SwitchTab(GalleryBookTab tab)
    {
        if (tab == GalleryBookTab.Villagers)
        {
            if (pages.Count > 0 && pages[0].Page == GalleryPage.Home)
            {
                if (pages.Count > 1)
                    pages.RemoveRange(1, pages.Count - 1);
                return;
            }
            pages.Clear();
            pages.Add(new GalleryPageState(GalleryPage.Home) { OriginTab = GalleryBookTab.Villagers });
            return;
        }

        GalleryPage target = tab == GalleryBookTab.StoryIndex ? GalleryPage.Query : GalleryPage.Moments;
        if (pages.Count >= 2 && pages[0].Page == GalleryPage.Home && pages[1].Page == target)
        {
            if (pages.Count > 2)
                pages.RemoveRange(2, pages.Count - 2);
            return;
        }

        GalleryPageState home = pages.Count > 0 && pages[0].Page == GalleryPage.Home
            ? pages[0]
            : new GalleryPageState(GalleryPage.Home) { OriginTab = GalleryBookTab.Villagers };
        pages.Clear();
        pages.Add(home);
        pages.Add(new GalleryPageState(target) { OriginTab = tab });
    }

    internal void Open(GalleryPageState target)
    {
        int previous = target.Event is not null ? pages.FindIndex(page => page.Page == target.Page && page.Event == target.Event)
            : target.PrerequisiteId is not null ? pages.FindIndex(page => page.Page == target.Page && page.PrerequisiteId == target.PrerequisiteId) : -1;
        if (previous >= 0) pages.RemoveRange(previous + 1, pages.Count - previous - 1);
        else pages.Add(target);
    }
    internal void Open(GalleryPageState target, Action show)
    {
        GalleryPageState[] previous = pages.ToArray();
        Open(target);
        try { show(); }
        catch { pages.Clear(); pages.AddRange(previous); throw; }
    }
    internal bool ApplyFilters(QueryFilter filter)
    {
        if (Current?.Page != GalleryPage.Filters || pages.Count < 2 || pages[^2] is not { Page: GalleryPage.Query } query) return false;
        pages.RemoveAt(pages.Count - 1);
        query.Filter = filter; query.Scroll = 0; query.Focus = -1;
        return true;
    }
    internal bool Back()
    {
        if (pages.Count == 0) return false;
        pages.RemoveAt(pages.Count - 1);
        return pages.Count > 0;
    }
}

/// <summary>Navigate by visible rectangle edges, preferring aligned controls across uneven columns.</summary>
internal static class DirectorFocus
{
    internal static int? Next(IEnumerable<(int Id, int X, int Y, int Width, int Height)> controls, int id, int direction)
    {
        var items = controls.ToArray();
        var from = items.FirstOrDefault(c => c.Id == id);
        int? next = null;
        double best = double.PositiveInfinity;
        foreach (var to in items)
        {
            if (to.Id == id) continue;
            int dx = to.X + to.Width / 2 - from.X - from.Width / 2;
            int dy = to.Y + to.Height / 2 - from.Y - from.Height / 2;
            int along = direction switch { 0 => -dy, 1 => dx, 2 => dy, _ => -dx };
            int across = direction is 0 or 2 ? Math.Abs(dx) : Math.Abs(dy);
            int overlap = direction is 0 or 2 ? (to.Width + from.Width) / 2 : (to.Height + from.Height) / 2;
            if (along <= 0 || across >= overlap && across > along * 2) continue;
            double cost = along + across * .32 + Math.Max(0, across - overlap) * 4;
            if (cost >= best) continue;
            best = cost;
            next = to.Id;
        }
        return next;
    }
}
