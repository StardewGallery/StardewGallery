using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewValley;

namespace StardewGallery;

internal sealed partial class ModEntry
{
    private void RegisterCinemaConfig(IGenericModConfigMenuApi api)
    {
        const string root = "cinema", colors = "cinema-colors";
        var pages = Helper.ModRegistry.GetApi<ICinemaConfigPages>("spacechase0.GenericModConfigMenu");
        var changes = new Dictionary<string, Action<CinemaSettings, object>>();
        var palette = new CinemaPaletteDraft(Config);
        var commit = new List<Action<CinemaSettings, CinemaSettings>>();
        CinemaSettings Draft() => pages == null ? Config : palette.Values;
        CinemaPaint? swatches = null;
        void Discard()
        {
            palette.Load(Config);
            swatches = null;
        }
        void Save()
        {
            foreach (var write in commit) write(Draft(), Config);
            Config.CinemaColors = new(Draft().CinemaColors);
        }
        string scene = "Single";
        bool multiple = true;
        string L(string key) => Helper.Translation.Get("cinema." + key);
        string Value(string v) => v is "16:9" or "1.85" or "2.00" or "2.20" or "2.35" or "2.39"
            ? v == "16:9" ? v : v + ":1" : L("value." + v);
        void Bool(string key, Func<CinemaSettings, bool> get, Action<CinemaSettings, bool> set, string? tip = null)
        {
            string field = "cinema." + key;
            commit.Add((source, target) => set(target, get(source)));
            changes[field] = (s, value) => set(s, (bool)value);
            api.AddBoolOption(ModManifest, () => get(Draft()), x => { if (pages == null) set(Config, x); }, () => L(key),
                tip == null ? null : () => L(tip), field);
        }
        void Choice(string key, string[] options, Func<CinemaSettings, string> get, Action<CinemaSettings, string> set, string? tip = null)
        {
            string field = "cinema." + key;
            commit.Add((source, target) => set(target, get(source)));
            changes[field] = (s, value) => set(s, (string)value);
            api.AddTextOption(ModManifest, () => get(Draft()), x => { if (pages == null) set(Config, x); }, () => L(key),
                tip == null ? null : () => L(tip), options, Value, field);
        }
        void Slider(string key, Func<CinemaSettings, float> get, Action<CinemaSettings, float> set, float min, float max,
            float step, Func<float, string> format)
        {
            string field = "cinema." + key;
            commit.Add((source, target) => set(target, get(source)));
            changes[field] = (s, value) => set(s, Convert.ToSingle(value));
            api.AddNumberOption(ModManifest, () => get(Draft()), x => { if (pages == null) set(Config, x); }, () => L(key),
                null, min, max, step, format, field);
        }

        void Preview(string id)
        {
            if (pages == null) return;
            string field = "cinema.sample." + id;
            changes[field] = (_, value) => scene = (string)value;
            api.AddTextOption(ModManifest, () => scene, _ => { }, () => L("preview"),
                null, ["Single", "Double", "Small", "Choices", "Chapter", "Controls"], Value, field);
            changes[field + ".multi"] = (_, value) => multiple = (bool)value;
            api.AddBoolOption(ModManifest, () => multiple, _ => { }, () => L("preview-many"), fieldId: field + ".multi");
            pages.AddComplexOption(ModManifest, () => "", (batch, pos) =>
            {
                try { DrawCinemaPreview(batch, pos, Draft(), scene, multiple, animate: id == "motion"); }
                catch (Exception ex) { Monitor.LogOnce($"[Cinema] Preview: {ex.GetType().Name}", LogLevel.Warn); }
            }, beforeMenuClosed: Discard, height: () => 228, fieldId: "cinema.preview." + id);
        }

        pages?.AddSectionTitle(ModManifest, () => L("title"));
        pages?.AddComplexOption(ModManifest, () => "", (_, _) => { }, beforeSave: Save,
            afterSave: Discard, afterReset: Discard, beforeMenuClosed: Discard, height: () => 1, fieldId: "cinema.commit");
        Bool("director", s => s.DirectorCinemaEnabled, (s, x) => s.DirectorCinemaEnabled = x, "director-tip");
        Bool("single", s => s.SingleReplayCinemaEnabled, (s, x) => s.SingleReplayCinemaEnabled = x);
        Bool("dialogue", s => s.CinemaDialogueEnabled, (s, x) => s.CinemaDialogueEnabled = x, "dialogue-tip");
        pages?.AddPageLink(ModManifest, root, () => L("layout"));
        pages?.AddPageLink(ModManifest, "cinema-motion", () => L("motion"));
        pages?.AddPageLink(ModManifest, "cinema-actors", () => L("actors"));
        pages?.AddPageLink(ModManifest, colors, () => L("palette"));
        pages?.AddPageLink(ModManifest, "cinema-camera", () => L("camera"));
        pages?.AddPage(ModManifest, root, () => L("layout"));
        Preview(root);
        Bool("bars", s => s.CinemaBars, (s, x) => s.CinemaBars = x, "bars-tip");
        Choice("aspect", CinemaSettings.Ratios, s => s.CinemaAspectRatio, (s, x) => s.CinemaAspectRatio = x);
        Slider("ratio", s => s.CinemaCustomRatio, (s, x) => s.CinemaCustomRatio = x, 1.33f, 3, .01f, x => x.ToString("0.00") + ":1");
        Slider("percent", s => s.CinemaBarHeightPercent, (s, x) => s.CinemaBarHeightPercent = (int)x, 0, 20, 1, x => $"{x:0}%");
        Bool("fade", s => s.CinemaFadeHud, (s, x) => s.CinemaFadeHud = x);
        Bool("bilingual", s => s.CinemaBilingual, (s, x) => s.CinemaBilingual = x, "bilingual-tip");
        Choice("position", CinemaSettings.Positions, s => s.CinemaSubtitlePosition, (s, x) => s.CinemaSubtitlePosition = x);
        Bool("auto", s => s.CinemaAutoSize, (s, x) => s.CinemaAutoSize = x, "auto-tip");
        Slider("size", s => s.CinemaSubtitleScale, (s, x) => s.CinemaSubtitleScale = (int)x, 80, 140, 5, x => $"{x:0}%");
        pages?.AddPage(ModManifest, "cinema-motion", () => L("motion"));
        Preview("motion");
        Choice("animation", CinemaSettings.Animations, s => s.CinemaAnimation, (s, x) => s.CinemaAnimation = x);
        Slider("in", s => s.CinemaFadeInMs, (s, x) => s.CinemaFadeInMs = (int)x, 0, 500, 10, x => $"{x:0} ms");
        Slider("out", s => s.CinemaFadeOutMs, (s, x) => s.CinemaFadeOutMs = (int)x, 0, 300, 10, x => $"{x:0} ms");
        Slider("reading", s => s.CinemaReadingSpeed, (s, x) => s.CinemaReadingSpeed = (int)x, 50, 200, 5, x => $"{x:0}%");
        Slider("extra", s => s.CinemaBilingualExtra, (s, x) => s.CinemaBilingualExtra = (int)x, 0, 50, 5, x => $"{x:0}%");
        Bool("hold", s => s.CinemaKeepPortrait, (s, x) => s.CinemaKeepPortrait = x);

        pages?.AddPage(ModManifest, "cinema-camera", () => L("camera"));
        if (pages != null)
        {
            bool camera = Helper.ModRegistry.IsLoaded("ACharles.CinematicEvents");
            bool bars = Helper.ModRegistry.IsLoaded("GZhynko.EventBlackBars");
            bool redesign = Helper.ModRegistry.IsLoaded("GZhynko.DialogueBoxRedesign");
            pages.AddSectionTitle(ModManifest, () => "Cinematic Events  ·  " + Helper.Translation.Get(camera ? "common.yes" : "common.no"));
            pages.AddComplexOption(ModManifest, () => L("stable"), (batch, pos) =>
            {
                string info = camera && bars ? L("bars-conflict") : L("camera-tip");
                if (redesign && Helper.ModRegistry.IsLoaded("ACharles.DialogueUnboxed")) info += "  " + L("dialogue-conflict");
                DrawConfigNote(batch, pos, info, camera && bars, 148);
            }, beforeMenuClosed: Discard, height: () => 156, fieldId: "cinema.compat");
        }
        Bool("buffer", s => s.CinemaCameraBuffer, (s, x) => s.CinemaCameraBuffer = x);
        Slider("buffer-ms", s => s.CinemaCameraBufferMs, (s, x) => s.CinemaCameraBufferMs = (int)x, 0, 1000, 50, x => $"{x:0} ms");

        pages?.AddPage(ModManifest, "cinema-actors", () => L("actors"));
        Preview("actors");
        Choice("solo", CinemaSettings.Modes, s => s.CinemaSingleSpeaker, (s, x) => s.CinemaSingleSpeaker = x);
        Choice("solo-detail", CinemaSettings.Markers, s => s.CinemaSingleCustom, (s, x) => s.CinemaSingleCustom = x, "custom-tip");
        Choice("multi", CinemaSettings.Modes, s => s.CinemaMultipleSpeakers, (s, x) => s.CinemaMultipleSpeakers = x);
        Choice("multi-detail", CinemaSettings.Markers, s => s.CinemaMultipleCustom, (s, x) => s.CinemaMultipleCustom = x, "custom-tip");
        Choice("portrait", CinemaSettings.Sizes, s => s.CinemaPortraitSize, (s, x) => s.CinemaPortraitSize = x);

        pages?.AddPage(ModManifest, colors, () => L("palette"));
        Preview(colors);
        Choice("theme", CinemaSettings.Themes, s => s.CinemaTheme, (s, x) => s.CinemaTheme = x);
        Slider("opacity", s => s.CinemaBackdropOpacity, (s, x) => s.CinemaBackdropOpacity = x, .4f, .95f, .01f, x => $"{x * 100:0}%");
        Bool("outline", s => s.CinemaOutlineText, (s, x) => s.CinemaOutlineText = x);
        Slider("stroke", s => s.CinemaOutlineWidth, (s, x) => s.CinemaOutlineWidth = (int)x, 1, 3, 1, x => $"{x:0} px");
        if (pages == null) return; // Older GMCM versions can still edit common options and use JSON overrides.
        const string advanced = "cinema-advanced";
        pages.AddPageLink(ModManifest, advanced, () => $"{L("advanced")}  ({palette.Count}/18)");
        pages.AddPage(ModManifest, advanced, () => L("advanced"));
        pages.AddPageLink(ModManifest, colors, () => "‹ " + L("palette"));
        api.AddBoolOption(ModManifest, () => palette.Clearing, _ => { }, () => L("clear"), () => L("clear-tip"), "cinema.clear");
        changes["cinema.clear"] = (_, value) => palette.Clear((bool)value);
        foreach (var (label, start, count) in new[] { ("captions", 0, 6), ("value.Choices", 6, 5),
            ("value.Chapter", 11, 5), ("value.Controls", 16, 2) })
        {
            pages.AddSectionTitle(ModManifest, () => L(label));
            for (int i = start; i < start + count; i++)
            {
                string channel = CinemaColors.Fields[i];
                pages.AddPageLink(ModManifest, "cinema-edit-" + channel, () => L("color." + channel) + "  ›");
                Swatch(channel, false);
            }
        }
        foreach (string channel in CinemaColors.Fields)
        {
            string id = "cinema-edit-" + channel;
            pages.AddPage(ModManifest, id, () => L("color." + channel));
            pages.AddPageLink(ModManifest, advanced, () => "‹ " + L("advanced"));
            Swatch(channel, true);
            api.AddBoolOption(ModManifest, () => !palette.IsCustom(channel), _ => { },
                () => L("inherit"), () => L("inherit-tip"), id + ".inherit");
            changes[id + ".inherit"] = (_, value) => palette.Inherit(channel, (bool)value);
            foreach (var (name, shift) in new[] { ("R", 16), ("G", 8), ("B", 0) })
            {
                string field = id + "." + name;
                api.AddNumberOption(ModManifest, () => palette.Edited(channel) >> shift & 255, _ => { },
                    () => name, () => L("inherit-tip"), 0, 255, 1, x => $"{x:0}", field);
                changes[field] = (_, value) => palette.Adjust(channel, shift, Convert.ToInt32(value));
            }
            int index = Array.IndexOf(CinemaColors.Fields, channel);
            pages.AddComplexOption(ModManifest, () => "", (b, pos) =>
            {
                try
                {
                    DrawCinemaPreview(b, pos, Draft(), index < 6 ? "Double" : index < 11 ? "Choices"
                        : index < 16 ? "Chapter" : "Controls", true, true);
                }
                catch (Exception ex) { Monitor.LogOnce($"[Cinema] Color preview: {ex.GetType().Name}", LogLevel.Warn); }
            }, height: () => 228, fieldId: id + ".sample");
        }
        pages.OnFieldChanged(ModManifest, (id, value) =>
        {
            if (!string.IsNullOrEmpty(id) && changes.TryGetValue(id, out var change))
            {
                change(Draft(), value);
                swatches = null;
            }
        });

        void Swatch(string key, bool editor)
        {
            pages.AddComplexOption(ModManifest, () => editor ? L("color." + key) : "", (batch, pos) =>
            {
                var paint = swatches ??= new CinemaPaint(Draft());
                Color color = paint[key];
                int rgb = color.R << 16 | color.G << 8 | color.B;
                // GMCM puts a native page link on its own row. Keep the swatch below that
                // label, and use the other column to show the color in context.
                int room = Math.Clamp(Game1.uiViewport.Width / 2 - 100, 230, 508);
                if (!editor && pos.X - room >= 20)
                {
                    DrawColorSample(batch, paint, key, new Rectangle((int)pos.X, (int)pos.Y, room, 40));
                    pos.X -= room;
                }
                bool invalid = !string.IsNullOrWhiteSpace(Draft().CinemaColors.GetValueOrDefault(key)) && !palette.IsCustom(key);
                var rect = new Rectangle((int)pos.X, (int)pos.Y + 5, 54, 30);
                CinemaPaint.Fill(batch, rect, Game1.textColor);
                rect.Inflate(-2, -2);
                CinemaPaint.Fill(batch, rect, color);
                string mode = L(invalid ? "invalid" : palette.IsCustom(key) ? "value.Custom" : "inherit");
                DrawConfigNote(batch, pos + new Vector2(66, 0), $"#{rgb:X6}   {mode}", invalid, 40, 66);
            }, beforeMenuOpened: editor ? () => palette.Start(key) : null,
                beforeMenuClosed: Discard, height: () => 42, fieldId: "cinema.swatch." + (editor ? "edit." : "") + key);
        }
    }

