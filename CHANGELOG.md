# Changelog / 更新日志

## 2.15.2 - 2026-12-26 - SMAPI update checks / SMAPI 更新检查

- 新增 Nexus Mods（52588）更新来源，保留 GitHub Releases。安装本版后，SMAPI 可同时检查两处的后续更新。画廊自身仍保持离线。
- Added Nexus Mods (52588) alongside GitHub Releases. Once you install this version, SMAPI can check both sites for future updates. Stardew Gallery itself stays offline.

## 2.15.1 - 2026-12-25 - Cinema presentation / 沉浸式电影放映

本次公开版包含 2.15.0 本地构建中的全部影院功能。 / This release includes all cinema features from the local 2.15.0 build.

- 修复单幕和互动连播在 1× 下无法自动继续的问题。两种导演模式都执行明确预选，按题检查签名、可见性和玩家接管，失效时说明原因。
- 字幕默认整句淡入，支持即时、逐词、逐字及双语同步计时。镜头缩放时保持界面稳定，Cinematic Events 换人缓冲可调。
- GMCM 新增动画、阅读节奏和镜头兼容设置。高级配色按用途分组，可预览、调整 RGB 或恢复主题色。保留原配置和导演剧本。
- Fixed 1× dialogue auto-advance for single scenes and Interactive shows. Both Director modes honor explicit presets, verify visibility and explain when manual input is needed.
- Captions now fade in together by default. Instant, word and typewriter modes are available. Bilingual lines share a reading clock. The layout stays steady during camera zooms, with an optional speaker-change delay for Cinematic Events.
- GMCM groups colors by purpose, shows effective colors and offers RGB editing, preview and theme reset. Existing settings and scripts carry over.

## 2.15.0 - 2026-12-18 - Local build / 本地构建

- 导演互动和自动连播默认使用影院外观，单幕默认经典。GMCM 分别控制入口、对白接管、画幅、自动或固定字号、两组发言者标识、主题与分项配色。
- 影院对白支持分段推进、同页双语和胶囊选项。极简顶栏、章节卡、婚礼留念和定格抓拍沿用原有回放保护。可关闭影院对白，继续使用原有气泡或游戏界面。
- Interactive and automatic Director shows now use cinema by default. Single replays keep classic presentation. GMCM offers independent switches, framing, automatic or fixed sizing, speaker markers, themes and color overrides.
- Cinema adds segmented captions, same-page bilingual pairs, response buttons, a compact control strip and chapter and wedding cards. Existing replay protections remain active. Turning cinema dialogue off restores the usual dialogue interface.

## 2.14.0 - 2026-12-17 - Director Mode & Replay Compatibility / 导演模式与回放兼容

- **电影黑边与控制栏**　修复 Cinematic Events 遮住导演按钮的问题。新增“开场隐藏剧场控制栏”，默认关闭。开启后每幕开场隐藏，鼠标移入任一组时同时显示，移开后延时淡出。单幕回放沿用右侧按钮，快捷键在隐藏时仍可用。
- **气泡与立绘**　移除会让 Dialogue UI Unboxed 停用气泡的对话绘制补丁。自动影院只确认已显示且可见的选项。回放中的 `V`、立绘按钮和分屏已移除。GMCM 可选“美化”（默认）或“原版”，只影响回放 NPC 的对话立绘。
- **Letterbox and controls**　Fixed Cinematic Events covering Director controls. An optional setting hides controls at the start of each scene. Hover over either bar to reveal both. They fade after you move away. Single replays keep the right bar. Shortcuts work while hidden.
- **Dialogue and portraits**　Removed the draw patch that disabled Dialogue UI Unboxed bubbles. Cinema only submits choices shown on screen. GMCM now offers Modded (default) and Vanilla portraits for NPC dialogue in replays. The `V` shortcut, comparison button and split view have been removed.

- **扫描诊断**　修复含剧情分支时 `catalog-latest.json` 导出失败的问题。同名分支按地点和翻译标记分别记录。写入失败时保留上一份完整报告，扫描和来源查询只在写入成功后提示文件路径。
- **Scan diagnostics**　Fixed `catalog-latest.json` export for stories with branches. Same-key branches retain their locations and translation flags. Failed writes preserve the previous report, and scan and source queries announce the file only after a successful write.

- **导演模式**　单人开启“一键解锁全部”后，从首页、相册或详情页进入双页手账。支持跟随回答的角色连播、全部路线、跨角色自由片单、单幕版本、预选回答、自动影院和多套命名剧本。普通剧情可在导演模式中独立编排。
- **连播保护**　全场共用一份快照和备份，放映前后核验存档与备份文件。幕间恢复玩家及演出环境，上一幕和重演还原相应的选择记录。扩展指令或婚后条件不足会提示风险。新增 12 种语言文本与 `--director` 隔离检查。
- **Director mode**　Enable Unlock All in single player to open the new journal from home, a character album or a story detail. Follow live choices, play all routes, mix heart and ordinary stories, select performances, preset answers and save multiple scripts. Cinema can turn pages and answer matched questions.
- **Playback protection**　The show uses one snapshot and one backup, with file verification before and after playback. Interludes restore player and scene state. Previous and Repeat rewind the session’s choices. Marriage, home and third-party effects carry warnings. Includes 12 locales and isolated `--director` checks.

