using Microsoft.Xna.Framework;
using StardewValley;
using StardewValley.Menus;

namespace StardewGallery;

internal sealed partial class GalleryDirectorMenu
{
    private sealed record Item(string Text, Action Click, string? Info = null, bool Active = false);
    private static readonly Rectangle Dialog = new(319, 91, 1034, 747);
    private static readonly Rectangle InputSlot = new(378, 176, 916, 54);

    private void Open(DirectorPanel panel)
    {
        if (Panel == DirectorPanel.Book) draft.ReturnFocus = FocusId;
        DeselectSearch();
        draft.Panel = panel;
        draft.Offset = 0;
        messageTicks = 0;
        if (panel == DirectorPanel.Library) store.Refresh();
        if (panel == DirectorPanel.Add)
        {
            input.Text = state.SearchText;
            Search();
        }
        else if (panel is DirectorPanel.Save or DirectorPanel.SaveAs)
            input.Text = state.RenameText = Script.Name;
        Refresh(HasInput ? 301 : ItemBase);
    }

    private void ClosePanel()
    {
        DeselectSearch();
        draft.Panel = DirectorPanel.Book;
        draft.Pending = null;
        draft.Offset = 0;
        Refresh(draft.ReturnFocus);
    }

    private void Search()
    {
        search ??= new StorySearchIndex(view.Catalog, e => view.Locations.Get(e.LocationName), view.Characters.Get,
            view.Name, Game1.player.eventsSeen.ToHashSet(StringComparer.Ordinal), (e, name) => view.Characters.Key(name, e),
            e => view.Locations.Key(e.LocationName), key => T(key), view.Pinyin, e => view.CardTitle(e));
        results = search.Search(input.Text, state.KindFilter).Where(r => r.Event?.IsStory == true).ToArray();
        state.SearchText = input.Text;
    }

    private void SwitchTo(DirectorScript next)
    {
        if (draft.Dirty && Panel != DirectorPanel.Discard)
        {
            draft.Pending = next;
            Open(DirectorPanel.Discard);
            return;
        }
        if (next.Character != Script.Character)
        {
            graph = DirectorPlanning.Build(view.Catalog, next.Character);
            warnings.Clear();
        }
        draft.Script = next;
        draft.Dirty = false;
        draft.Selected = 0;
        state.SearchText = "";
        ClosePanel();
        Select(0);
    }

    private void Save()
    {
        if (!store.Scripts.Any(s => s.Id == Script.Id)) Open(DirectorPanel.Save);
        else SaveNamed(Script);
    }

    private void SaveNamed(DirectorScript named)
    {
        if (!store.Save(named))
        {
            Notify(D(store.Status == StorageReadStatus.ReadOnly ? "readonly" : "save-failed"));
            return;
        }
        draft.Script = store.Active!;
        draft.Dirty = false;
        if (Panel != DirectorPanel.Book) ClosePanel();
        else Refresh(FocusId);
        Game1.playSound("coin");
        Notify(D("saved"));
    }

    private void CommitTitle()
    {
        string name = EventNameStore.Clean(input.Text);
        if (name.Length == 0) { Notify(D("need-name")); return; }
        SaveNamed(Script with { Id = Panel == DirectorPanel.SaveAs ? Guid.NewGuid() : Script.Id, Name = name });
    }

    private void Delete()
    {
        if (!store.Delete(Script.Id)) { Notify(D("save-failed")); return; }
        draft.Dirty = false;
        SwitchTo(store.Active ?? Empty());
    }

    private void Notify(string text) { message = text; messageTicks = 180; }

    private (DirectorAct Act, DirectorSelection Answer)? Preset(DirectorNode node)
    {
        foreach (var gate in node.Routes.Where(g => g.Positive))
        foreach (var before in Script.Acts.Take(draft.Selected).Reverse().Where(a => a.Enabled))
        {
            if (graph.Find(before.Identity) is not { } parent) continue;
            foreach (var question in parent.Choices.Prompts)
            {
                var indices = Enumerable.Range(0, question.Options.Length).Where(i =>
                    gate.Any.Any(question.Options[i].Writes.Contains)).ToArray();
                if (indices.Length == 1) return (before, question.Select(indices[0]));
            }
        }
        return null;
    }

    private void ApplyPreset()
    {
        if (Node == null || Preset(Node) is not { } preset) return;
        var updated = Script.Replace(preset.Act.Select(preset.Answer.Prompt, preset.Answer));
        // Also enable any already-present route-specific invitation. Never insert or reorder acts.
        var selected = Node;
        var needed = selected.Routes.Where(g => g.Positive).SelectMany(g => g.Any).ToHashSet();
        Change(updated with { Acts = updated.Acts.Select(a => graph.Find(a.Identity) is { } n
            && (n == selected || selected.Parents.Contains(n) && n.Routes.Any(g => g.Positive && g.Any.Any(needed.Contains)))
                ? a with { Enabled = true } : a).ToArray() });
        Notify(D("preset-saved"));
    }

