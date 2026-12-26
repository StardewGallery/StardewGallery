# Stardew Gallery / 星露谷画廊

[![Stardew Gallery 宣传插画](docs/images/stardew-gallery-ai-poster.png)](docs/images/stardew-gallery-ai-poster.png)

*宣传插画由 AI 生成 / Promotional artwork generated with AI*

> **最新版本 2.15.2** · SMAPI 现在可以同时检查 Nexus Mods 和 GitHub Releases 上的画廊更新。[版本说明](docs/RELEASE_2.15.2_NOTES.md)
>
> **Latest release 2.15.2** · SMAPI can now check both Nexus Mods and GitHub Releases for Stardew Gallery updates. [Release notes](docs/RELEASE_2.15.2_NOTES.md)

Copyright (C) 2026 Ayulog. Licensed under the GNU General Public License v3.0.

[中文说明](#中文) · [English](#english) · [Nexus Mods](https://www.nexusmods.com/stardewvalley/mods/52588) · [GitHub Releases](https://github.com/StardewGallery/StardewGallery/releases/latest) · [更新日志 / Changelog](CHANGELOG.md)

---

## 画廊预览 / Gallery Preview

翻阅皮质回忆手账，直观查看触发条件、可偶遇线索与模组来源，珍藏婚礼与剧情剧照并安全重温故事。  
Flip through a leather-bound story journal, inspect plain-language conditions, encounter clues, and mod sources, cherish wedding & scene Polaroids, and safely replay your favorite cutscenes.

| 角色画廊 / Character Gallery | 好感相册 / Heart Event Album |
| --- | --- |
| [![角色画廊：角色肖像、剧情数量及查询入口](docs/images/gallery-overview.png)](docs/images/gallery-overview.png) | [![角色相册：好感、生日和好感事件列表](docs/images/character-album.png)](docs/images/character-album.png) |
| **条件与来源 / Conditions & Sources** | **事件查询 / Event Search** |
| [![事件详情：地点、来源、好感要求和满足状态](docs/images/event-details.png)](docs/images/event-details.png) | [![事件查询：按名称、角色、地点和来源搜索剧情](docs/images/event-query.png)](docs/images/event-query.png) |

*点击图片可查看大图。截图环境安装了额外的内容扩展与美化模组。 / Click any image to view full size. Screenshots were taken with additional expansion and cosmetic mods installed.*

---

## 中文

**星露谷画廊（Stardew Gallery）** 是一款皮质手账风格的游戏内剧情图鉴、回忆留影与安全回放工具。无论你想重温某位村民的爱心故事与平行分支、通过“可偶遇”线索了解今天去哪里能触发新剧情，还是在安装了大量扩展 Mod 后排查某段剧情究竟来自哪个模组，都可以在同一本手账中轻松翻阅。

### 核心功能

- **皮质手账三书签与拟真翻页**
  - 全流程统一承载于摊开的皮质手账大书，左下悬挂三枚彩色丝带书签随时切换：**村民相册**、**故事索引**与**珍藏时刻**。
  - 主书页采用左右**整页拟真翻书**（支持点击折角翻页箭头、鼠标滚轮、`PageUp` / `PageDown` 与手柄肩键 `LB` / `RB`，配翻书音效），自动记住所在页码与焦点。
- **村民相册、动态分卷书架与双级“可偶遇”线索**
  - 自动整理原版与扩展 Mod 的 NPC 好感故事（自动折叠无对白且无可见演出的后台控制事件）；当存在非原版模组角色时，首页右页顶部提供**内嵌羊皮纸分卷选择器**（支持中英文及拼音快筛，纯原版存档自动隐藏）；首页显示清晰的 `已收 / 总数` 故事节点进度（前序互斥的平行路线算作同一节点，单周目不卡满收集），集齐后点亮**星露谷原生金星徽章**。
  - **今日可偶遇**表示长期条件、季节、星期和天气等都已满足，今天还有能同时满足所有时间要求的时刻。若时段已经错过，或仍要等待合适的日期或天气，则显示**线索就绪**。全天没有可行时段时不显示提示。晨间提示、社交页角标和故事索引筛选沿用相同判断。
  - 角色相册左页配备 **24 幅 `96×68` 四季昼夜（A/B × 春夏秋冬 × 白昼/黄昏/星夜）原生像素地平线景窗**，脱离外层书本小数缩放按游戏原版 **`4x` 整像素对齐**绘制景窗、`WeatherDebris` 与 `4x` 雨雪绿雨萤火虫粒子，以及**原版行走/专属休闲动作＋脚底阴影**（消除挤压变形）；卡片默认采用 `心数/关系阶段 · 地点` 命名（支持自定义名称），未真实经历的无封面故事呈现**羊皮纸火漆信封**卡面（区分“未观看”与“未解锁”），已解锁故事自动提取主角首句**代表台词签注**（未解锁严防剧透）。
  - 点击景窗右上角循环预览当季景窗，右键锁定或解锁当前角色的景窗。手柄用左右扳机预览、Y 锁定。
  - 将非隔行 PNG（96×68、192×136 或 384×272）放入 `user-data/custom-backdrops/{Spring|Summer|Fall|Winter}/`。可用单图，或同名前缀加 -Day、-Dusk、-Night。Content Patcher 内容包可用 EditData 编辑 `Mods/Ayulog.StardewGallery/BackdropsManifest`，以唯一键填写 Season、DisplayName 和昼夜贴图资产名 DayAsset、DuskAsset、NightAsset，可选填 PreferredVillagers。
- **直观的 1.6.15 条件清单与前置跳转**
  - 覆盖 41 种原版传统事件前置（含 `a X Y` 入口格坐标展示）及 **Stardew Valley 1.6.15 纯只读确定性内置 `GameStateQuery`（GSQ）**（支持带引号参数与递归 `ANY` / `!ANY` 复合子句）；只读区分 `Data/mail` 真实信件标题与后台隐藏剧情节点，补齐物品、配方、建筑、怪物、任务及 `Custom_` 地点可读名，逐条标出“已满足 / 未满足 / 无法判断”。
  - 点击条件中的前置事件或 `Data/TriggerActions` 标记可直接多级跳转查看详情并按原路径返回；随机或第三方自定义查询如实标为未知（剥离冗长 `UniqueID` 前缀），绝不执行外部动作探测。
- **安全回放、立绘设置、分支（If 线）鉴赏与剧场控制**
  - 支持回放已经历的好感故事；当同一角色的互斥平行事件已真实经历其中一条时，同组错过的路线自动作为**平行分支（If 线）**开放安全鉴赏（不写入真实 `eventsSeen`）；也可开启“**一键解锁全部**”临时浏览全部可回放内容。
  - 回放期间自动切入所需的季节画面、时间与原版天气（含从正向 GSQ 条件提取），临时遮蔽本事件已答过的内联 `$q` 选项以便重温不同对话回应，并支持在详情页切换同事件 **`fork` 子分支路线**；结束、跳过或中断后完整恢复回放前状态并禁止回放中保存。
  - 支持 **1× / 2× / 4×** 和全部倍速下可选的普通对白自动继续。单幕问题由你选择。控制栏和曲名可淡出。定格期间仍能抓拍。回放立绘和开场隐藏可在 GMCM 中配置。
  - 手账八音盒可试听剧情配乐，并按同一曲目筛选故事。回放时，当初选择以墨水印章标记，详情页显示分支探索进度。
- **静默自动留影、婚礼留念卡与珍藏时刻**
  - 默认开启**静默自动留念**（可在 GMCM 关闭）：在正常游玩自然触发尚未留存照片的剧情、村民婚礼或首次回放无封面故事时，待画面稳定后静默生成首张无 UI 剧照设为初始封面（不播快门声、不弹提示条）。
  - 与村民举行婚礼时自动生成置顶的**婚礼留念卡**（记录结婚年月日，仅作留影珍藏不提供回放，也不计入未婚角色分母）；在详情页可将喜爱的故事加入收藏，跨角色汇聚于**珍藏时刻**书签页；桌面端剧照页支持一键**打开本地文件夹**。
  - 珍藏时刻的“时光编年史”按时间展示自然触发的剧情。剧照页可将照片导出为 1200×896 拍立得纪念卡，红皮包角压在照片上，文字与右侧火漆章之间留有空白。
- **静态来源追溯、外观兼容与社交页直达**
  - 通过三级户口与 `CleanModName` 去壳归并统一首页分卷书架与故事索引“来源”筛选，并在详情页与前置页直接展示**静态定义来源**（涵盖 `Data/Events`、`Data/TriggerActions` 规则及 `fork` / `switchEvent` 分支子脚本的原版或 CP / AliveNpcs 提供者与其他声明者）；可在 GMCM 开启“在故事索引中显示后台控制事件”进行只读排查。
  - 自动兼容 Content Patcher、**Portraiture**、**DDFC**、**HD Portraits** 与 **Scale Up Unofficial**；在原版游戏菜单“**社交**”页将鼠标悬停或手柄聚焦于村民并按画廊键（默认 `G`），即可直达该村民相册，按返回键无缝回到原社交页位置与焦点。
  - 键鼠、手柄与 Steam Deck 同等支持（Steam 屏幕键盘支持中文输入，中文界面搜索支持全拼/首字母拼音），内置全部 12 种官方语言。

#### 条目分类说明

画廊将当前可识别的故事与纪念条目整理如下（纯过场转换与内部逻辑会自动过滤）：

| 类型 | 查看位置 | 回放规则 |
| --- | --- | --- |
| **好感剧情** | 村民相册、故事索引、珍藏时刻（收藏后） | 已在存档中经历过、属于已开放的平行分支（If 线），或开启“一键解锁全部” |
| **普通剧情** | 故事索引、珍藏时刻（收藏后） | 单幕需开启“普通事件回放”，未经历过的还需“一键解锁”。导演模式按下方独立规则放映 |
| **前置事件** | 故事索引、条件前置链接 | 仅作解锁标记与规则来源参考（展示触发条件、时机、获得状态与关联剧情），不提供回放 |
| **婚礼留念卡** | 配偶个人相册置顶、珍藏时刻 | 当前存档婚礼留影珍藏，点击查看全尺寸照片，不提供状态机回放 |

### 导演模式

单人游戏中，先在画廊首页开启当前存档的**一键解锁全部**。搜索框右侧的**导演模式**打开剧本库和自由片单。个人相册底部的**导演连播**生成角色故事线。剧情详情底部的**从本幕连播**从选中剧情开始。恢复锁定会保留已保存的剧本。

- **故事线**按剧情依赖与好感阶段排列，现场回答决定后续路线。选中后续剧情可反向预选相关回答。**全部路线**能接连放映画展、网店等独立剧情，共用前置只放一次。同一幕有不同演出时，可在右页选版本或加播另一版。
- **自由编排**可以混排不同角色、普通剧情和重复幕次。用左页搜索、启停和调序，用右页预选回答。添加、移动或复制会切到自由编排。普通剧情单幕开关不影响导演模式。剧本下拉栏用于新建和切换，旁边的 `...` 可改名、另存或删除。
- **互动连播**和**自动影院**都会执行有效预选。互动连播的其余问题由你作答，普通对白按 GMCM 的“自动继续普通对话”设置翻页。自动影院始终自动翻页，未预选的普通问题按放映设置处理。关键问题缺少预选或匹配失败时会等你选择。
- 上一幕、重演、下一幕、切换模式和结束依次使用 `PageUp`、`Home`、`PageDown`、`Tab`、`End`，手柄为 `LT`、按下左摇杆、`RT`、`Y`、`Back`。游戏原有跳过只跳本幕。插页时点按确认跳过，按 `Esc` 或 `B` 结束。

每场放映备份一次，全程禁止保存，放映前后核验备份和存档。回答、信件、已看事件和对话话题可在放映中临时改变。未满足婚姻或房屋条件仍可尝试，演出可能不完整。其他 Mod 的私有数据、外部文件和回调可能无法恢复。若恢复失败需要重载，会丢失上次保存后的进度。

### 沉浸式电影放映

在 GMCM 打开 **Stardew Gallery → 沉浸式电影放映**。互动连播和自动影院默认使用新外观，单幕默认沿用原界面。三个开关分别控制导演外观、单幕外观、影院字幕与选项。日常对话不受影响。

- **画幅与字幕**　默认 2.39∶1，位置和字号自动适配下黑边。空间不够时字幕移入画面。可改为固定位置、字号、画幅或黑边百分比。单人发言默认只显示台词，多人发言默认显示当前头像。两组都能选姓名、头像或自定义组合。
- **字幕动画与阅读**　默认整句淡入，也可选即时、逐词或逐字。识别 QingGo.BilingualText 2.5.0 提供的同页语言对，优先将游戏当前语言放在上行，缺译文时只显示一行。双语按较慢一行计时，默认多留 15%。长句按段显示，确认先补全本段，再逐段前进。
- **预选与接管**　题面读完后，核对通过且完整可见的预选会高亮约 0.8 秒再提交。可用鼠标、滚轮、方向键或手柄接管。选择题无法自动确认时，屏幕会提示原因。
- **主题与配色**　在四套主题间预览。进入“高级配色”查看每项实际色值，取消“跟随主题”后用 RGB 滑条修改。重新勾选可还原单项。没有 GMCM 时可在 [配置文件](docs/CINEMA_PRESENTATION_DESIGN.md) 中设置颜色。

### 安装与可选配置

1. 确保已安装 **Stardew Valley 1.6.15+** 与 **SMAPI 4.5.2+**。
2. 下载并解压压缩包，将 `StardewGallery` 文件夹放入游戏的 `Mods` 目录。
3. 通过 SMAPI 启动游戏。

从旧标识升级时，请在原模组目录覆盖安装，保留 `config.json`、`event-photos/` 和 `user-data/`。SMAPI 按模组标识保存「一键解锁」设置，原先开启的玩家需在对应存档中重新开启一次。依赖画廊的模组和内容包应把依赖标识更新为 `Ayulog.StardewGallery`，景窗补丁目标更新为 `Mods/Ayulog.StardewGallery/BackdropsManifest`。

**可选依赖：**
- **Generic Mod Config Menu (GMCM)**：安装后可在游戏设置菜单中直接配置打开画廊键、倍速键、截图键、暂停观景键、展示后台控制事件、静默自动留念、每日清晨偶遇轻提示、原版社交页偶遇角标、普通事件回放、对话自动推进、回档风险提示与调试诊断。可设置景窗轮换模式（`ScenicRotationMode`，支持角色亲和、每日随机、自然、节庆、自定义），并可开关回放选项好感变化提示（`ShowChoiceFriendshipHints`）。未安装时也可直接编辑模组目录下的 `config.json`。
- **角色美化框架**：无需为了画廊专门安装任何美化前置。已安装 Portraiture、DDFC、HD Portraits 或 Scale Up 时画廊会自动按只读方式适配；加载异常时会自动回退到普通肖像或默认占位图标。

### 从旧版本更新

更新前请退出游戏并备份原 `Mods/StardewGallery` 文件夹。建议**先删除旧版模组文件夹，将新版解压为干净的 `StardewGallery` 目录**（以清理旧版本遗留的文件），再将以下个人数据拷回。旧版的 AI 名单与来源追踪设置在 2.10.0 起不再使用，会被忽略。

| 文件 / 目录 | 说明 |
| --- | --- |
| `config.json` | 快捷键与模组设置 |
| `event-photos/` | 各存档自动定格或手动抓拍的剧照、婚礼留念、自定义封面及导出的拍立得纪念卡（`exports/`） |
| `user-data/` | 跨本机存档共用的导演剧本（`director-scripts.json`）、自定义事件名称（`event-names.json`）与收藏剧情标记（`favorite-events.json`）、角色景窗图钉（`scenic-pins.json`）与自定义景窗（`custom-backdrops/`），以及按存档记录的时光编年史（`chronicles/`）和分支进度（`explored-branches/`） |

### 操作指南

- **打开画廊与社交页直达**：平时按 `G` 键，或打开游戏菜单“收藏”页点击左侧标签下方的画廊图标；在游戏菜单“**社交**”页指向某位已认识村民时按 `G` 可直达其个人相册，按 `B` / `Esc` 无缝返回原社交页。
- **书签切换与翻书**：点击左下三枚彩色书签（或用手柄方向键移至左下书签按 `A`）切换“村民相册 / 故事索引 / 珍藏时刻”；使用底部翻页箭头、滚轮、`PageUp` / `PageDown` 或手柄 `LB` / `RB` 整页翻阅。搜索框按回车先列出候选并聚焦首项，再按回车或 `A` 打开。
- **剧场控制与留影**　回放时按倍速键（手柄默认 `RB`）切换 `1x / 2x / 4x`。按 `H` 或按下右摇杆定格并隐藏界面。按 `F8`、`LB` 或点击相机抓拍无 UI 剧照。点击详情页缩略图管理封面或打开本地目录。
- **回放角色立绘**　在 GMCM → Stardew Gallery 中选择“美化”（默认，`ReplayPortraitMode` 为 `Modded`）或“原版”（`Vanilla`）。只改变单幕回放、互动连播和自动影院的 NPC 对话立绘。没有原版立绘时保留当前立绘。地图角色、农夫、相册和正常游玩的对话保持原样。回放中已移除 `V`、对比按钮和分屏。
- **开场隐藏剧场控制栏**　默认关闭。开启后每幕、重演和回退从隐藏状态开始。影院模式将鼠标移至顶部唤出，静置约 2 秒后淡出，可关闭淡出。经典模式移到任一组控件即可唤出，约 3 秒后淡出。快捷键和回答提示始终可用。
- **卸载模组**：直接删除 `Mods/StardewGallery` 文件夹即可（完全不污染存档资产；如需留存剧照、自定义命名与收藏记录，请提前备份 `event-photos/` 与 `user-data/`）。

### 来源追溯说明

- **查看定义来源**：事件详情页“地点”下方与前置事件详情页会显示原始提供者（原版 XNB、具体 Content Patcher 内容包或 AliveNpcs 场景包），展开后可查看匹配的定义文件路径以及 `fork` / `switchEvent` 分支子脚本的声明来源。画廊在首次需要时只读扫描已加载模组文件建立缓存，无需额外配置，也不联网。
- **其他声明者与证据不完整**：同一条目还被其他包声明或修改时会单独列出；若原始包文件未能完整读取而仅见覆盖包，会如实标为“证据不完整”，绝不把覆盖包误判为原作者。
- **平台与部署**：在 Linux / Steam Deck 上支持大小写无关路径匹配；通过 Stardrop 等工具以符号链接/目录联接部署的模组同样可识别。来源仅用于展示与筛选，不影响收录、解锁与回放。

### 兼容性与已知限制

- **Cinematic Events / Dialogue UI Unboxed**　镜头由 Cinematic Events 控制。画廊固定屏幕黑边、字幕和选项，换人时默认多留 350 ms。Cinematic Events 1.1.0 较厚的黑边仍可能保留。遇到旋转斜边建议停用 Event Black Bars。使用 Unboxed 时建议只启用一套日常对白界面。关闭影院字幕可沿用气泡或游戏原版。

- **仅限单人回放**：事件回放仅支持单人模式。网络联机、本地分屏及联机模式运行的存档均可浏览画廊并享受自然游玩静默留影，但不可回放；联机农场工的“一键解锁”仅在本次会话生效。
- **基于当前状态**：画廊目录与回放均基于当前存档状态及当前生效的模组资产动态解析。未满足 Content Patcher `When` 加载条件的分支、节日主流程、夜间特殊结算（`FarmEvent`）、影院放映及纯 C# 自定义事件不在回放收录范围内（婚礼支持发生当下自动留影纪念，不做状态机重跑回放）。
- **存档与第三方保护边界**：回放快照会保护并恢复原版状态与奖励（位置、时间、季节与天气、金钱、背包及鱼饵弹药、好感、信件、已看记录、对话回答 ID、任务、配方、技能经验、Buff、统计、已听歌曲、已访问地点、已运行 TriggerAction、壁炉与地图作物采集物等），但第三方模组通过自定义事件命令改写的外部文件或私有状态超出原版快照恢复范围。
- **矿层保护**　普通矿井和骷髅洞穴的动态楼层内可以浏览画廊、查询条件和查看剧照。请离开矿层后再启动回放。矿井入口不受此限制。
- **回放前备份**　画廊把最近的磁盘存档备份到 `%AppData%/StardewValley/StardewGallery/backups/<存档名>/<时间和标识>`，Linux 和 macOS 使用 `~/.config/StardewValley/StardewGallery/...`。正常结束后清理本次临时备份，保留最近两份旧备份。
- **恢复异常**　画廊核对存档身份、文件清单和内容校验值。全部一致时才重载磁盘存档。若文件有差异、无法核验或读档启动失败，会保留备份并返回标题，备份位置见 SMAPI 日志。画廊不会把备份写回正式目录。两种情况都会丢失本次未保存的进度。
- **后台控制事件**　开启显示后，只能从故事索引查看条件和来源，不能收藏、改名、管理剧照或回放。旧收藏记录会保留，并从珍藏页隐藏。

### 构建与开发检查

从源码构建需要 **.NET 8 SDK** 以及安装了 SMAPI 的游戏目录（项目目标框架仍为 `net6.0`）；运行独立检查程序还需安装 **.NET 6 Runtime**。详细说明见 [BUILDING.md](BUILDING.md)。

```sh
# 编译 Release 版本（请将 GamePath 替换为实际游戏安装路径）
dotnet build StardewGallery.csproj -c Release -p:GamePath="/path/to/Stardew Valley"

# 运行不依赖游戏本体的逻辑与存储检查
dotnet run --project Checks/StardewGallery.Checks.csproj -c Release
dotnet run --project PersistenceChecks/StardewGallery.PersistenceChecks.csproj -c Release
```

Windows 上可用 `pwsh tools/Verify-Local.ps1 -GamePath "<游戏目录>"` 依次运行构建、两套检查、SMAPI 运行时检查和打包。验证范围见 [2.15.1 验收记录](docs/RELEASE_2.15.1_ACCEPTANCE.md)。

### 许可证

本项目基于 GNU General Public License v3.0 开源，完整条款见 [`LICENSE`](LICENSE)。

---

## English

**Stardew Gallery** is a leather-journal story album, memory keepsake, and safe cutscene replay mod for Stardew Valley. Whether you want to revisit a villager's heart events and missed parallel routes, spot which unseen cutscenes can be encountered today, or see which expansion mod added a specific story, everything lives inside one cohesive book spread.

### Key Features

- **Three-Bookmark Leather Journal & Whole-Page Book Turning**
  - Every view is unified inside a `1672×941` open leather journal with three pixel-art bottom-left ribbon bookmarks: **Villager Albums**, **Story Index**, and **Treasured Moments**.
  - Main spreads use whole-page book turning (click page arrows, scroll the mouse wheel, press `PageUp` / `PageDown`, or use controller `LB` / `RB` shoulder buttons with native page-flip audio), remembering your exact page and focus when navigating deeper and returning.
- **Villager Albums, Dynamic Volume Shelf & Two-Tier Encounter Clues**
  - Organizes base-game and modded NPC heart stories by villager (folding silent background controller events out of albums and denominators); adds an embedded parchment **Volume Selector** (with pinyin search) on the overview spread whenever modded villager volumes are present (auto-hidden on pure vanilla saves). The overview displays `Collected / Total` story node progress (mutually exclusive sibling branches count as a single node so single-playthrough saves are never locked out of completion) and lights up Stardew's **native gold star** when complete.
  - **Available Today** means the story’s long-term and daily requirements are met and at least one time slot still satisfies every time condition. **Ready for Timing** means today’s window has passed or a different date or weather is needed. Impossible time combinations show no badge. Morning hints, Social tab badges and Story Index filters use the same rules.
  - Character albums feature **24 native `96×68` seasonal and day/night pixel horizons** (`A/B × Spring / Summer / Fall / Winter × Day / Dusk / Night`) rendered at **unscaled integer `4x` pixel zoom** detached from fractional book scaling with vanilla `WeatherDebris` / `4x` `rainTexture` weather & firefly particles and vanilla `AnimatedSprite` meadow stroll + upright hobby animations (no squashed faces). Unseen coverless stories use crimson/amber parchment wax-seal envelopes while unlocked cards display `Hearts/Stage · Location` titles (or custom names) and anti-spoiler protagonist **Story Quotes**.
  - Click the upper-right corner of the backdrop to preview the next scene and right-click to pin or unpin it for this villager. On a controller, use the triggers to browse and Y to pin.
  - Place a non-interlaced PNG (96×68, 192×136 or 384×272) in `user-data/custom-backdrops/{Spring|Summer|Fall|Winter}/`. Use a single image or a shared stem with `-Day`, `-Dusk` and `-Night`. Content Patcher packs can use `EditData` on `Mods/Ayulog.StardewGallery/BackdropsManifest` with a unique key, `Season`, `DisplayName`, texture asset names (`DayAsset`, `DuskAsset`, `NightAsset`) and optional `PreferredVillagers`.
- **1.6.15 Plain-Language Conditions & Prerequisite Links**
  - Translates 41 legacy event preconditions (including explicit `(X, Y)` entry tile coordinates) and **Stardew Valley 1.6.15 deterministic read-only `GameStateQuery` (GSQ)** rules (including quoted arguments and recursive `ANY` / `!ANY` clauses); distinguishes real `Data/mail` letter titles from internal story flags and resolves readable names for items, recipes, buildings, monsters, quests, and `Custom_` locations.
  - Click positive prerequisite event IDs or `Data/TriggerActions` markers to inspect multi-level dependencies and step back cleanly; random or third-party queries are honestly marked as unknown (with verbose `UniqueID` prefixes trimmed) without invoking external actions.
- **Safe Replay, Portrait Settings, Parallel Branch Appreciation & Theater Controls**
  - Replay seen heart stories, enjoy **Parallel Branch (If-Route)** cutscenes automatically unlocked once you have experienced a mutually exclusive sibling route in your save (without writing to your real `eventsSeen`), or toggle **Unlock All** for temporary gallery-wide browsing.
  - Replays apply required seasonal visuals, time, and vanilla weather (extracted from both legacy preconditions and positive GSQ clauses), temporarily mask in-scene answered `$q` dialogue IDs so choices can be re-experienced, and offer an on-page **`fork` sub-route selector**—while blocking saves and restoring your exact player/world snapshot afterward.
  - Choose **1× / 2× / 4×** speed. Optional dialogue auto-advance works at every speed. Single replays wait for your answers. Controls and music titles fade after inactivity. Freeze the scene to take a photo. GMCM lets you choose replay portraits and hide controls at the start of each scene.
  - Use the journal music box to preview a track and filter stories by that track. Ink stamps mark earlier dialogue choices during replay, and the detail page shows branch progress.
- **Silent Auto-Memento, Wedding Mementos & Treasured Moments**
  - **Silent Auto-Memento** (on by default in GMCM) quietly captures a clean, UI-free initial cover photo when you naturally experience an uncovered story or villager wedding—or replay an uncovered scene—without shutter sound or intrusive banners.
  - Celebrated marriages create a pinned **Wedding Memento Card** in your spouse's album (recording the wedding year, season, and day for full-size photo viewing without risky state-machine replay or inflating unmarried denominators). Mark **Favorite Stories** on heart or ordinary story detail pages to gather them alongside wedding Polaroids in **Treasured Moments**, and click **Open Folder** in the photo manager on desktop OSes.
  - The chronicle in Treasured Moments shows naturally triggered stories on a timeline. Export a photo as a 1200×896 Polaroid keepsake card with leather corners and space beside the caption for a wax seal from the photo page.
- **Static Mod Sources, Cosmetic Support & Social Tab Shortcut**
  - Uses three-tier provenance (`ModProvenanceService`) and `CleanModName` normalization to keep the overview Volume Selector and Story Index source filter consistent, displaying static providers and override declarations across `Data/Events`, `Data/TriggerActions` rules, and `fork` / `switchEvent` branch sub-scripts (with optional GMCM `ShowControllerEvents` to inspect folded controller scripts read-only).
  - Works seamlessly with Content Patcher, **Portraiture**, **DDFC**, **HD Portraits**, and **Scale Up Unofficial**. Hover or controller-select a met villager on the vanilla **Social** tab and press `G` to jump straight into their album, then press `B` / `Esc` to return to the exact Social scroll position and focus.
  - Full keyboard/mouse, controller, and Steam Deck support (Steam on-screen keyboard Chinese input + pinyin search), localized in all 12 official game languages.

#### Entry Categories

Discoverable entries are organized into four roles (pure movement transitions and internal scripts are filtered out):

| Category | Where to Find | Replay Rules |
| --- | --- | --- |
| **Heart Stories** | Villager Albums, Story Index & Treasured Moments (when favorited) | Replayable once seen, unlocked as a sibling **Parallel Branch**, or with **Unlock All** enabled |
| **Ordinary Stories** | Story Index & Treasured Moments (when favorited) | Single-scene replay requires **Ordinary Event Replay** and, for unseen scenes, **Unlock All**. Director mode has its own access rules. |
| **Prerequisite Events** | Story Index & Prerequisite Links | Read-only reference (shows unlock rules, trigger timing, provider source, status, and linked stories); not replayable |
| **Wedding Memento** | Pinned in Spouse Album & Treasured Moments | Current-save wedding photo keepsake; opens full-size photo viewer, not replayable |

### Director mode

In single player, turn on **Unlock All** for the current save. Open **Director mode** beside the home search box for your library and custom playlists, **Direct a series** in an album for a character’s story, or **Start here** on a detail page to begin at that scene. Locking the gallery again keeps your saved scripts.

- **Story** follows dependencies, relationship stages and your answers. Select a later scene to preset the answer that leads to it. **All routes** can play both of Leah’s exhibitions with a single introduction. Use the right page to select or add another performance of the same scene.
- **Custom** lets you mix heart events, ordinary stories and repeats across characters. Search, enable or reorder scenes on the left and preset answers on the right. Adding, moving or copying a scene switches to Custom. Director mode includes ordinary stories even when single-scene ordinary replay is disabled. Use the script dropdown to create or switch scripts and `...` to rename, save a copy or delete.
- **Interactive** and **Cinema** both use valid preset answers. Interactive leaves other questions to you and follows the dialogue auto-advance setting in GMCM. Cinema always advances dialogue and uses the playback settings for ordinary questions without presets. Unassigned key questions and uncertain matches wait for your input.
- Use `PageUp`, `Home`, `PageDown`, `Tab` and `End` for previous, repeat, next, change mode and stop. The controller equivalents are `LT`, left stick click, `RT`, `Y` and `Back`. The game’s Skip button advances one scene. Confirm skips the interlude, while `Esc` or `B` ends the show.

One backup covers the entire show. Saving is blocked throughout, and the save and backup are verified before and after the show. Answers, mail, seen events and conversation topics can change temporarily. Marriage or house requirements can affect the performance. Other mods’ private state, files and callbacks may persist. A recovery reload loses progress since your last save.

### Cinema presentation

Open **Stardew Gallery → Cinema presentation** in GMCM. Interactive and automatic Director shows use cinema by default. Single replays keep the existing interface. Separate switches control Director mode, single replays and the gallery’s dialogue interface. Daily conversations stay unchanged.

- **Framing and subtitles** default to 2.39:1 with automatic placement and sizing. Captions move into the picture if the lower bar is too small. You can set the position, size, aspect or bar percentage. One speaker defaults to dialogue alone. Multiple speakers default to the current portrait. Each group has its own name and portrait options.
- **Subtitle animation and pacing** default to a full-line fade. You can switch to instant, word-by-word or typewriter display. Same-page pairs from QingGo.BilingualText 2.5.0 show the game language first when available. Missing translations use a single line. Both lines advance together, allowing the slower line an extra 15% by default. Confirm to finish a reveal, then advance one segment at a time.
- **Choices** highlight a verified, fully visible answer for about 0.8 seconds before submitting. Take over with a click, the scroll wheel, arrows or the D-pad. If an answer cannot be verified, a short message explains why.
- **Theme and colors** offers four themes. Open Advanced colors to see each effective value. Uncheck Use theme color to edit RGB channels. Check it again to restore that color. Without GMCM, edit the [configuration fields](docs/CINEMA_PRESENTATION_DESIGN.md).

### Installation & Optional Dependencies

1. Install **Stardew Valley 1.6.15+** and **SMAPI 4.5.2+**.
2. Extract the archive and place the `StardewGallery` folder into your `Mods` directory.
3. Launch the game through SMAPI.

When upgrading from the previous mod ID, update the existing mod folder and keep `config.json`, `event-photos/` and `user-data/`. SMAPI stores the Unlock All setting per mod ID, so re-enable it once in each save where you used it. Mods and content packs that depend on the gallery should use `Ayulog.StardewGallery` as the dependency ID and target `Mods/Ayulog.StardewGallery/BackdropsManifest` for backdrop patches.

**Optional Mods:**
- **Generic Mod Config Menu (GMCM)**: Configure gallery, speed, screenshot and scenic-pause keybinds, show background controller events, silent auto-memento, morning encounter hints, vanilla Social tab clue badges, ordinary event replay, dialogue auto-advance at all three speeds, rollback warnings, and debug diagnostics in-game. Choose affinity, daily random, nature, festival or custom scenery with `ScenicRotationMode`. Toggle replay choice friendship hints with `ShowChoiceFriendshipHints`. Without GMCM, edit `config.json` directly.
- **Cosmetic Frameworks**: None are required. Portraiture, DDFC, HD Portraits, and Scale Up Unofficial are supported read-only with automatic fallback to standard portraits if an asset fails to load.

### Updating from Older Versions

Close the game and back up `Mods/StardewGallery`. Extract the new version into a **clean `StardewGallery` folder** and copy back your player data below. Legacy AI list and runtime source-tracking settings are ignored since 2.10.0.

| File / Folder | Purpose |
| --- | --- |
| `config.json` | Keybinds and mod settings |
| `event-photos/` | Auto-captured and manual scene photos, wedding mementos, custom covers per save, and exported keepsake cards in `exports/` |
| `user-data/` | Director scripts (`director-scripts.json`), custom event names (`event-names.json`) and favorite story markers (`favorite-events.json`), scenic pins (`scenic-pins.json`) and custom scenery (`custom-backdrops/`) are shared across local saves. The chronicle (`chronicles/`) and branch progress (`explored-branches/`) are kept per save. |

### Controls & Usage

- **Open the Gallery from Gameplay, Collections or Social**: Press `G` (default) during gameplay, click the gallery button below the side tabs on the Collections page, or press `G` while pointing at a villager on the vanilla **Social** tab to jump directly to their album (`B` / `Esc` returns to the Social tab).
- **Bookmarks & Page Turning**: Click the three colored ribbons at the bottom-left of the book (or move down/left on a controller and press `A`) to switch between **Villager Albums**, **Story Index**, and **Treasured Moments**. Flip whole pages via the bottom arrows, mouse wheel, `PageUp` / `PageDown`, or controller `LB` / `RB`. Pressing Enter in search focuses the first match without immediately opening it.
- **Theater controls and photos**　Cycle through `1x / 2x / 4x` with the speed key (`RB` by default). Press `H` or click the right stick to freeze and hide the UI. Use `F8`, `LB` or the camera button to take a clean photo. Click the detail thumbnail to manage covers or open the local folder.
- **Replay portraits**　In GMCM → Stardew Gallery, choose **Modded** (default) or **Vanilla** for `ReplayPortraitMode`. This affects NPC dialogue portraits in single scenes, Interactive and Cinema. Characters without an original portrait keep their current one. Map sprites, the farmer, albums and normal gameplay are unchanged. The `V` shortcut, comparison button and split view have been removed.
- **Hide controls at the start of each scene** is off by default. Enable it to start every scene, repeat and rewind with controls hidden. Move to the top in cinema mode or hover over either group in classic mode. Cinema controls fade after two seconds unless disabled. Classic controls fade after three seconds. Shortcuts and answer hints stay available.
- **Uninstall**: Delete `Mods/StardewGallery` (no custom furniture or save-entity assets are ever injected into your save; back up `event-photos/` and `user-data/` if you wish to keep your photos, custom names, and favorites).

### Event Sources

- **Static Source Lookup**: Event and prerequisite details display the original provider (vanilla XNB, Content Patcher pack, or AliveNpcs pack), matching definition files, and `fork` / `switchEvent` branch sub-script declarations—scanned read-only on demand with zero network access.
- **Also Declared By & Incomplete Evidence**: Additional packs declaring or editing the same entry are listed separately; if an upstream pack's files could not be fully read and only an override was seen, the status reports **Evidence Incomplete** rather than misattributing authorship.
- **Platforms & Deployment**: Supports case-insensitive path resolution on Linux / Steam Deck and symlinked/junction mod folders (such as Stardrop). Sources never restrict catalog visibility, unlocking, or replay.

### Compatibility & Limitations

- **Cinematic Events / Dialogue UI Unboxed**　Cinematic Events handles camera movement. Gallery anchors bars, captions and choices to the screen and adds 350 ms by default when the speaker changes. Wider Cinematic Events 1.1.0 bars can remain visible. If bars tilt, disable Event Black Bars. Use one daily dialogue interface at a time. Turn off cinema dialogue to use Unboxed or the game’s default interface.

- **Single-Player Replay Only**: Replays require single-player mode. Multiplayer and split-screen players can browse the gallery and capture natural-play auto-mementos, while a farmhand's Unlock All applies to the current session only.
- **Current-State Catalog**: Both the catalog and replays use your current save state and currently active mod assets. Inactive Content Patcher `When` patches, main festival flows, overnight `FarmEvent` scenes, movie screenings, and pure C# custom events are not replayable (weddings are captured live as photo mementos rather than state-machine replayed).
- **Save Protection Scope**: Snapshots protect and restore native player and location state (position, time, season & weather, money, inventory including rod bait/tackle and slingshot ammo, friendship, mail, seen events, answered dialogue IDs, quests, recipes, skill XP, buffs, stats, songs heard, visited locations, trigger actions, fireplaces, crops/forage, etc.), but cannot roll back external files or private state mutated by third-party custom event commands.
- **Mine floors.** You can browse, check conditions and view photos on dynamic floors of the Mines and Skull Cavern. Leave the floor to start a replay. The mine entrance remains available.
- **Pre-replay backup.** The latest on-disk save is copied to `%AppData%/StardewValley/StardewGallery/backups/<save>/<timestamp-and-id>` or `~/.config/StardewValley/StardewGallery/...` on Linux and macOS. Successful replays remove their temporary backup. The two most recent older backups are kept.
- **If restoration fails**, the gallery checks the save identity, file list and content hashes. It reloads the original save only when everything matches. If verification fails or the reload cannot start, the gallery keeps the backup, logs its location in SMAPI and returns to the title screen. Recovery never writes over your save. Unsaved progress is lost in either case.
- **Background controller events.** When enabled, these entries open only from the Story Index for read-only inspection. You can check conditions and sources. Favorites, renaming, photo management and replay are disabled. Existing favorite records are preserved and hidden from Treasured Moments.

### Building & Validation

Building from source requires the **.NET 8 SDK** and a game installation with SMAPI (targeting `net6.0`); running standalone check suites also requires the **.NET 6 Runtime**. See [BUILDING.md](BUILDING.md) for details.

```sh
# Build Release (replace GamePath with your Stardew Valley folder)
dotnet build StardewGallery.csproj -c Release -p:GamePath="/path/to/Stardew Valley"

# Run standalone logic and persistence checks
dotnet run --project Checks/StardewGallery.Checks.csproj -c Release
dotnet run --project PersistenceChecks/StardewGallery.PersistenceChecks.csproj -c Release
```

On Windows, run `pwsh tools/Verify-Local.ps1 -GamePath "<game folder>"` for the build, both check suites, SMAPI runtime checks and packaging. See the [2.15.1 validation record](docs/RELEASE_2.15.1_ACCEPTANCE.md) for coverage and limitations.

### License

This project is licensed under the GNU General Public License v3.0. See [`LICENSE`](LICENSE) for the full terms.