    private void DrawColorSample(SpriteBatch b, CinemaPaint paint, string key, Rectangle area)
    {
        bool choice = key is "Choice" or "Selected" or "ChoiceText" or "Focus" or "Prompt";
        bool caption = key is "Text" or "Translation" or "Name" or "Outline" or "Backdrop" or "PortraitBorder";
        string background = caption ? "Backdrop" : choice ? key is "Focus" or "Selected" ? "Selected" : "Choice" : "Card";
        CinemaPaint.Pill(b, area, paint[background]);
        if (key is "Focus" or "PortraitBorder")
            CinemaPaint.Fill(b, new(area.X + 16, area.Y + 7, 4, area.Height - 14), paint[key]);
        if (key == "Line")
        {
            CinemaPaint.Fill(b, new(area.X + 28, area.Center.Y, area.Width - 56, 2), paint[key]);
            return;
        }
        string text = key switch
        {
            "Name" or "Title" or "Card" => NPC.GetDisplayName("Leah"),
            "Translation" => LocalizedContentManager.CurrentLanguageCode == LocalizedContentManager.LanguageCode.en
                ? "Le soleil se couche." : "The sun is setting.",
            "Act" => Helper.Translation.Get("director.act", new { number = "1 / 3" }),
            "Control" or "Hover" => Helper.Translation.Get("director.next"),
            "Tip" => Helper.Translation.Get("director.card-tip"),
            "Prompt" => Helper.Translation.Get("director.prior"),
            _ => Helper.Translation.Get(choice ? "director.art-show" : "cinema.sample")
        };
        string foreground = key switch
        {
            "Choice" or "Selected" or "Focus" => "ChoiceText",
            "Outline" or "Backdrop" or "PortraitBorder" => "Text",
            "Card" => "Title",
            _ => key
        };
        paint.Center(b, text, GalleryDrawing.Inset(area, 24, 3), paint[foreground], .95f, caption);
    }