    private void PromptFor(DirectorPrompt question)
    {
        draft.PromptAct = Act!.Id;
        draft.PromptKey = question.Key;
        Open(DirectorPanel.Answers);
    }

    private void SetAnswer(DirectorPrompt question, int? option)
    {
        if (Act?.Id != draft.PromptAct || Act == null) { ClosePanel(); return; }
        Change(Script.Replace(Act.Select(question.Key, option is int i ? question.Select(i) : null)));
        Open(DirectorPanel.Questions);
    }

    private void Version(DirectorVersion? choice)
    {
        if (Act == null || Node == null) { ClosePanel(); return; }
        var updated = Act with { VersionKey = choice?.Key,
            Choices = Act.Choices.Where(c => Node.Choices.Prompts.Any(p => p.Valid(c))).ToArray() };
        if (Panel == DirectorPanel.Extra) Duplicate(updated);
        else { ClosePanel(); Change(Script.Replace(updated)); }
    }

    private IEnumerable<Item> Items()
    {
        switch (Panel)
        {
            case DirectorPanel.Library:
                panelTitle = D("library");
                panelNote = store.Status switch
                {
                    StorageReadStatus.ReadOnly => D("readonly"),
                    StorageReadStatus.Unavailable => D("save-failed"),
                    _ => D("library-tip")
                };
                yield return new("+ " + D("new"), () => SwitchTo(Empty()));
                foreach (var script in store.Scripts)
                    yield return new(script.Name + GalleryDrawing.TextSeparator + D("count", new { count = script.Acts.Length }),
                        () => SwitchTo(script), Active: script.Id == Script.Id);
                break;
            case DirectorPanel.Manage:
                panelTitle = D("manage");
                yield return new(D("rename"), () => Open(DirectorPanel.Save));
                yield return new(D("save-as"), () => Open(DirectorPanel.SaveAs));
                yield return new(D("new"), () => SwitchTo(Empty()));
                if (Act is { } a)
                {
                    yield return new(D("duplicate"), () => Duplicate(a));
                    yield return new(D("remove"), () => { ClosePanel(); Change(Script.Remove(a.Id), draft.Selected); });
                }
                if (store.Scripts.Any(s => s.Id == Script.Id)) yield return new(D("delete"), () => Open(DirectorPanel.Delete));
                break;
            case DirectorPanel.Delete:
                panelTitle = D("delete");
                panelNote = Script.Name;
                yield return new(T("nav.back"), ClosePanel);
                yield return new(D("confirm-delete"), Delete);
                break;
            case DirectorPanel.Discard:
                panelTitle = D("discard");
                panelNote = Script.Name;
                yield return new(T("nav.back"), ClosePanel);
                if (draft.Pending is { } next) yield return new(D("confirm-discard"), () => SwitchTo(next));
                break;
            case DirectorPanel.Save or DirectorPanel.SaveAs:
                panelTitle = D(Panel == DirectorPanel.Save ? "save" : "save-as");
                panelNote = D("library-tip");
                yield return new(D("save"), CommitTitle);
                break;
            case DirectorPanel.Add:
                panelTitle = D("add");
                panelNote = D("search-tip");
                foreach (var row in results.Skip(draft.Offset).Take(PanelRows))
                {
                    var entry = row.Event!;
                    string text = row.DisplayTitle + GalleryDrawing.TextSeparator + row.Characters
                        + GalleryDrawing.TextSeparator + row.Location + "  #" + entry.EventId;
                    yield return new(text, () =>
                    {
                        draft.Selected = Script.Acts.Length;
                        Change(Script.Add(DirectorAct.Create(row.Identity)));
                        Notify(D("added", new { count = Script.Acts.Length }));
                    }, text + "\n" + entry.AssetName);
                }
                break;
            case DirectorPanel.Settings:
                panelTitle = D("settings");
                panelNote = D("cinema-tip");
                yield return new(D("wedding"), () => Change(Script with { Wedding = !Script.Wedding }), Active: Script.Wedding);
                yield return new(D("manual"), () => Change(Script with { Fallback = DirectorFallback.Manual }),
                    Active: Script.Fallback == DirectorFallback.Manual);
                yield return new(D("original"), () => Change(Script with { Fallback = DirectorFallback.OriginalOrFirst }),
                    D("original-tip"), Script.Fallback == DirectorFallback.OriginalOrFirst);
                yield return new(D("all-prompts"), () => { draft.AllQuestions = !draft.AllQuestions; Refresh(FocusId); },
                    Active: draft.AllQuestions);
                yield return new(D("reset-presets"), () =>
                {
                    ClosePanel();
                    Change(Script with { Acts = Script.Acts.Select(a => a with { VersionKey = null, Choices = [] }).ToArray() });
                });
                break;
            case DirectorPanel.Version or DirectorPanel.Extra:
                panelTitle = D(Panel == DirectorPanel.Version ? "version" : "extra");
                panelNote = D("version-tip");
                yield return new(D("follow"), () => Version(null), Active: Act?.VersionKey == null);
                if (Node == null) break;
                foreach (var version in Node.Choices.Versions)
                    yield return new(VersionLabel(version), () => Version(version), version.Fork?.RequiredId,
                        Act!.VersionKey == version.Key);
                break;
            case DirectorPanel.Questions:
                panelTitle = D("questions");
                panelNote = D("prompt-tip");
                if (Node == null) break;
                yield return new(D(draft.AllQuestions ? "key-only" : "all-prompts"), () =>
                {
                    draft.AllQuestions = !draft.AllQuestions;
                    draft.Offset = 0;
                    Refresh(ItemBase);
                });
                var all = Node.Choices.Prompts;
                bool hasKeys = all.Any(p => p.Impact != DirectorImpact.Ordinary);
                foreach (var q in all.Where(p => !hasKeys || draft.AllQuestions || p.Impact != DirectorImpact.Ordinary))
                {
                    string lead = D(q.Impact switch { DirectorImpact.Later => "later", DirectorImpact.Local => "local", _ => "minor" });
                    var selected = Act!.Choices.FirstOrDefault(c => c.Prompt == q.Key);
                    string answer = selected == null ? D("ask") : q.Valid(selected) ? q.Options[selected.Option].Text : D("stale");
                    string prompt = q.Text.Length > 0 ? q.Text : string.Join(" / ", q.Options.Select(o => o.Text));
                    yield return new(lead + "   " + answer + GalleryDrawing.TextSeparator + prompt,
                        () => PromptFor(q), prompt + "\n" + answer, selected != null && q.Valid(selected));
                }
                break;
            case DirectorPanel.Answers:
                panelTitle = D("questions");
                var promptForAct = Node?.Choices.Prompts.FirstOrDefault(q => q.Key == draft.PromptKey);
                if (promptForAct == null) { panelNote = D("stale"); break; }
                panelNote = promptForAct.Text;
                var set = Act!.Choices.FirstOrDefault(c => promptForAct.Valid(c));
                yield return new(D("ask"), () => SetAnswer(promptForAct, null), Active: set == null);
                int original = promptForAct.Original(Game1.player.dialogueQuestionsAnswered.ToHashSet(StringComparer.Ordinal),
                    Game1.player.mailReceived.ToHashSet(StringComparer.Ordinal));
                for (int i = 0; i < promptForAct.Options.Length; i++)
                {
                    int index = i;
                    DirectorOption option = promptForAct.Options[i];
                    string label = $"{i + 1}. {option.Text}" + (option.Friendship is int points && points != 0 ? $" ({points:+0;-0})" : "")
                        + (i == original ? GalleryDrawing.TextSeparator + D("prior") : "");
                    yield return new(label, () => SetAnswer(promptForAct, index), label, set?.Option == i);
                }
                break;
        }
    }

