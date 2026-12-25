# Stardew Gallery 2.15.1 · 沉浸式电影放映 / Cinema presentation

> 2026-12-25 · [下载 / Download](https://github.com/StardewGallery/StardewGallery/releases/download/v2.15.1/StardewGallery-2.15.1-Nexus.zip) · [English](#english)

## 中文

从 2.14.0 升级后，打开导演模式，编排剧本并选好回答，就能以正常速度连续观赏。默认 2.39∶1 画幅配合电影字幕、可淡出的控制栏和幕间章节卡。普通单幕保留经典外观，日常对话不变。

**安装与更新**　下载 `StardewGallery-2.15.1-Nexus.zip`。需要 Stardew Valley 1.6.15+ 和 SMAPI 4.5.2+。退出游戏，解压安装包，将其中的 `StardewGallery` 文件夹合并到 `Mods` 下的原目录。保留 `config.json`、`event-photos/` 和整个 `user-data/`，包括导演剧本 `director-scripts.json`。无需重置配置。

**按 1× 连续放映**　在 GMCM → Stardew Gallery 打开“自动继续普通对话”，就能以 1×、2× 或 4× 播放单幕和互动连播。升级沿用原设置，新安装默认关闭。自动影院始终自动翻页。导演模式默认使用影院，单幕默认经典，两者可分别更改。

**提前选好回答**　在导演手账中设置并保存“预选回答”。互动连播和自动影院都会执行有效的预选，不受普通对话开关影响。高亮约 0.8 秒后，画廊将选择交给原游戏处理。此时可以点选、滚动或用方向键接管。互动连播遇到未预选的问题就会等待。自动影院对普通问题按放映设置处理。关键问题没有预选、题目已改变或选项无法核实时，画廊会说明原因并等你决定。

**字幕节奏**　在“沉浸式电影放映 → 字幕动画与阅读”中选择整句淡入、整句显示、逐词或逐字。默认淡入 120 毫秒，自动阅读结束时淡出 80 毫秒，4× 时省去淡入淡出。长句分段，确认一次推进一步。位置和字号默认自动适配。单人默认只显示台词，多人默认显示头像。

**双语字幕**　沿用 BilingualText 2.5.0 的语言组合。游戏当前语言优先放在上行，每种语言占一行。阅读时间取较慢一行并默认加 15%。只有一条可靠文本时显示单行。不联网翻译。

**主题与配色**　在四套主题中选择一套，切换预览场景，再进入“高级配色”查看 18 项色块、色值、继承状态和效果。点击名称，取消“跟随主题”即可调节 RGB。重新勾选可恢复单项。恢复全部配色前可先看效果，保存前可撤销。取消设置会放弃未保存的影院修改。

**镜头与气泡**　Cinematic Events 继续负责运镜。画廊会过滤镜头缩放引起的 1–2 像素变化。使用 Cinematic Events 时建议停用 Event Black Bars，避免透视画面出现倾斜黑边。极宽屏上仍可能看到 Cinematic Events 自带的黑边。使用 Dialogue UI Unboxed 时建议停用 Dialogue Box Redesign，避免两套对白界面同时绘制。关闭“影院字幕与选项”即可沿用气泡或原版对话。

画廊只支持单人回放。备份、禁存和恢复保护继续生效，但不能撤销任意第三方文件写入或私有状态。

## English

Coming from 2.14.0? Arrange a show in Director mode, save your answers and watch at normal speed. Director shows now use a 2.39∶1 frame, cinematic captions, fading controls and chapter cards. Single replays keep their classic interface by default. Daily dialogue stays unchanged.

**Install or update.** Download `StardewGallery-2.15.1-Nexus.zip` from Assets. Requires Stardew Valley 1.6.15+ and SMAPI 4.5.2+. Exit the game and extract the ZIP into `Mods`, merging the `StardewGallery` folder with your existing installation. Keep `config.json`, `event-photos/` and the entire `user-data/` folder, including `director-scripts.json`. No configuration reset is needed.

**Watch at 1×.** Enable “Auto-advance normal dialogue” in GMCM → Stardew Gallery for single scenes and Interactive shows at 1×, 2× or 4×. Upgrades preserve this preference. It defaults to off on fresh installs. Cinema mode always advances. Director shows use cinema presentation by default, while single scenes keep their classic look.

**Save answers in advance.** Both Director modes honor verified presets independently of dialogue auto-advance. The selected answer stays highlighted for about 0.8 seconds before the game receives it. Click, scroll or use directional controls to take over. Interactive shows wait on questions without a preset. Cinema applies your playback setting to ordinary questions. Missing key choices, changed prompts and unverified rows wait for your input.

**Set the pace.** Under Cinema presentation → Subtitle animation and pacing, choose a full-line fade, instant text, word groups or a typewriter effect. The default 120 ms fade-in and 80 ms automatic fade-out are skipped at 4×. Long lines advance in segments. Size and placement adapt automatically. A lone speaker has no marker by default. Multiple speakers use portraits.

**Bilingual captions.** BilingualText 2.5.0 selects the language pair. The game language comes first when available. Each language gets a single line. The slower line determines the shared reading time, with a default 15% allowance. A missing translation leaves one line. Translation stays offline.

**Edit colors.** Preview any of four themes, then open advanced colors to inspect 18 swatches, hex values, inheritance and samples. Select a channel and turn off theme inheritance to edit RGB. Re-enable it to reset just that channel. You can undo a full color reset before saving. Cancel discards unsaved cinema changes.

**Camera and dialogue compatibility.** Cinematic Events controls camera movement. Gallery filters rounding changes of one or two pixels. Disable Event Black Bars when using Cinematic Events to prevent tilted bars. The camera mod’s own bars can still appear on ultrawide screens. To use Dialogue UI Unboxed, disable Dialogue Box Redesign to avoid conflicting dialogue overlays. Turn off cinema subtitles and choices to keep the existing dialogue interface.

Replays remain single-player only. Backup, save blocking and restoration protections cannot reverse arbitrary third-party file writes or private state changes.

[影院设置 / Cinema settings](CINEMA_PRESENTATION_DESIGN.md) · [更新日志 / Changelog](../CHANGELOG.md) · [验收记录 / Validation](RELEASE_2.15.1_ACCEPTANCE.md)