- **回放安全**　在动态矿层中暂停启动回放。状态恢复失败时，仅在身份、文件清单及 SHA-256 校验全部一致时重载正式存档。否则保留备份并返回标题，保存保护持续到读档完成或回到标题。
- **玩家数据**　文件暂时不可读时，编年史和分支记录延后重试，剧照索引暂停写入。先检查 JSON 版本，保护新版文件和备份目录不可读时的收藏。恢复剧照索引时排除已归档照片，失效封面恢复默认。写入失败时清理本次临时索引。
- **偶遇与回放**　时间条件按共同可行时段计算。后台控制事件仅可在故事索引中查看。回放按目标地点的实际降雨状态处理 `sunny` 和 `rainy`，满足要求的雪天、风天或自定义天气保持原状。
- **Replay safety.** Leave dynamic mine floors before starting a replay. After a failed restore, the gallery reloads the original save only if its identity, file list and SHA-256 hashes match the backup. Otherwise it keeps the backup and returns to the title screen. Saving stays blocked until loading finishes or the title screen takes over.
- **Player data.** The chronicle and explored choices retry temporary file errors. Photo writes pause when the index is inaccessible. Version checks protect newer JSON formats, and inaccessible backups leave favorites read-only. Index recovery excludes archived photos and clears invalid covers. A failed photo write cleans up its own temporary index.
- **Clues and replay scenes.** Encounter badges require a shared time window. Controller events are read-only in the Story Index. Replays use actual rain at the destination for `sunny` and `rainy`, preserving matching snow, wind and custom weather.

[2.14.0 版本说明 / Release notes](docs/RELEASE_2.14.0_NOTES.md)

## 2.13.1 - 2026-12-10 - Audit Fixes & Verification Hardening / 审计修复与验证加固

- **回放恢复安全与纯只读条件探针 / Replay Restore Safety & Read-Only Variant Probing**：修复异常退出或启动失败时若回放事件仍挂在地点上恢复流程可能提前解除存档保护的问题，进入恢复即在保护生效期间主动退出并清理残留事件，恢复门禁严格等待无活动及残留事件（超时仍升级回滚）。同 ID 剧情变体筛选彻底移除对原生 `location.checkEventPrecondition` 的调用，全面改为纯只读条件求值（含白名单内只读 GSQ），避免第三方覆写条件委托在浏览画廊时被执行。 / Hardened replay restoration so an attached replay event is proactively exited under active protection, other-map residue is detached, and restoration never finishes or disarms save guards while any event remains active or attached. Replaced `location.checkEventPrecondition` during same-ID variant selection with the pure read-only condition evaluator (including whitelisted read-only GSQ) so third-party precondition overrides can never execute while browsing the gallery.
- **八音盒、详情页性能与编年史重试 / Jukebox, Detail Performance & Chronicle Retry**：停止八音盒试听改为仅清理本次试听曲目本身（且仅当试听前未拥有），不再误删试听期间正常解锁的其他歌曲；详情页回放权限检查改为复用当前会话目录快照并短路已看/已解锁条目，消除每帧重建全事件索引；编年史观察器区分写入状态，单次瞬态 I/O 失败后保留首次观看日期并按退避策略自动重试。 / Scoped jukebox `songsHeard` cleanup strictly to the previewed cue (when not previously heard) so concurrently unlocked tracks are preserved; reused the session catalog snapshot in detail-page replay access checks to stop per-frame event index rebuilds; preserved the first-observed date and added bounded retry after transient chronicle write failures.
- **发布打包与本地验证加固 / Packaging & Local Verification Hardening**：`tools/Package-Release.ps1` 新增主程序集 `EntryDll` 存在非空及 `UniqueID` / `EntryDll` 一致性校验；`tools/Verify-Local.ps1` 补齐 `--stage2`、`--stage3`、`--stage4` 三组运行时回归，覆盖全部 13 组 SMAPI 运行时检查。 / `tools/Package-Release.ps1` now verifies `UniqueID`, `EntryDll`, and a non-empty entry DLL in the build archive, and `tools/Verify-Local.ps1` now runs all 13 SMAPI runtime check modes including `--stage2`, `--stage3`, and `--stage4`.

详见 [2.13.1 版本说明](docs/RELEASE_2.13.1_NOTES.md)。 / See the [2.13.1 Release Notes](docs/RELEASE_2.13.1_NOTES.md) for details.

## 2.13.0 - 2026-12-04 - Native Keepsake Journal & Dual Scenic Horizons / 原生手账深化与双套四季景窗

手账八音盒支持试听并查找同曲目剧情。时光编年史记录自然触发的剧情日期。当初选择墨水印章显示已探索的分支，好感提示可在 GMCM 中开关。纪念照片可导出为 1200×896 拍立得手账卡片，配红皮包角与火漆章，保存在 `event-photos/exports/`。