    private static void DrawConfigNote(SpriteBatch b, Vector2 pos, string label, bool warning, int height, int inset = 0)
    {
        int width = Math.Clamp(Game1.uiViewport.Width / 2 - 100, 230, 508) - inset;
        if (height > 42) label = GalleryDrawing.ParseTextSafe(label, Game1.smallFont, width);
        Vector2 size = GalleryDrawing.MeasureStringSafe(Game1.smallFont, label);
        float zoom = Math.Min(1f, Math.Min(width / Math.Max(1, size.X), height / Math.Max(1, size.Y)));
        b.DrawString(Game1.smallFont, GalleryDrawing.SanitizeForFont(Game1.smallFont, label),
            pos + new Vector2(0, (height - size.Y * zoom) / 2), warning ? Color.DarkRed : Game1.textColor,
            0, Vector2.Zero, zoom, SpriteEffects.None, 0);
    }

    private void DrawCinemaPreview(SpriteBatch b, Vector2 pos, CinemaSettings settings, string scene, bool multiple, bool sampleColors = false, bool animate = false)
    {
        int w = Math.Clamp(Game1.uiViewport.Width / 2 - 100, 230, 508);
        var output = Game1.graphics.GraphicsDevice.PresentationParameters;
        var frame = CinemaViewport.Resolve(settings, Game1.uiViewport.Width, Game1.uiViewport.Height,
            output.BackBufferWidth, output.BackBufferHeight, Game1.options.uiScale,
            Game1.game1.uiScreen?.Width ?? 0, Game1.game1.uiScreen?.Height ?? 0);
        if (frame.Width <= 0 || frame.Height <= 0) return;
        float pixel = Math.Min(w / (float)frame.Width, 208f / frame.Height);
        var box = new Rectangle((int)pos.X, (int)pos.Y + 4,
            (int)Math.Round(frame.Width * pixel), (int)Math.Round(frame.Height * pixel));
        box.Y += (208 - box.Height) / 2;
        box.X += (w - box.Width) / 2;
        var paint = new CinemaPaint(settings);
        // Use the left column for a readable detail, keeping the full-frame preview to scale.
        var detail = new Rectangle((int)pos.X - w, (int)pos.Y + 4, w - 18, 208);
        if (detail.Left >= 20)
        {
            var panel = new Rectangle(detail.X, detail.Y + 8, detail.Width, detail.Height - 16);
            CinemaPaint.Fill(b, panel, paint["Card"]);
            CinemaPaint.SoftLight(b, panel, paint["Line"] * .12f);
            string label = Helper.Translation.Get("cinema.value." + scene);
            paint.Center(b, label, new(panel.X + 8, panel.Top + 10, panel.Width - 16, 35), paint["Act"], .95f);
            int sampleBar = scene == "Small" && settings.CinemaBars ? 8 : frame.Bar;
            string ratio = sampleBar > 0
                ? $"{frame.Width / (float)Math.Max(1, frame.Height - 2 * sampleBar):0.00}∶1" : $"{frame.Width} × {frame.Height}";
            paint.Center(b, $"{ratio}    ·    {sampleBar} px", new(panel.X + 6, panel.Bottom - 42, panel.Width - 12, 32),
                paint["Tip"], .82f);
            var sample = new Rectangle(panel.X + 12, panel.Top + 51, panel.Width - 24, 90);
            if (scene == "Chapter")
                paint.Center(b, NPC.GetDisplayName("Leah"), sample, paint["Title"], 1.18f);
            else if (scene == "Controls")
            {
                paint.Center(b, Helper.Translation.Get("director.interactive"),
                    new(sample.X, sample.Y, sample.Width, 46), paint["Control"], .96f);
                paint.Center(b, Helper.Translation.Get("director.to-cinema"),
                    new(sample.X, sample.Y + 46, sample.Width, 40), paint["Hover"], .9f);
            }
            else if (scene == "Choices")
            {
                var row = new Rectangle(sample.Left, sample.Center.Y - 26, sample.Width, 52);
                paint.Capsule(b, row, true);
                paint.Center(b, Helper.Translation.Get("director.art-show"), GalleryDrawing.Inset(row, 22, 4), paint["ChoiceText"]);
            }
        }
        string text = Helper.Translation.Get("cinema.sample");
        string actor = NPC.GetDisplayName("Leah");
        if (scene == "Chapter")
        {
            DrawCinemaCard(b, paint, box, Helper.Translation.Get("director.act", new { number = "1 / 3" }),
                actor, Helper.Translation.Get("director.card-tip"), null, 1);
            return;
        }
        CinemaPaint.Fill(b, box, new Color(40, 63, 64));
        CinemaPaint.SoftLight(b, box, new Color(161, 119, 65) * .75f);
        int logicalBar = scene == "Small" && settings.CinemaBars ? 8 : frame.Bar;
        int bar = (int)Math.Round(logicalBar * pixel);
        CinemaPaint.Fill(b, new(box.X, box.Top, box.Width, bar), Color.Black);
        CinemaPaint.Fill(b, new(box.X, box.Bottom - bar, box.Width, bar), Color.Black);
        if (scene == "Controls")
        {
            paint.Center(b, "1 / 3", new(box.Left + 6, box.Top + 2, box.Width / 6, 30), paint["Act"], .75f);
            paint.Center(b, Helper.Translation.Get("director.next"), new(box.Left + box.Width / 4, box.Top + 2, box.Width / 3, 30),
                paint["Control"], .75f);
            paint.Center(b, "1×", new(box.Right - 60, box.Top + 2, 55, 30), paint["Hover"], .85f);
            return;
        }
        if (scene == "Choices")
        {
            int rowHeight = Math.Min(46, box.Height / 4);
            paint.Center(b, Helper.Translation.Get("director.prior"), new(box.X, box.Center.Y - rowHeight, box.Width, rowHeight - 2),
                paint["Prompt"], .7f);
            for (int i = 0; i < 2; i++)
            {
                var row = new Rectangle(box.X + 19, box.Center.Y + i * rowHeight, box.Width - 38, rowHeight - 4);
                paint.Capsule(b, row, i == 0);
                paint.Center(b, Helper.Translation.Get(i == 0 ? "director.art-show" : "director.art-web"),
                    GalleryDrawing.Inset(row, 10, 4), paint["ChoiceText"], .85f);
            }
            return;
        }
        var marker = sampleColors ? (Portrait: true, Name: true) : settings.Speaker(multiple);
        var image = marker.Portrait ? CinemaPortrait.Native(Helper.GameContent.Load<Texture2D>("Portraits/Leah"), 0) : null;
        var tracks = new CinemaTracks(text, scene == "Double" || scene == "Small" && settings.CinemaBilingual
            ? (LocalizedContentManager.CurrentLanguageCode == LocalizedContentManager.LanguageCode.en ? "Le soleil se couche." : "The sun is setting.") : null);
        var layout = new CinemaCaption(settings, new(box.X, box.Y, frame.Width, frame.Height), logicalBar,
            tracks, marker.Name ? actor : "", image != null);
        var cue = layout.Segments[0];
        var shown = cue;
        float alpha = 1;
        if (animate)
        {
            var fx = new CinemaReveal(settings, cue, null, 1);
            double hold = CinemaReading.Ticks(cue, LocalizedContentManager.CurrentLanguageCode.ToString(),
                null, settings, 1) * 1000d / 60;
            double ms = Game1.currentGameTime.TotalGameTime.TotalMilliseconds % (fx.Duration + hold + fx.FadeOut);
            shown = fx.Visible(cue, ms);
            alpha = fx.Alpha(ms);
            if (ms > fx.Duration + hold && fx.FadeOut > 0)
                alpha *= 1 - CinemaReveal.Ease((ms - fx.Duration - hold) / fx.FadeOut);
        }
        layout.Draw(b, paint, cue, shown, image, alpha, alpha, alpha, pixel);
        if (detail.Left >= 20)
        {
            // Enlarge the same cue for inspecting stroke, color, speaker marker and animation.
            int gutter = image == null ? 0 : 66;
            int left = detail.Left + 14, usable = detail.Width - gutter - 28;
            if (image != null)
                paint.Portrait(b, image, new Rectangle(left, detail.Center.Y - 27, 54, 54), alpha);
            left += gutter;
            int y = detail.Center.Y - (shown.Other == null ? 19 : 36);
            string name = marker.Name ? actor : "";
            float space = name.Length > 0 ? CinemaPaint.Width(name) + 14 : 0;
            float factor = Math.Min(1, usable / Math.Max(1, space + CinemaPaint.Width(cue.Main)));
            float x = left + (usable - (space + CinemaPaint.Width(cue.Main)) * factor) / 2f;
            if (name.Length > 0) paint.Text(b, name, x, y, factor, paint["Name"], true, alpha);
            paint.Text(b, shown.Main, x + space * factor, y, factor, paint["Text"], true, alpha);
            if (shown.Other != null)
            {
                float size = Math.Min(.85f, usable / Math.Max(1, CinemaPaint.Width(cue.Other ?? "")));
                paint.Text(b, shown.Other, left + (usable - CinemaPaint.Width(cue.Other ?? "") * size) / 2f,
                    y + 37, size, paint["Translation"], true, alpha);
            }
        }
    }
}
