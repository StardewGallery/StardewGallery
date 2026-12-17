# Stardew Gallery 2.14.0 兼容验收

2026-12-17，Windows 发布前验证。本页的实机、安装和文件哈希记录对应本地预览构建。正式构建的安装包及 SHA-256 见 [GitHub Release](https://github.com/StardewGallery/StardewGallery/releases/tag/v2.14.0)。范围见[需求 4.4、4.4.1、4.10](REQUIREMENTS.md)和[更新说明](RELEASE_2.14.0_NOTES.md)。以前的导演预览记录保留作版本对照。

## 原因与改动

### Cinematic Events

旧版左侧放映按钮在 `Rendered` 绘制。实装版 Cinematic Events 的 `EventForeground.Begin`、`EventForeground.Hud` 和 `ModEntry.DrawBars` 参与电影黑边绘制。`Geometry.BarHeight` 对应约 9.5% 的屏幕高度。游戏 `Game1.DrawOverlays` 在 UI 渲染目标内发出 `RenderSteps.Overlays` 的完成通知。根据绘制顺序推断，旧按钮可能进入稍后被 UI 黑边覆盖的世界画面。

现在两组控件和曲名统一在低优先级的 `RenderedStep` 回调中绘制，仅处理 `RenderSteps.Overlays`。沿用原有按钮矩形计算显示与点击区域。每个新事件对象重新初始化可见性，避免鼠标停在上一幕的“重演”位置时下一幕闪现。开场隐藏启用后，仅鼠标进入控制区才唤出。离开 180 帧后用 30 帧淡出。必要作答提示独立于控制栏。

### Dialogue UI Unboxed

历史启动日志出现 `Another mod replaces DialogueBox.draw; retaining its original UI for safety.`。`ModEntry.AuditPatches` 在启动后及每 300 tick 复查。`DialoguePatches.HasReplacementConflict` 检查 `DialogueBox.draw(SpriteBatch)` 上其他所有者的布尔前置补丁和转译器。旧画廊的前置补丁即使返回放行也会触发此检查。冲突与玩家是否按过 `V` 无关。

- 新版画廊不再补丁 `DialogueBox.draw`。只在画廊实际回放的活动对话中，借助游戏的 `Game1.DrawMenu` 处理定格和临时高亮。菜单绘制与 `DialogueBox.update` 期间可临时设置 `Dialogue.overridePortrait`，在终结器恢复，保留其他组件后续写入。独立内容缓存按幕释放。`Dialogue.getPortraitIndex` 只钳制画廊加载的原版纹理帧。
- `PresentationController.PrepareCore` 会读取立绘覆盖，`NativePortraits.Apply` 会按纹理名称继续匹配高清资源。为此独立加载的原图不使用共享资产名。`PresentationController.ApplyClickableBounds` 会更新 `responseCC` 并把不可见行移出屏幕。`DialoguePatches.Click` 在坐标为零时保留预选。影院高亮 48 帧，提交前核对实际绘制结果与目标行边界。未绘制、行不可见或内容不匹配时交还玩家。
- 实机发现游戏 `DialogueBox.checkDialogue` 清除 `isQuestion` 后，普通回复仍可能带有上一题的 `NPCDialogueResponse` 数组。现在同时核对 `Dialogue.isCurrentDialogueAQuestion()`，保留原生答题停顿和未知选项菜单保护。好感提示仅在当前问题的实际可见行绘制。

上述第三方行为来自对本机对应程序集的只读核对。未找到匹配版本的公开源码。画廊未给 SMAPI 或第三方 Mod 的内部方法打补丁，未分发第三方文件。

## 版本与校验

| 程序集 | 版本 | SHA-256 |
| --- | --- | --- |
| Stardew Valley | 1.6.15.24356 | `7F1E5B8E58D2758B78570BA771BBEB03D33522F62188BF6C32EDF0CF626DEAEE` |
| StardewModdingAPI | 4.5.2.0 | `5E4C51BB3CD6616F5ADCB804769DBB7C6872B2478FAB786FB4CA00C72C7456BF` |
| CinematicEvents | 1.1.0.0 | `3EEAD08756DA7535701CE93A15B80E1FA208F3307ADE1000E4503E8B635C6DD7` |
| DialogueUnboxed | 1.1.7.0 | `0AB648ACBDB847820CDB2380F4342A738F132651156790FAE58548BEB800B207` |
| StardewGallery 旧诊断修复包 | 2.13.1.0 | `70531BA74804D0CD98FEAACE43F3D3857B124B226EB73804C519C17F5CC04FE4` |
| StardewGallery 本地版 | 2.14.0.0 | `0BD46525C0DCDA991412504A65BD5AB9E0355A1205BAA46C447596C39F19C5AC` |

## 实机组合

使用 SMAPI 真实游戏客户端、独立 Mod 目录、GMCM 1.16.0、中文 1280 × 720 和演示农场副本。临时测试程序通过画廊自己的放映入口和控制方法驱动莉亚事件 `50`。每 300 tick 记录绘制补丁所有者，分别保存 UI 图层和游戏内无界面剧照。没有用玩家日常存档作测试，也没有把测试程序打入安装包。

| Cinematic Events | Dialogue UI Unboxed | 观察结果 |
| --- | --- | --- |
| 开 | 开 | 黑边上方可见两组按钮，气泡、选项、高亮与提示正常。原版与美化均保留气泡 |
| 开 | 关 | 黑边上方可见两组按钮，原版对话框与选项正常 |
| 关 | 开 | 气泡和选择交互可用。靠近顶部的气泡有时与显示中的固定按钮相交，开场隐藏可避免常驻遮挡 |
| 关 | 关 | 原版对话框与两组按钮正常，无新增对话绘制替换 |

四组最终测试均通过，使用的 DLL 与安装包一致。临时配置带旧 `PortraitCompareKeys` 键，实机读取后该键已移除，保留已有的自动推进、好感提示等设置。安装时没有主动改写玩家的配置文件。没有 SMAPI 错误、致命错误或 Unboxed 绘制冲突。隔离启动禁用更新检查、内容完整性检查和终端，日志含对应提示。

1. 互动放映中观察两组按钮、幕次、曲名、定格、恢复和 4x。定格时隐藏画廊控制、跳过与对白，抓拍得到无界面剧照。电影黑边仍由 Cinematic Events 管理。
2. 启用开场隐藏后重演及单幕回放，核对开场透明度、实际悬停区域和淡出。除游戏读取的鼠标位置外，测试还向画廊的状态对象输入左右热区坐标。单幕没有左栏。
3. 自动影院正确高亮第二项，提交后继续播放两句 NPC 回复，命令从 50 推进到 52，已答题目的好感提示与等待提示消失。另一次双模组测试确认未预选关键问题时停下等玩家选择。
4. 在演示进程中对莉亚立绘添加临时色标。美化档显示色标，原版档无色标，退出回放后通过游戏发起的日常对话再次显示色标。地图小人使用现有游戏资源。
5. 验证结束放映、单幕跳过两条路径。每次恢复后的地点、金钱、时间和画廊活动状态正确。结束后核对演示档两个文件的 SHA-256 与测试前相同，并从游戏存档列表移出副本。

## 构建、安装与覆盖边界

- 使用 .NET SDK 8.0.427、.NET 6.0.36 和 Harmony 2.2.2。`tools/Verify-Local.ps1` 完成主项目构建、Checks、PersistenceChecks、全部 14 组 SMAPI 隔离检查和打包。主项目零警告零错误，独立检查项目有目标框架支持周期警告 `NETSDK1138`。12 个语言文件各 782 键，逐键核对占位符一致。
- 立绘逻辑 725 项、阶段二逻辑 239 项。运行时 `--director` 131 项、`--stage2` 39 项、`--stage4` 289 项、`--replay-speed` 36 项。覆盖不可见行、未绘制预选、玩家接管、按键与缩放布局、回复残留、回放中断与恢复失败等。控件布局另检查 1920 × 1080、1280 × 720、960 × 540、1024 × 768。
- 本地预览包 `StardewGallery-2.14.0-Nexus.zip` 的 SHA-256 为 `6101C4296DD17FB7F5C116046714DE41D584A60E2AFC95B21D374E7F5E1A7B17`。保留原目录的完整备份，在游戏 Mods 目录外完成准备和校验后切换。逐项核对安装包 73 个文件，并确认旧配置、74 个剧照相关文件和 11 个玩家数据文件的哈希不变。直接使用安装后的 DLL 再跑全部 14 组检查通过。该预览包仅用于本地测试。
- 组合测试覆盖上述特定版本与演示场景。未用玩家完整 Mod 列表、真实手柄或 Steam Deck 运行，未逐个实测 Portraiture、DDFC、HD Portraits 等外观框架和所有语言排版。其他替换对话绘制的 Mod 仍可能使 Unboxed 回退。不得将隔离检查视为任意第三方状态都能恢复的保证。
