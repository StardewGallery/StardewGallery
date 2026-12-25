# 沉浸式电影放映

[2.15.1 正式版](https://github.com/StardewGallery/StardewGallery/releases/tag/v2.15.1)，2026-12-25。本文介绍[产品需求 4.4.2](REQUIREMENTS.md)中的四种放映画面。实际覆盖范围见[本版验收](RELEASE_2.15.1_ACCEPTANCE.md)。

## 使用与默认值

在 GMCM 的 Stardew Gallery 页面选择“沉浸式电影放映”。导演互动连播和自动影院都默认使用新外观，普通单幕默认保留经典界面。切换播放方式不会改动外观偏好。日常对白、自然触发事件、多人游戏和画廊手账不进入影院。沿用已有单人权限、剧本、禁存、备份、恢复和定格保护。

未装 GMCM 可在关闭游戏后编辑模组的 `config.json`。没有设置的字段采用下表默认值。

| 设置 | 默认 | 用途 |
| --- | --- | --- |
| `DirectorCinemaEnabled` | true | 导演连播使用影院外观 |
| `SingleReplayCinemaEnabled` | false | 单幕回放使用影院外观，不改变普通事件的回放权限 |
| `CinemaDialogueEnabled` | true | 影院接管字幕、题面和选项。关掉后仍保留画幅、顶栏及章节卡 |
| `CinemaBars`、`CinemaFadeHud` | true | 自绘上下黑边、控制栏静置淡出 |
| `CinemaAspectRatio` | 2.39 | 字符串，可选 Window、16:9、1.85、2.00、2.20、2.35、2.39、Custom、Percent |
| `CinemaCustomRatio` | 2.39 | Custom 时采用的数值，1.33–3.00 |
| `CinemaBarHeightPercent` | 9 | Percent 时单侧高度占窗口的百分比，0–20 |
| `CinemaSubtitlePosition` | Auto | Auto 自动适配、Letterbox 下黑边内、Picture 画面内 |
| `CinemaAutoSize`、`CinemaSubtitleScale` | true、100 | 自动适配或固定 80%–140%，GMCM 每档 5% |
| `CinemaBilingual` | true | 有可信同页译文时双语，否则单语。关闭时取主语言 |
| `CinemaAnimation` | Fade | 整句淡入 Fade、即时 Instant、逐词 Word、逐字 Typewriter |
| `CinemaFadeInMs`、`CinemaFadeOutMs` | 120、80 | 淡入 0–500 ms，自动阅读淡出 0–300 ms，4× 不使用淡入淡出 |
| `CinemaReadingSpeed` | 100 | 自动阅读速度 50%–200%，数值越大停留越短 |
| `CinemaBilingualExtra` | 15 | 双语额外停留 0%–50% |
| `CinemaKeepPortrait` | true | 同一角色连续发言或切换字幕段时避免头像反复淡入 |
| `CinemaCameraBuffer`、`CinemaCameraBufferMs` | true、350 | 加载 Cinematic Events 后按换人增加 0–1000 ms |
| `CinemaSingleSpeaker`、`CinemaSingleCustom` | Custom、None | 单角色默认只显示台词 |
| `CinemaMultipleSpeakers`、`CinemaMultipleCustom` | Portrait、Portrait | 多角色默认显示当前头像 |
| `CinemaPortraitSize` | Compact | 迷你圆角或 Standard 标准尺寸 |
| `CinemaTheme` | Gold | 暖金胶片 Gold、月夜银幕 Moon、森林暮色 Forest、高对比 Contrast |
| `CinemaBackdropOpacity` | 0.82 | 渐变暗幕不透明度，0.40–0.95 |
| `CinemaOutlineText`、`CinemaOutlineWidth` | true、1 | 主字幕和译文描边，1–3 个 UI 像素 |
| `CinemaColors` | 空对象 | 分项颜色使用 #RRGGBB。空值或非法值继承主题。GMCM 可在保存时清除全部覆盖色 |

每组发言者模式可选 Portrait、Name、Custom。选择 Custom 时才使用这一组的自定义值 None、Portrait、Name、Both。快捷模式会保留自定义内容。头像来源继续由 `ReplayPortraitMode` 的 Modded 或 Vanilla 决定。头像缺失或被禁用时保留正文，不自动打开姓名。旁白没有头像和姓名。

配色分为字幕 Text、Translation、Name、Outline、Backdrop、PortraitBorder，抉择 Choice、Selected、ChoiceText、Focus、Prompt，章节 Card、Title、Act、Line、Tip，顶栏 Control、Hover。GMCM 的预览使用实际的色板、字幕、胶囊和章节绘制函数，示例文本来自本地翻译。模拟双语预览不要求安装语言包。预览先按物理窗口与 UI 缩放计算画幅，再等比缩小。可切换单语、双语、黑边不足、选项、章节卡及顶栏，并独立切换多人预览。

GMCM 1.16 的“高级配色”显示 18 项实际色块、十六进制值及继承状态。右侧用示例展示每项颜色的用途。点项目名称进入调色页，取消“跟随主题”后 RGB 滑条才会生效。重新勾选只恢复这一项。切换主题保留自定义颜色，恢复全部可在保存前撤销。非法颜色只影响对应通道。跨页修改用独立草稿，保存才生效，取消丢弃未提交的影院设置。缺少分页接口时保留常规配置，分项色可写入 JSON。

## 四个画面

1. **常规对白**。按当前事件分支的明确 `speak` 与 `splitSpeak` 指令及实际说话者去重。演员表、归属、选项和旁白不增加人数。单人默认只显示“太阳快下山了。”。切幕、重演时重新识别。头像靠左，姓名只出现在主行。适配当前表情、原版和美化来源、Portraiture、DDFC 及 HD Portraits 元数据。
2. **纯粹观影**。黑边置于世界抓拍之后、菜单之前，字幕和胶囊在菜单内，控制条及曲名在 Overlays。静置 120 tick 后用 30 tick 淡出。开场隐藏优先，移到顶部可唤出。H 定格隐藏画廊各层，F8 保存世界图。保留上一幕、重演、下一幕、切换模式、结束、暂停和倍速。单幕允许跳过时顶部显示跳过，原右下鼠标区同时停用。
3. **互动抉择**。题面最后一段已显示、原生问题就绪后才开放按钮。胶囊可换行及滚动，显示当初选择和可选好感提示。淡金竖线指示焦点。可用鼠标、方向键、滚轮、手柄方向键和确认。画廊不改动原回答数组。两种导演模式都会核对题目和选项。影院长列表会先滚到预选项，重新绘制后再开始计时。高亮累计 48 个实际绘出的有效更新后才提交一次。选项连续 120 个有效更新未能完整绘出时交还玩家。滚轮、方向键或主动点击可接管，悬停和镜头移动不会取消预选。真实重排后保留当前选择并重验可见性。
4. **幕间过渡**。章节卡 96 tick，其中渐入渐出各 21 tick。已有婚礼剧照时，先显示 168 tick 的柔边照片和日期，渐入渐出各 30 tick。保留跳过幕数、标题和分支信息。确认跳过插页，Esc 或 B 结束。经典卡保持 84 和 150 tick。

## 画幅与字幕

按输出宽 W、高 H 与比例 R 算单侧高度 `max(0, round((H - W / R) / 2))`，再投影到当前 UI 视口。窗口比目标更宽时不加左右黑边。默认 2.39∶1 在 1280×720、1280×800、1920×1080、3440×1440 下分别约为 92、132、138、0 像素。单独使用时约 24 tick 滑入，多幕保持。加载外部黑边组件时直接画到目标位置。自己画的范围优先，无法擦去其他模组已画出的更厚黑边。退出不推迟原有恢复。

默认根据实际行高、头像、内边距和描边从 100% 逐档适配至 80%。仍放不下则整组移入画面并恢复基准字号。指定下黑边时允许局部向上补黑，无黑边时放入画面。固定字号不会因句长自动变小。

首版读取已加载的 QingGo.BilingualText 2.5.0 配置。仅在当前生效脚本和原生页出现可辨识的双语分隔、两侧文字与语言相符时拆分。按当前游戏语言优先，否则沿用包内顺序。跨页、未知模式、缺失译文或多个分隔按单轨保留。不会联网翻译或跨页拼接。相同文字体系的语言仍可能遇到歧义。

主字幕、译文各一行，不自动折行。按实测宽度依次优先句末、停顿、词边界、Unicode 字素。双轨共用段号，短轨无法再分时保持其末段。确认先补全正在显示的段，再逐段替换，直到最后一段已显示才翻原生页。整句淡入使用平滑曲线，逐词和逐字用同一动画进度驱动两条字幕。短轨保留末段且不再次淡入。原生菜单就绪并显示后补齐原生文字游标，分段期间不触发原生翻页。手动确认直接结束当前动画或前进一段。

## 自动推进与双语计时

单幕及互动连播遵守 `AutoAdvanceDialogue`，默认关闭，打开后 1×、2×、4× 均可推进。自动影院始终推进。普通对白开关不影响预选，单幕没有自动作答。互动连播只执行明确预选，自动影院按剧本设置处理未预选的普通问题。关键问题、未知回调、版本不一致、题目或选项无法核验时均等待玩家。相同题目的重复预选无效。单道题失效不影响另一道有效预选。操作按原游戏逻辑提交，保留分支和好感处理。

每个实际游戏更新至多推进一次。文字显示完成后开始计时，中文、日文和韩文分别按约 7、6、7 字每秒估算，英文按 3.5 词每秒，其他已支持的欧洲语言约 3 词每秒，未知语言按字素估算。加上起读时间与标点停顿，单轨限制在 1.5–6 秒。双语取较慢的轨道加补偿，最多 7 秒。再除以阅读速度与回放倍速，至少保留 27 个更新周期。定格、失焦、转场、子菜单和玩家自由控制期间暂停。选择题的高亮独立计时。

支持 BilingualText 2.5.0 自带的 `en-zh`、`de-en`、`ja-zh`、`ko-zh`、`en-ja`、`es-en`、`fr-en`、`ru-en`、`pt-en`、`tr-en`、`hu-en`、`it-en`。组合由语言包选择。缺省配置沿用语言包的英中顺序，游戏语言为中文时中文在上。只有一条可信文本时不预留译文行。

## 运镜与黑边

镜头控制交给 Cinematic Events。影院比较实际输出尺寸除以 UI 缩放后的预期宽高，过滤每轴至多 2 像素的世界镜头取整误差。其他尺寸按真实视口重新排版，保留原生页、阅读位置和手动接管状态。画幅、字幕和选项命中共用坐标。仅在发言者切换时给首段增加一次阅读缓冲。没有外部镜头完成通知，缓冲不会阻止手动推进。

Event Black Bars 会把黑边画入世界层，透视镜头可能把它一起旋转。建议单独停用 Event Black Bars，保留 Cinematic Events 和画廊。Cinematic Events 1.1.0 自带的黑边没有独立开关，画廊无法抹掉更宽的外部黑边。使用 Unboxed 时同时加载 Dialogue Box Redesign 可能互相覆盖，建议只保留一种日常对白界面。画廊不会修改这些模组。

## 兼容与诊断

`CinemaMenuFactory` 仅在游戏七个对白入口的精确构造点路由到 `CinemaDialogueBox`。当前事件必须由画廊持有且未进入恢复。游戏继续执行 update、翻页、作答和事件回调。没有给 SMAPI、第三方 Mod、DialogueBox.draw、drawBox 或 drawPortrait 安装画廊绘制补丁。非标准入口继续走原有界面。

画廊显式关闭时使用普通对话链。影院绘制或输入失败时归还选项区域，当前对话使用基础绘制，本幕后续菜单回到普通创建链，下幕重试。Unboxed 是否显示气泡取决于其版本和设置。用 SMAPI 日志中的 `[Cinema]` 筛选，故障按幕与原因限频。打开调试诊断后可查 `StardewGallery/diagnostics/replay-latest.json` 的 Cinema 字段。记录当前模式、自动继续、有效倍速、阻塞原因、读时、段号、语言组合、镜头与视口、预选高亮、提交行和回退原因。命令只保留操作名。状态变化合并写入，重复日志按幕和原因限频。

视觉方向参考 [Gleb Zhynko 的 Event Black Bars 和 Dialogue Box Redesign](https://github.com/gzhynko/stardew-mods)（0BSD）。未捆绑其实现、素材或第三方立绘。
