# Stardew Gallery 2.13.0

2026-12-04 发布。需求依据：[REQUIREMENTS.md](REQUIREMENTS.md)。

## 中文

### 核心新特性

手账八音盒支持试听并查找同曲目剧情。时光编年史记录自然触发的剧情日期。当初选择墨水印章显示已探索的分支，好感提示可在 GMCM 中开关。纪念照片可导出为 1200×896 拍立得手账卡片，配红皮包角与火漆章，保存在 `event-photos/exports/`。

相册新增四季 A/B 双套共 24 幅 96×68 景窗。GMCM 的景窗轮换支持角色亲和、每日随机、自然、节庆和自定义模式。点击右上角预览，右键锁定。手柄用扳机预览、Y 锁定。图钉跨存档保存在 `user-data/scenic-pins.json`。

将非隔行 PNG（96×68、192×136 或 384×272）放入 `user-data/custom-backdrops/{Spring|Summer|Fall|Winter}/`。可用单图，或同名前缀加 -Day、-Dusk、-Night。Content Patcher 内容包可用 EditData 编辑 `Mods/Ayulog.StardewGallery/BackdropsManifest`，以唯一键填写 Season、DisplayName 和昼夜贴图资产名 DayAsset、DuskAsset、NightAsset，可选填 PreferredVillagers。

### 更新说明

保留 config.json、event-photos 和 user-data。12 种语言各有 685 个翻译键。

## English

### Highlights

Preview music in the journal music box and find other stories with the same track. The chronicle records dates for naturally triggered stories. Ink stamps mark explored choices, with optional friendship hints in GMCM. Export keepsake photos as 1200×896 Polaroid journal cards with leather corners and a wax seal to `event-photos/exports/`.

The album includes 24 native 96×68 backdrops across two seasonal suites. Choose affinity, daily random, nature, festival or custom scenery in GMCM. Click the upper-right corner to preview and right-click to pin, or use the controller triggers and Y. Pins are shared across saves in `user-data/scenic-pins.json`.

Place a non-interlaced PNG (96×68, 192×136 or 384×272) in `user-data/custom-backdrops/{Spring|Summer|Fall|Winter}/`. Use a single image or a shared stem with `-Day`, `-Dusk` and `-Night`. Content Patcher packs can use `EditData` on `Mods/Ayulog.StardewGallery/BackdropsManifest` with a unique key, `Season`, `DisplayName`, texture asset names (`DayAsset`, `DuskAsset`, `NightAsset`) and optional `PreferredVillagers`.

### Updating

Preserve config.json, event-photos and user-data. Each of the 12 locales includes 685 keys.