相册新增四季 A/B 双套共 24 幅 96×68 景窗。GMCM 的景窗轮换支持角色亲和、每日随机、自然、节庆和自定义模式。点击右上角预览，右键锁定。手柄用扳机预览、Y 锁定。图钉跨存档保存在 `user-data/scenic-pins.json`。支持本地 PNG 和 CP 清单，12 种语言各 685 键。

Preview music in the journal music box and find other stories with the same track. The chronicle records dates for naturally triggered stories. Ink stamps mark explored choices, with optional friendship hints in GMCM. Export keepsake photos as 1200×896 Polaroid journal cards with leather corners and a wax seal to `event-photos/exports/`.

The album includes 24 native 96×68 backdrops across two seasonal suites. Choose affinity, daily random, nature, festival or custom scenery in GMCM. Click the upper-right corner to preview and right-click to pin, or use the controller triggers and Y. Pins are shared across saves in `user-data/scenic-pins.json`. Both local PNGs and CP manifests are supported. All 12 locales include 685 keys. [Release notes / 版本说明](docs/RELEASE_2.13.0_NOTES.md)

## 2.12.1 - 2026-12-03 - Stability & Performance Hotfix / 稳定性与性能热修

- 修复同地图回放取消后的黑屏，隔离 Harmony 回放保护、倍速与截图补丁。回放结束时原位恢复背包物品、工具附件及增益剩余时间。从收集品页进入画廊后可返回原页签和焦点。 / Fixed the black screen after cancelling a same-map replay and isolated the Harmony patch groups. Replay restores inventory items, tool attachments and remaining buff durations in place. Returning from the gallery restores the Collections tab and its focus.
- 剧照在后台串行编码并落盘，仅清理对应事件的纹理。缩略图缺失时读取原图，抓拍取消时恢复跳过按钮，并加固照片目录和自定义名称备份的读取。 / Photos are encoded and saved in the background. Only the affected event’s textures are evicted. Missing thumbnails use the original photo, cancelled captures restore the skip button, and photo directory and name backup reads handle storage failures.
- 大型整合包建表时复用脚本分词，玩家状态未变时跳过重复角色扫描。统一 GSQ 诊断优先级与 ANY 嵌套边界，12 种语言同步至 644 键。 / Catalog builds reuse parsed scripts, and unchanged player state skips repeated character scans. GSQ diagnostics use consistent priorities and an ANY nesting limit. All 12 locales contain 644 keys.

## 2.12.0 - 2026-11-25 - Scenic Horizon, Portrait Compare & Volume Provenance / 原生像素景窗、剧场立绘对比与分卷归并

- **12 态 `96×68` 原生像素景窗与 `4x` 真实比例动画 / 12-State `96×68` Native Pixel Scenic Windows & Unscaled `4x` Sprites**：角色相册左页重制为「春夏秋冬 × 白昼/黄昏/星夜」12 幅 `96×68` 原生像素地平线底图并移除天气切换按钮，脱离外层小数缩放按游戏 `4x` 整像素对齐绘制底图、角色与粒子；直接复用原版 `AnimatedSprite` 散步/专属休闲动作及 `WeatherDebris` / `4x` `rainTexture` 雨雪绿雨萤火虫，彻底消除角色挤压变形。 / Rebuilt the album scenic window with 12 native `96×68` seasonal/day-night horizon backdrops (removing the weather toggle), rendered at unscaled integer `4x` pixel zoom detached from fractional book scaling with vanilla `AnimatedSprite` stroll/hobby animations and `WeatherDebris` / `4x` `rainTexture` effects.
- **剧场立绘实时对比 / Real-Time Theater Portrait Comparison**：回放对话时支持单按 `V` 或右上角按钮全幅切换“美化 / 原版”立绘，长按超过 `220ms` 切入并保持“左原版｜右美化”半屏分割对比（松手保持分屏，再单按恢复）；通过受控只读原生 `ContentManager` 与未补丁 `isPortraitBox` 逆向桩实现，兼容 CP、`HD Portraits`、`Portraiture` 与 `DDFC`；恢复仅在 `2x / 4x` 下生效的“自动继续普通对话”可选开关。 / Added real-time portrait comparison during replay dialogue via hotkey (`V`) or HUD button (tap to toggle Modded/Vanilla; hold `> 220ms` via direct hardware polling for sticky side-by-side split compare), reading unpatched `.xnb` portraits safely across CP, `HD Portraits`, `Portraiture`, and `DDFC`, and restored the optional `2x / 4x` auto-advance normal dialogue toggle.
- **三级模组归属、去壳归并与动态分卷书架 / Three-Tier Mod Provenance & Dynamic Volume Shelf**：新增 `ModProvenanceService` 与 `CleanModName` 去壳归并，并在首页右页顶部提供支持拼音检索的动态分卷选择器（纯原版存档自动隐藏），与故事索引“来源”筛选口径统一。 / Added three-tier provenance attribution (`ModProvenanceService`), `CleanModName` normalization, and an embedded parchment Volume Selector on the overview page when modded villager volumes exist.
- **后台控制事件双重折叠 / Background Controller Event Folding**：对既无对白也无可见演出的静默后台控制脚本标为 `IsControllerEvent` 并默认折叠（不计入收集分母、禁回放），可在 GMCM 开启 `ShowControllerEvents` 于故事索引只读查看。 / Folded silent background controller events (`IsControllerEvent`) from albums and completion denominators while allowing optional read-only viewing in Story Index via GMCM `ShowControllerEvents`.
- **1.6 条件可读化与字体防崩 / Readable 1.6 Conditions & Font Safety**：只读查询 `Data/mail` 区分真实信件标题与后台节点，补齐物品、配方、建筑、怪物、任务及 `Custom_` 地点可读名，新增 `SpriteFont` 缺字 `'?'` 安全降级并同步 12 国语言（643 键）。 / Separated real `Data/mail` letters from internal story flags, resolved readable names for items/recipes/buildings/monsters/quests and `Custom_` locations, added missing-glyph `'?'` font fallback, and synced all 12 official locales (643 keys).