    private void BuildOverlay()
    {
        overlay.Clear();
        if (Panel == DirectorPanel.Book) return;
        panelTitle = panelNote = "";
        var items = Items().ToArray();
        panelCount = Panel == DirectorPanel.Add ? results.Length : items.Length;
        draft.Offset = Math.Clamp(draft.Offset, 0, Math.Max(0, (panelCount - 1) / PanelRows * PanelRows));
        if (HasInput)
        {
            var slot = InputSlot;
            if (Panel == DirectorPanel.Add)
            {
                slot.Width -= 218;
                overlay.Add(new(302, new(slot.Right + 12, slot.Y, 206, 54),
                    D(state.KindFilter switch { StoryKind.Heart => "heart", StoryKind.Ordinary => "ordinary", _ => "any-kind" }), () =>
                    {
                        state.KindFilter = state.KindFilter switch { StoryKind.Heart => StoryKind.Ordinary, StoryKind.Ordinary => null, _ => StoryKind.Heart };
                        draft.Offset = 0;
                        Search();
                        Refresh(302);
                    }, Skin.Wood, null, false));
            }
            var area = GalleryUiSkin.SearchTextBounds(slot);
            input.X = area.X - 12;
            input.Y = area.Y;
            input.Width = area.Width + 12;
            input.Height = area.Height;
            overlay.Add(new(301, slot, "", () => GalleryTextBox.SelectForInput(input), Skin.Input, null, false));
        }
        int place = 0;
        foreach (var item in items.Skip(Panel == DirectorPanel.Add ? 0 : draft.Offset).Take(PanelRows))
        {
            overlay.Add(new(ItemBase + place, new(378, 252 + place * 62, 916, 54),
                item.Text, item.Click, Skin.List, item.Info ?? item.Text, item.Active));
            place++;
        }
        overlay.Add(new(300, new(378, 738, 193, 52), T("nav.back"), HandleControllerBack, Skin.Wood, null, false));
        if (panelCount > PanelRows)
        {
            overlay.Add(new(303, new(1010, 738, 53, 52), "", draft.Offset > 0 ? () => Page(-1) : null, Skin.Prev, null, false));
            overlay.Add(new(304, new(1240, 738, 53, 52), "", draft.Offset + PanelRows < panelCount ? () => Page(1) : null, Skin.Next, null, false));
        }
    }
}
