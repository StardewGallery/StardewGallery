using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using StardewValley;
using StardewValley.Menus;

namespace StardewGallery;

/// <summary>One notebook page in normal gallery history. The page model outlives confirmation, playback and locale changes.</summary>
internal sealed partial class GalleryDirectorMenu : IClickableMenu, IGallerySearchMenu
{
    private enum Skin { Wood, Tab, Green, List, Row, Check, Prev, Next, Input, Dropdown, Ribbon }
    private sealed record Control(int Id, Rectangle Rect, string Label, Action? Click, Skin Style, string? Tip, bool Active);
    private const int PageSize = 5, PanelRows = 7, RowBase = 100, ItemBase = 400;
    private readonly GalleryViewContext view;
    private readonly GalleryPageState state;
    private readonly DirectorDraft draft;
    private readonly DirectorScriptStore store;
    private DirectorStoryGraph graph;
    private readonly GalleryTextBox input = new() { DrawFrame = false };
    private readonly List<Control> book = [], overlay = [];
    private readonly Dictionary<string, GalleryCharacterPanel> scenes = new(StringComparer.Ordinal);
    private readonly Dictionary<EventIdentity, string?> warnings = [];
    private StorySearchIndex? search;
    private StorySearchRow[] results = [];
    private int panelCount;
    private Dictionary<Guid, bool> preview = [];
    private HashSet<Guid> included = [];
    private int playableCount, keyCount;
    private int viewportWidth, viewportHeight, offsetX, offsetY;
    private float scale;
    private bool keyboard;
    private Point mouse;
    private string panelTitle = "", panelNote = "", message = "";
    private int messageTicks;
    private DirectorPanel Panel => draft.Panel;
    private List<Control> Controls => Panel == DirectorPanel.Book ? book : overlay;
    private DirectorScript Script => draft.Script!;
    private DirectorAct? Act => Script.Acts.ElementAtOrDefault(draft.Selected);
    private DirectorNode? Node => Act == null ? null : graph.Find(Act.Identity);
    private int FocusId => currentlySnappedComponent?.myID ?? -1;
    private int First => draft.Selected / PageSize * PageSize;
    private int SelectedRow => RowBase + draft.Selected % PageSize * 2;
    private string T(string key, object? tokens = null) => view.I18n.Get(key, tokens);
    private string D(string key, object? tokens = null) => T("director." + key, tokens);
    public bool IsSearchSelected => input.Selected;
    private bool HasInput => Panel is DirectorPanel.Add or DirectorPanel.Save or DirectorPanel.SaveAs;

    internal GalleryDirectorMenu(GalleryViewContext view, GalleryPageState state)
        : base(0, 0, GalleryDrawing.MenuWidth, GalleryDrawing.MenuHeight, true)
    {
        this.view = view;
        this.state = state;
        draft = state.Director ??= new();
        store = view.Scripts!;
        string? owner = draft.Script?.Character ?? state.CharacterName;
        graph = DirectorPlanning.Build(view.Catalog, owner);
        draft.Script ??= owner != null
            ? graph.CharacterScript(D("character-script", new { name = view.Characters.Get(owner) }), owner, draft.Start)
            : draft.Start is { } id ? Empty().Add(DirectorAct.Create(id)) : store.Active ?? Empty();
        input.OnEnterPressed += _ => FinishSearch();
        input.Text = Panel == DirectorPanel.Add ? state.SearchText : state.RenameText ?? "";
        if (Panel == DirectorPanel.Add) Search();
        Layout();
        Refresh(state.Focus < 0 ? Script.Acts.Length == 0 ? 10 : SelectedRow : state.Focus);
    }

    private DirectorScript Empty() => new(Guid.NewGuid(), D("untitled"), null, []);
    private string Title(DirectorNode node) => view.DirectorTitle(node, Script.Character);
    private string Credits(DirectorNode node)
    {
        string owners = string.Join(", ", node.Entry.Ownership.Owners.Select(o => view.Characters.Get(o.Name)));
        string character = owners.Length == 0 ? D("ordinary") : owners;
        if (node.Entry.Kind == StoryKind.Heart && node.Points > 0)
            character += "  " + T("condition.hearts-value", new { hearts = (int)Math.Ceiling(node.Points / 250d) });
        return character + GalleryDrawing.TextSeparator + view.Locations.Get(node.Entry.LocationName);
    }