详见 [2.12.0 版本说明](docs/RELEASE_2.12.0_NOTES.md)。 / See the [2.12.0 Release Notes](docs/RELEASE_2.12.0_NOTES.md) for details.

## 2.11.0 - 2026-11-18 - Native Leather Journal & Experience Upgrade / 原生皮质手账重制与体验升级

- **皮质手账全套皮肤与三书签 / Leather Journal & Three Bookmarks**：全界面统一重制为 `1672×941` 复古烫金皮质手账（涵盖村民相册、角色相册、故事索引、珍藏时刻、剧情详情、前置事件详情、剧照管理与改名面板，告别旧版独立大黄框）；左下悬挂长短双态织物三书签，主书页采用拟真整页翻书。 / Unified every gallery view inside a `1672×941` leather-bound journal (including prerequisite details, photo manager, and rename dialog, retiring legacy standalone box screens), paired with three two-state bottom-left fabric bookmarks and whole-page book turning.
- **四季昼夜漫步景窗与火漆信封 / Strolling Scenic Windows & Wax-Seal Envelopes**：角色相册左页新增 6 幅纯手绘四季昼夜像素景窗（春樱、盛夏、秋暮、冬雪、星夜、冬夜）与雨/雪/绿雨微粒，角色小人在草地中平缓四帧漫步并自然驻足；未真实观看的无封面故事采用红/金火漆信封卡面，已解锁故事自动提取主角首句对白签注与过场配乐（BGM）名称。 / Added six hand-crafted seasonal and day/night scenic windows with rain/snow/green-rain particles and gentle 4-frame villager meadow strolling; unseen coverless stories use crimson/amber wax-seal envelopes, while unlocked stories display anti-spoiler opening quotes and BGM titles.
- **双级偶遇线索与画廊外联动 / Encounter Clues, Morning Hints & Social Badges**：提供“今日可偶遇”与“线索就绪”双级徽章、故事索引书页内嵌羊皮纸下拉筛选（长列表支持中英文及拼音快筛），并新增可在 GMCM 开关的**每日清晨偶遇轻提示**与**原版社交页偶遇角标**（点击角标或按 `G` 直达角色相册，退出自动恢复原社交页位置）。 / Added two-tier encounter badges (**Available Today** and **Ready for Timing**), in-book parchment filter dropdowns with pinyin search, and optional **Morning Encounter Hints** plus **Social Tab Clue Badges** (`G` or badge click jumps directly to the villager's album and restores Social focus on exit).
- **平行分支（If 线）、分支重选与剧场定格 / Parallel If-Routes, Branch Controls & Scenic Freeze**：单周目经历互斥路线之一后自动开放同组平行分支安全鉴赏（不写真实 `eventsSeen`，互斥组计为同一收集节点不卡满收集金星）；回放支持临时遮蔽本事件已答 `$q` 选项重选、详情页切换 `fork` 子路线、无操作自动淡出 HUD 及一键暂停隐藏对话框定格取景（默认 `H` / 右摇杆按下）。 / Automatically unlocks sibling **Parallel Branches (If-routes)** once one mutually exclusive route is seen (counting sibling groups as one node toward gold-star completion); replays support scoped `$q` choice re-prompting, `fork` sub-route selection, auto-fading HUD controls, and a Pause & Hide UI scenic freeze hotkey.
- **静默自动留影、婚礼留念与跨档收藏 / Silent Auto-Memento, Wedding Mementos & Favorites**：自然触发未留影剧情、举行村民婚礼或首次回放无封面故事时，后台静默定格首张无 UI 剧照设为初始封面；新增配偶置顶**婚礼留念卡**、跨本机存档收藏夹（汇聚至“珍藏时刻”）与桌面端本地目录一键打开。 / Silently captures a clean initial cover photo during natural play, villager weddings, or coverless replays; adds spouse **Wedding Memento** cards, cross-save story favorites in **Treasured Moments**, and desktop folder opening.
- **1.6.15 GSQ 扩充与 HD Portraits 兼容 / Expanded 1.6.15 GSQ & HD Portraits**：扩充近 60 项 Stardew Valley 1.6.15 纯只读确定性内置 `GameStateQuery`（含递归 `ANY` / `!ANY` 复合子句）、正向 GSQ 回放环境提取、`Data/TriggerActions` 及 `fork` / `switchEvent` 静态来源追溯、`a X Y` 入口格坐标显示，并新增 **HD Portraits** 可选只读适配。 / Expanded deterministic read-only 1.6.15 `GameStateQuery` support to nearly 60 built-in clauses (including recursive `ANY` / `!ANY`), positive GSQ replay environment extraction, static `Data/TriggerActions` and branch sub-script source attribution, explicit `(X, Y)` entry tile display, and optional **HD Portraits** compatibility.

详见 [2.11.0 版本说明](docs/RELEASE_2.11.0_NOTES.md)。 / See the [2.11.0 Release Notes](docs/RELEASE_2.11.0_NOTES.md) for details.

## 2.10.0 - 2026-10-21 - Scope Reset & Fixes / 范围收窄与集中修复

- **范围调整 / Scope**：删除 AI 模组排除名单（画廊不再联网）和运行时修改追踪；查询筛选去掉条件状态、季节、天气、时间和心数。 / Removed the AI mod exclusion list (the gallery no longer goes online) and runtime modification tracking; query filters no longer cover condition status, season, weather, time or hearts.
- **回放存档安全 / Replay Safety**：背包不再克隆，鱼饵、钓具和弹药不会丢失；季节只改事件画面，不再清空果实和肥料；失焦与暂停不计入超时；节日会场当天不可回放；回放期间不触发真实事件与 TriggerAction；快照补全 Buff、统计、已听歌曲、已访问地点和壁炉。 / Inventory is no longer cloned, so bait, tackle and ammo survive; season changes are visual only, so fruit and fertilizer stay; unfocused or paused time doesn't count toward timeouts; festival venues can't be replayed on festival days; real events and trigger actions don't run during replay; the snapshot also covers buffs, stats, songs, visited locations and fireplaces.
- **剧照与手柄 / Photos & Controller**：100% 缩放下的抓拍不再透明，照片不含跳过按钮；切换到手柄后页面正常，关闭吸附菜单时 A 作用于光标处，输入框弹出屏幕键盘。 / Photos at 100% zoom are no longer transparent and exclude the skip button; pages keep working after switching to a controller, `A` follows the cursor with snappy menus off, and text fields open the on-screen keyboard.
- **搜索与输入 / Search & Input**：在搜索框按回车只列出候选，再按回车或 `A` 才进入；Steam Deck 和 Steam 大屏幕模式下改用 Steam 键盘，可以输入中文；中文界面的角色搜索和事件查询支持拼音（全拼、首字母或混合）。 / Enter in a search box lists the matches, and a second Enter or `A` opens one. On Steam Deck and in Steam Big Picture mode, text fields use Steam's keyboard, which can type Chinese. In Chinese, character search and Event Search also match pinyin (full, initials or mixed).
- **打字隔离 / Typing Isolation**：在输入框打字时，按键仍不会触发游戏和其他 Mod 的快捷键，但改用游戏自带的方式实现，不再补丁 SMAPI 的内部方法，SMAPI 更新后搜索框也不会因此停用；实体键盘按回车结束搜索后，不会再顺带打开第一个结果。 / Keys typed into a text field still don't trigger game or mod shortcuts, now through the game's own mechanism instead of a patch on SMAPI internals, so a SMAPI update can no longer disable search; pressing Enter on a physical keyboard to finish a search no longer also opens the first match.
- **手柄流畅度 / Controller Responsiveness**：页面不再每帧遍历所有地点查找角色、读取存档目录与节日数据、重新排版条件文字，摇杆和按键更跟手；开启调试诊断时，日志会记录画廊的帧耗时。 / Pages no longer search every location for characters, read the save folder and festival data, or re-wrap condition text every frame, so the stick and buttons respond faster. With debug diagnostics on, the log records the gallery's frame times.
- **条件判定 / Conditions**：`D`、`R`、多季节、`!!`、加引号的 GSQ、`WEATHER Here` 与事件 ID 的读取都与游戏 1.6.15 一致；“未看过”的引用不再算前置。 / `D`, `R`, multi-season lists, `!!`, quoted GSQ, `WEATHER Here` and event IDs now match Stardew Valley 1.6.15; "not seen" references are no longer prerequisites.
- **目录与来源 / Catalog & Sources**：Penny 拖车剧情不再重复，旧条目的照片和名称自动合并；Linux / Steam Deck 大小写、链接目录部署可识别；原包读取不全时显示“证据不完整”；列出其他声明者；只重扫变化的包。 / Penny's trailer events are listed once and photos and names on old duplicates are merged; case-mismatched paths on Linux/Steam Deck and linked mod folders are supported; incomplete scans show "evidence incomplete"; other declaring packs are listed; only changed packs are rescanned.
- **其他 / Other**：联机农场工一键解锁只在本次会话生效；分屏玩家状态独立；名称文件损坏时回退到备份；Portraiture 失败时先用普通肖像；发布包约减小三分之一。 / Farmhand Unlock All is session-only; split-screen players are independent; damaged name files fall back to a backup; Portraiture failures show the regular portrait first; the package is about a third smaller.

详见 [2.10.0 版本说明](docs/RELEASE_2.10.0_NOTES.md)。 / See the [2.10.0 Release Notes](docs/RELEASE_2.10.0_NOTES.md) for details.

## 2.9.0 - 2026-10-08 - Replay Fixes & Cleanup / 回放修复与依赖清理

- **GMCM 名单开关 / GMCM Exclusion Toggle**：将 AI 模组排除开关移入 GMCM 与 `config.json`（`EnableAiModExclusion`，默认 `false`），保存后在非回放状态下直接生效，并自动清理旧版独立的 `ai-mod-exclusion.json`。 / Moved the AI mod exclusion setting into GMCM and `config.json` (`EnableAiModExclusion`, default `false`). Changes apply once any active replay or confirmation finishes, and the retired `ai-mod-exclusion.json` is removed automatically.
- **移除遗留依赖 / Legacy Dependency Cleanup**：彻底移除早期已停用的历史快照、预览注入代码及 SQLite 依赖库，发布包体积缩减约 50%；现有回放、条件解析、剧照封面、自定义名称与存档保护不受影响。 / Removed retired historical collection, preview injection code, and SQLite dependencies, cutting package size by roughly 50% while keeping current replay, condition checks, photos, custom names, and save protection intact.
- **快照大小写保留 / Case-Sensitive State Snapshots**：回放快照与条件读取严格区分事件、信件、对话、配方及好感键名的大小写，防止恢复存档状态时丢失标记或因同名异形键报错。 / Preserved case-sensitive keys for events, mail, dialogue, recipes, and friendship during replay snapshots and condition reads.
- **爷爷评价保护 / Grandpa Evaluation Guard**：仅在画廊触发的回放中拦截 `GrandpaCandles` 状态变更，避免回放改写真实农场的爷爷评价蜡烛数，同时不影响正常游戏流程。 / Suppressed `GrandpaCandles` state changes only during gallery-owned replays so real farm evaluation scores are never overwritten.
- **倍速与绿雨修复 / Playback Speed & Green Rain**：修复嵌套事件更新导致 2x / 4x 倍速被重复叠加放大的问题；回放环境现支持绿雨（Green Rain），且普通雨天条件不会强行覆盖当前的绿雨天气。 / Applied 2x/4x speed once per outer event update with exception-safe cleanup, and added Green Rain support without downgrading active Green Rain when an event only requires rain.
- **条件筛选与好感归类 / Condition & Heart Filters**：支持解析常见的 Game State Query (GSQ) 季节、日期、天气与好感条件（含否定与组合逻辑），统一角色别名的心数筛选。 / Added support for common GSQ season, date, weather, and relationship filters (including negated and combined rules) and unified character alias handling in heart filters.
- **手柄单次触发 / Controller Input Fix**：修复详情页、工具栏与剧照管理页中手柄 `A` 键被重复触发的问题，避免一次按键展开两次面板或连删两张剧照。 / Fixed controller `A` presses firing twice in detail, tool, and photo menus, preventing double toggles and accidental double photo archiving.
- **界面状态与来源展示优化 / UI State & Source Display**：目录刷新时保留未保存的事件改名与筛选草稿；已选中的角色或地点即使当前无匹配结果也保持原筛选项显示；静态来源匹配成功后仍完整显示运行时证据状态，不再截断长文本。 / Preserved unsaved rename/filter drafts across catalog refreshes, kept unavailable character/location filter selections visible, and displayed runtime evidence status alongside static source matches without truncating translated text.
- **内置名单兜底 / Bundled Exclusion Fallback**：内置排除名单文件异常超限时安全回退，不残留旧会话规则且不影响后续异步更新。 / Added safe fallback when the bundled exclusion list exceeds size limits without retaining stale session rules or blocking updates.

详见 [2.9.0 版本说明](docs/RELEASE_2.9.0_NOTES.md)。 / See the [2.9.0 Release Notes](docs/RELEASE_2.9.0_NOTES.md) for update instructions and details.

## 2.8.0 - 2026-09-21 - Source Filters & Original Definitions / 来源筛选与原始定义识别

- **按来源搜索与筛选 / Source Search & Filter**：事件查询新增“来源”筛选，支持按原版、指定模组、未知或多候选来源过滤，搜索框也可直接检索模组名称与 Mod ID。 / Added source filters to Event Search (base game, specific mod, unknown, or multiple candidates) and support for searching by mod name or Mod ID.
- **静态扫描原始定义 / Automatic Source Scanning**：无需开启运行时追踪，首次打开画廊时自动扫描已加载的 Content Patcher 内容包（支持 `Include` / `FromFile`）、AliveNpcs 场景及原版 XNB，按“资源路径 + 事件 ID”匹配原始提供者与定义文件。 / Automatically scanned loaded Content Patcher packs (following `Include`/`FromFile`), AliveNpcs scenes, and vanilla XNBs to identify original providers and files without requiring runtime tracing.
- **AI 模组排除名单 / AI Mod Exclusion List**：支持按公开的 AI Mod Exclusion 名单隐藏已确认由名单内 Mod ID 原始提供的非原版事件；启动与读档时异步拉取最新名单，失败时使用内置名单兜底，并在回放结束后安全刷新目录。 / Added support for hiding events whose confirmed original provider matches the public AI Mod Exclusion list, with async updates on startup/save load and bundled fallback data.
- **SMAPI 兼容性修复 / SMAPI Compatibility Fixes**：改用公开的模组注册表与清单配对定位模组目录，解决 SMAPI 拦截内部反射导致来源为空的问题；修正 JSON 格式化调用以通过 SMAPI 程序集兼容性检查；移除失效的 Nexus 更新键，保留 GitHub 更新。 / Replaced blocked internal reflection with public mod-registry matching, fixed a JSON formatting call rejected by SMAPI assembly validation, and removed the obsolete Nexus update key.

详见 [2.8.0 版本说明](docs/RELEASE_2.8.0_NOTES.md)。 / See the [2.8.0 Release Notes](docs/RELEASE_2.8.0_NOTES.md) for details.

## 2.7.0 - 2026-09-21 - Event Sources / 事件来源查询

- **详情页来源展示 / Event Source Details**：在事件详情页“地点”下方新增来源栏，点击可切换查看事件提供者、执行框架、修改记录与证据状态。 / Added a source row below the location in event details; click to inspect the main provider, executing framework, edit chain, and evidence status.
- **可选运行时追踪 / Opt-in Runtime Tracing**：GMCM 新增“追踪事件修改（重启生效）”（`EnableEventSourceDiagnostics`，默认关闭），基于 SMAPI 4.5.2.0 记录加载期的 `Data/Events` 修改链。 / Added an opt-in GMCM setting (`EnableEventSourceDiagnostics`, off by default) targeting SMAPI 4.5.2.0 to record runtime edits to `Data/Events`.
- **读档缓存修复与多语言适配 / Cache Fix & Localization**：修复读档完成时清空已收集来源记录的问题；补齐 12 种语言文本，支持条件与来源面板独立滚动、长标识自动换行及手柄焦点导航。 / Fixed source records being cleared after save load, and added full 12-language text, independent scroll positions, long-ID wrapping, and controller navigation.

详见 [2.7.0 版本说明](docs/RELEASE_2.7.0_NOTES.md)。 / See the [2.7.0 Release Notes](docs/RELEASE_2.7.0_NOTES.md) for details.

## 2.6.0 - 2026-09-10 - Character Appearance Compatibility / 角色外观兼容

- **主流美化框架适配 / Cosmetic Framework Support**：新增独立的角色外观读取模块，跟随当前季节服装与肖像变化，兼容 **DDFC**、**Scale Up Unofficial** 与 **Portraiture** 的高清/动态立绘及小人规格。 / Added a dedicated appearance module that follows active seasonal outfits and portraits, supporting DDFC, Scale Up Unofficial, and Portraiture HD/animated formats.
- **布局自适应与失败兜底 / Adaptive Sizing & Fallbacks**：将高清立绘与缩放小人居中适配到画廊卡片内（不受对话框上方立绘偏移影响）；遇到临时读取失败或尺寸不匹配时自动重试并回退到普通肖像或默认图标。 / Fitted HD portraits and scaled sprites cleanly inside gallery cards, with automatic retry and fallback to standard portraits or the gallery icon on read failures.

详见 [2.6.0 版本说明](docs/RELEASE_2.6.0_NOTES.md)。 / See the [2.6.0 Release Notes](docs/RELEASE_2.6.0_NOTES.md) for details.

## 2.5.0 - 2026-09-10 - Story Gallery & Event Search / 剧情相册与全局查询

- **相册聚焦与独立查询 / Focused Album & Event Search**：角色主相册专注于收集好感剧情，同时新增独立的“事件查询”页面，支持按名称、ID、角色、地点检索普通剧情与只读前置事件。 / Focused character albums on heart stories and added a separate Event Search for ordinary stories and read-only prerequisite records.
- **多维度筛选与手柄支持 / Rich Filters & Controller Support**：查询页提供事件类型、角色、地点、完成进度、条件满足状态、季节、时间、天气与心数筛选，支持手柄快捷操作；合并角色外观分身与同名地点，清理爷爷评估剧情在各地图的重复副本。 / Added filters for type, character, location, progress, requirement status, season, time, weather, and hearts with full controller support; merged cosmetic NPC aliases and removed duplicate Grandpa evaluation entries across locations.
- **自定义事件名称与普通事件回放开关 / Custom Event Names & Ordinary Replay Toggle**：支持为事件设置跨存档共用的自定义名称并用于搜索；GMCM 新增“普通事件回放”开关（默认关闭）；优化回放确认弹窗的自适应换行与居中布局。 / Added cross-save custom event naming, an opt-in GMCM setting for replaying ordinary events, and improved text wrapping in the replay confirmation dialog.

详见 [2.5.0 版本说明](docs/RELEASE_2.5.0_NOTES.md)。 / See the [2.5.0 Release Notes](docs/RELEASE_2.5.0_NOTES.md) for details.

## 2.4.0 - 2026-09-08 - Condition Coverage / 条件解析扩展

- **扩展只读条件判定 / Expanded Read-Only Checks**：新增对星期、房主身份、金钱、背包物品、出货记录、技能等级、对话记录、秘密纸条、宠物、金核桃、矿井层数、社区中心/Joja 进度、NPC 可见性、房屋升级及节日日历的只读条件解析。 / Added read-only condition checks for weekday, host, money, inventory, shipments, skills, dialogue history, secret notes, pets, golden walnuts, mine depth, Community Center/Joja progress, NPC visibility, house upgrades, and festival dates.
- **支持常见状态查询与原因说明 / GSQ & Unknown Explanations**：支持解析常见被动节日、季节日期与玩家统计量条件，并为随机结果、入场坐标等无法静态预判的条件提供 12 种语言的原因说明。 / Added readable explanations in all 12 languages for supported passive festivals, dates, player stats, and dynamic conditions like random rolls or entry coordinates.

## 2.3.0 – 2.3.2 - Event Navigation & UI Polish / 事件跳转与界面优化

- **前置事件直接跳转 / Prerequisite Links**：点击详情页前置条件中的事件 ID 可直接跳转到目标事件详情，支持多级跳转并返回原页面、原滚动位置与原焦点。 / Made prerequisite event IDs clickable to jump directly to target event details while preserving back-navigation history, scroll position, and focus.
- **非好感事件查找与首页对齐 / Non-Heart Lookup & Home Layout**：支持按 ID 查找并查看已加载的非好感事件详情；优化画廊首页搜索框与“一键解锁全部”按钮的对称布局与多语言尺寸适配。 / Enabled ID lookup for loaded non-heart events and aligned the home search bar and Unlock All button across all 12 languages.

## 2.2.0 - Event Photos / 回放剧照与封面

- **无 UI 剧照抓拍 / Clean Replay Screenshots**：回放期间支持通过相机按钮、`F8` 或手柄左肩键（LB）抓拍不含对话框与 HUD 的场景画面（支持改键）。 / Added HUD-free and dialogue-free scene capture during replay via the camera button, `F8`, or controller Left Shoulder.
- **事件封面管理 / Cover Management**：点击事件详情页缩略图即可浏览抓拍剧照、设为相册与详情封面、恢复默认或移除归档；照片按存档独立保存在 `event-photos/`。 / Added a photo manager accessible from the detail thumbnail to browse shots, set custom covers, restore defaults, or archive removed photos per save.

## 2.1.0 – 2.1.2 - Album Redesign & Input Polish / 相册重制与输入优化

- **书页式相册与详情页重制 / Book-Style Album & Detail Redesign**：将角色事件页重制为两列三行缩略图相册，搭配羊皮纸风格的对勾/叉号/问号条件状态图标与统一滚动条。 / Redesigned character albums into a two-column, three-row thumbnail spread with parchment-style requirement status icons and unified scrollbars.
- **搜索性能与输入隔离 / Search Caching & Input Isolation**：缓存角色搜索结果以避免空闲帧重复计算；在搜索框输入文字时自动隔离 SMAPI 快捷键，并优化星期/季节否定条件的自然语言描述。 / Cached character search results, isolated keyboard shortcuts while typing in search fields, and simplified negated weekday/season descriptions.

## 2.0.0 – 2.0.6 - Current-State Gallery / 2.0 架构重制

- **基于当前状态的剧情画廊 / Current-State Event Gallery**：确立以当前生效游戏内容为核心的剧情画廊、条件解析与安全回放机制，全面停用早期历史采集功能。 / Established the current-state event gallery, readable condition parser (`ConditionIR` covering all 41 vanilla preconditions), and safe replay pipeline while retiring historical event collection.
- **演出环境与存档保护 / Replay Environment & Save Guard**：回放自动设置目标季节、时间与原版天气并在结束后恢复；提供回放期间禁止保存、状态快照恢复、1x/2x/4x 倍速、普通对话自动推进、键鼠/手柄支持、GMCM 配置与 12 种语言翻译。 / Added automatic season/time/weather setup and restoration, save blocking with fail-safe backups, 1x/2x/4x speed controls, optional dialogue auto-advance, controller navigation, GMCM integration, and 12-language localization.