    private string? Reason(DirectorNode? node)
    {
        if (node == null) return D("missing");
        if (!warnings.TryGetValue(node.Identity, out var reason))
        {
            string? key = view.DirectorService?.DirectorAccess(node).ReasonKey ?? DirectorPlanning.Warning(node);
            warnings[node.Identity] = reason = key == null ? null : T(key);
        }
        return reason;
    }

    private string VersionLabel(DirectorVersion? version) => version == null ? D("follow")
        : version.RouteLabelKey is { } route ? T(route)
        : version.Fork?.Mode == ReplayForkMode.MainScript && version.Label.Length == 0 ? T("replay.route-main")
        : version.Label.Length > 0 ? version.Label : D("follow");

    private string? RouteLabel(DirectorAct act) => act.Enabled && !included.Contains(act.Id) ? D("shared")
        : preview.TryGetValue(act.Id, out bool matches) ? D(matches ? "planned" : "alternative") : null;

    private void BuildBook()
    {
        book.Clear();
        preview = graph.PreviewRoutes(Script);
        included = Script.IncludedActs();
        void Add(int id, Rectangle rect, string text, Action? action, Skin skin = Skin.Wood, string? tip = null, bool active = false)
            => book.Add(new(id, rect, text, action, skin, tip, active));
        Add(1, new(156, 112, 427, 55), (draft.Dirty ? "* " : "") + Script.Name, () => Open(DirectorPanel.Library),
            Skin.Dropdown, Script.Name);
        Add(2, new(594, 112, 118, 55), D("save"), Save);
        Add(3, new(722, 112, 66, 55), "...", () => Open(DirectorPanel.Manage), tip: D("manage"));
        foreach (var order in Enum.GetValues<DirectorOrder>())
        {
            int i = (int)order;
            Add(4 + i, new(156 + i * 214, 181, 204, 47), D(new[] { "story", "all", "custom" }[i]),
                () => Change(Script with { Order = order }), Script.Order == order ? Skin.Green : Skin.Tab,
                D(new[] { "story-tip", "all-tip", "custom-tip" }[i]));
        }
        for (int slot = 0; slot < PageSize && First + slot < Script.Acts.Length; slot++)
        {
            int index = First + slot;
            DirectorAct act = Script.Acts[index];
            DirectorNode? node = graph.Find(act.Identity);
            int y = 244 + slot * 90;
            string title = node == null ? act.EventId : Title(node);
            string info = title + "\n" + (node == null ? act.Asset : Credits(node)) + "  #" + act.EventId;
            if (RouteLabel(act) is string label) info += "\n" + label;
            if (Reason(node) is string reason) info += "\n" + reason;
            if (node?.Choices.Versions.Count > 0) info += "\n" + D("multiple");
            Add(RowBase + slot * 2, new(156, y, 548, 82), title, () => Select(index), Skin.Row, info, draft.Selected == index);
            Add(RowBase + slot * 2 + 1, new(709, y + 10, 72, 62), "", () =>
                Change(Script.Replace(act with { Enabled = !act.Enabled }), index), Skin.Check, D("toggle"), act.Enabled);
        }
        Add(10, new(156, 707, 192, 48), "+ " + D("add"), () => Open(DirectorPanel.Add));
        Add(11, new(475, 707, 42, 46), "", First > 0 ? () => Page(-1) : null, Skin.Prev);
        Add(12, new(568, 707, 42, 46), "", First + PageSize < Script.Acts.Length ? () => Page(1) : null, Skin.Next);
        Add(13, new(620, 707, 78, 48), D("up"), draft.Selected > 0 ? () => Move(-1) : null);
        Add(14, new(708, 707, 80, 48), D("down"), draft.Selected + 1 < Script.Acts.Length ? () => Move(1) : null);
        for (int i = 0; i < GallerySpreadLayout.RibbonTabCount; i++)
        {
            int tab = i;
            Add(GalleryBookChrome.RibbonTabBaseId + tab, GalleryBookChrome.ToRect(GallerySpreadLayout.RibbonTabBounds(tab)),
                "", () => view.Navigation.SwitchTab((GalleryBookTab)tab), Skin.Ribbon);
        }

        var current = Node;
        if (current != null && Act is { } active)
        {
            bool versions = current.Choices.Versions.Count > 0;
            var chosen = current.Choices.Version(active.VersionKey);
            bool stale = active.VersionKey != null && chosen == null || active.Choices.Any(c => !current.Choices.Prompts.Any(p => p.Valid(c)));
            if (versions || stale)
                Add(20, new(882, 444, 366, 48), stale ? D("stale") : VersionLabel(chosen), () => Open(DirectorPanel.Version),
                    Skin.Dropdown, D("version-tip"));
            Add(21, new(1260, 444, 246, 48), versions ? "+ " + D("extra") : D("duplicate"),
                versions ? () => Open(DirectorPanel.Extra) : () => Duplicate(active));
            if (current.Choices.Prompts.Count > 0)
            {
                int set = active.Choices.Count(c => current.Choices.Prompts.Any(p => p.Valid(c)));
                Add(22, new(882, 505, 368, 48), D("prompts", new { set, count = current.Choices.Prompts.Count }),
                    () => Open(DirectorPanel.Questions), Skin.Dropdown, D("prompt-tip"));
            }
            if (Preset(current) != null && Script.Order == DirectorOrder.Story)
                Add(23, new(1260, 505, 246, 48), D("preset"), ApplyPreset, tip: D("preset-tip"));
        }
        if (Act is { } toRemove && !book.Any(c => c.Id == 23))
            Add(24, new(1260, 505, 246, 48), D("remove"), () => Change(Script.Remove(toRemove.Id), draft.Selected));
        Add(30, new(1040, 629, 225, 54), D("interactive"), () => Change(Script with { Mode = DirectorMode.Interactive }),
            Script.Mode == DirectorMode.Interactive ? Skin.Green : Skin.Tab, D("interactive-tip"));
        Add(31, new(1277, 629, 229, 54), D("cinema"), () => Change(Script with { Mode = DirectorMode.Cinema }),
            Script.Mode == DirectorMode.Cinema ? Skin.Green : Skin.Tab, D("cinema-tip"));
        Add(32, new(882, 727, 142, 60), T("nav.back"), HandleControllerBack);
        Add(33, new(1039, 727, 188, 60), D("settings"), () => Open(DirectorPanel.Settings));
        playableCount = keyCount = 0;
        foreach (var row in Script.Acts)
        {
            if (!included.Contains(row.Id) || graph.Find(row.Identity) is not { } n
                || view.DirectorService?.DirectorAccess(n).Allowed != true) continue;
            playableCount++;
            keyCount += n.Choices.Prompts.Count(p => p.Impact != DirectorImpact.Ordinary);
        }
        bool playable = playableCount > 0;
        Add(34, new(1242, 727, 264, 60), D("play"), playable ? Start : null, Skin.Green, playable ? null : D("empty"));
    }

    private void Select(int index)
    {
        draft.Selected = Math.Clamp(index, 0, Math.Max(0, Script.Acts.Length - 1));
        draft.Question = 0;
        Refresh(SelectedRow);
    }

    private void Change(DirectorScript changed, int? index = null)
    {
        draft.Script = changed;
        draft.Dirty = true;
        if (index != null) Select(index.Value);
        else Refresh(FocusId);
    }

    private void Move(int delta)
    {
        int to = draft.Selected + delta;
        if ((uint)to < Script.Acts.Length) Change(Script.Move(draft.Selected, to), to);
    }

    private void Duplicate(DirectorAct act)
    {
        ClosePanel();
        Change(Script.Add(act, draft.Selected), draft.Selected + 1);
    }

    private void Start()
    {
        if (!view.DirectorEntry.Allowed) return;
        state.Focus = 34;
        view.Navigation.StartDirector(Script);
    }
}
