# 导演模式开发验收记录

> 本页记录 2.13.1 预览版。当前电影黑边、气泡和 GMCM 立绘设置的结果见 [2.14.0 兼容验收](RELEASE_2.14.0_ACCEPTANCE.md)。

2026-12-17，基于 2.13.1 工作区。交付为本地预览构建，版本与兼容标识保持原值。产品规则见[需求](REQUIREMENTS.md)第 4.4.1 节，使用流程见[导演模式说明](DIRECTOR_MODE_DESIGN.md)。

## 12 月 17 日扫描诊断修复

含分支的事件在导出 `catalog-latest.json` 时，复合键 `EventFragmentTarget` 无法直接用作 JSON 属性名。修复后 `ResolvedTargets` 逐项记录地点、键、翻译标记与脚本。写入成功后才替换旧报告并提示路径。该改动不改变运行时分支索引、剧情权限和存档。

- 主项目构建零警告、零错误，两套独立检查和 14 组 SMAPI 隔离检查通过。`--director` 现有 123 项断言，新增英文与简体中文游戏目录的内存导出检查。
- 已安装修复包并逐项核对 73 个包内文件。使用安装后的 DLL 重跑 `--assembly` 和 `--director`。通过实际 SMAPI 加载器写入并回读 1,463 条模拟事件，每条含两个跨地点同名分支。另验证静默替换、序列化失败及最终重命名失败时的日志、旧文件和临时文件。测试使用独立临时目录，未访问玩家存档。
- 安装时客户端仍在运行，本次没有重启客户端。玩家的实际内容包组合仍需在重启后确认新扫描产生有效的 `catalog-latest.json`。未对外发布。

| 修复构建 | SHA-256 |
| --- | --- |
| `StardewGallery-2.13.1-Director-diagnostics-fix.zip` | `0B2D2744CB487AB305A40220A9F5DDF2C4B88A2759879D5C803B30F1E8846DBC` |
| `StardewGallery.dll` | `70531BA74804D0CD98FEAACE43F3D3857B124B226EB73804C519C17F5CC04FE4` |

## 初版预览构建与可复核结果

- 在 Windows 使用 .NET SDK 8.0.427、.NET 6.0.36、Stardew Valley 1.6.15.24356、SMAPI 4.5.2、Harmony 2.2.2。
- 从仓库根目录执行 `./tools/Verify-Local.ps1 -GamePath "<游戏目录>"`。主项目 Release 构建 0 警告、0 错误。两套独立检查及 14 组 SMAPI 隔离检查全部通过。独立检查项目有既有的 `NETSDK1138` 目标框架支持周期警告。SMAPI 加载器识别到游戏补丁，接受构建 DLL，未调用 `Mod.Entry`。
- 打包通过 `tools/Package-Release.ps1`。把本次已校验的包按预览名称复制到本地交付目录，再复核两份 ZIP 的 SHA-256、包内 DLL 和 12 份翻译。共 73 项、7,625,446 字节。每种语言 782 键，其中导演模式 95 键。未包含玩家配置、剧照、用户数据或游戏程序集。

| 文件 | SHA-256 |
| --- | --- |
| `StardewGallery-2.13.1-Director-preview.zip` | `0CF365AE195272B4CDC3E4A133FEC9650D422847219BE7B0B5C465C4D029D70E` |
| `StardewGallery.dll` | `1D1ADD8B7BEC3803B21AAB1838B1B025BF8D592CC973BDCB29070BE0DEBD3E65` |
| 只读参考 `Stardew Valley.dll` | `7F1E5B8E58D2758B78570BA771BBEB03D33522F62188BF6C32EDF0CF626DEAEE` |

## 自动化证据

| 检查 | 本次结果与边界 |
| --- | --- |
| [导演逻辑](../Checks/DirectorChecks.cs) | 36 项。A 选 1 后走 B，回退后可走 D，全部路线按 ABCD，自由片单按 ACBD。覆盖原始记录遮蔽、重复幕去重或保留、中途资源失效、负向守卫、循环、数值排序、同 ID 异资产、只读触发规则桥接、延迟信件、过期预选和权限。 |
| [剧本存储](../PersistenceChecks/DirectorStoreChecks.cs)及[存档备份](../PersistenceChecks/ReplayBackupChecks.cs) | 临时数据与内存文件系统。覆盖剧本往返、重命名、删除、迁移、写入失败、读取重试、五份备份、损坏恢复及未来格式保护。另验证存档身份、文件清单、同长度改写、锁定、备份变更及重载失败。 |
| [导演运行时](../SourcesRuntimeChecks/DirectorRuntimeChecks.cs) | `--director` 121 项。在英文、简体中文游戏字典中各取 176 个数字 ID 根脚本，每份按资产与 ID 保留首个候选，生成 175 个故事节点。另用指定事件逐项核对路线与版本。该样本不代表全部动态补丁或所有同 ID 变体。 |
| [手账和输入](../SourcesRuntimeChecks/Stage4RuntimeChecks.cs) | `--stage4` 全组 281 项，包含三处入口、锁定拒绝、预选、重复幕、剧本管理、取消切换和删除确认、翻页与返回、切换语言后状态保留。1920×1080、1280×720、960×540、1024×768 下，手柄吸附开关均验证主控件边界、方向可达性和两组 HUD 按钮不重叠。无图形夹具替代字体测量、光标和贴图加载。 |
| [快照](../SourcesRuntimeChecks/ReplaySnapshotChecks.cs)及[生命周期](../SourcesRuntimeChecks/ReplayLifecycleChecks.cs) | `--replay` 42 项快照、7 项生命周期。真实游戏集合覆盖金钱、邮件、话题、已看记录、原背包实例及附件、增益时长。主动改变鱼饵消耗次数或增益时长后核验能报错。其他场景覆盖掉帧暂停、900 帧超时、外图残留和保护下退出。 |
| 其他运行时组 | `--assembly`、`--replay-effects`、`--replay-weather`、`--replay-speed`、`--controller-input`、`--keyboard-input`、`--gallery-drafts`、`--conditions`、`--save-data`、`--stage2`、`--stage3` 都已通过。 |

独立测试进程曾在 Harmony 卸载补丁的 JIT 路径发生 CLR 异常。仅对 `SourcesRuntimeChecks` 禁用分层编译后，连续四轮导演与菜单专项均正常退出，后续完整验证也正常退出。没有改动游戏或玩家 .NET 配置。

## 只读研究及剧情核对

用目标版本的游戏程序集核对 `Event.ParseCommands`、`Event.answerDialogue`、`Event.exitEvent`、`Event.DefaultCommands.Question/QuickQuestion/Speak/Fork/AddMailReceived/Mail/MailToday/QuestionAnswered`、`Dialogue.parseDialogueString/chooseResponse`、`NPCDialogueResponse` 构造函数、`DialogueBox.getCurrentString/performHoverAction/draw/receiveLeftClick` 和 `Farmer.addSeenResponse`。字典和程序集只用于本机验证，未拷贝到仓库或发布包。

- **莉亚**的聚焦样本顺序为 `50 → 51 → 52 → 992253 → 55 → 53 → 584059 → 54 → 3911124 → 3091462`。画展去 55 与 53，网店去 584059，提前结束且未产生路线标记时跳过两条。验证从邀请、画展和网店中途开始。51 的五个同编号回答能按行匹配，54 能读取本场路线。未假定所有婚后剧情都会回响这项选择。
- **山姆和艾利欧特**分别核对四种曲风、两条显式书籍分支与第三种默认体裁。**潘妮**核对装修与拒绝装修。等待话题过期的条件与拒绝装修的信件标记分别处理。
- 原版 `question` 读取一个问答参数，`quickQuestion` 可含空分支。无法安全匹配的提问交还玩家。测试使用原生问题、NPC 回答及对话框对象，在点击入口拦截并计数，验证高亮 48 帧、普通对白阅读间隔、重复文本分页、用户接手和防重复提交。未模拟完整的原版输入设备链路。
- 幕间测试手动设置演出观测点并推进生产协调器，覆盖自然结束、跳过、重演、上一幕、插页结束、复用原快照、跨图问题回调与两个壁炉开关、禁止保存、缺少最终备份时退标题。家具的天气和渲染回调由夹具跳过。没有实际启动客户端换图或加载正式存档。

## 实机待验

使用隔离的测试存档副本。每次开播记录初始地图、位置、朝向、时间、金钱、好感、任务、信件、回答、话题、已看记录、背包与工具附件。对照结束时状态，并检查 SMAPI 日志、备份清理和画廊返回页。以下项目尚未做客户端验收。

- [ ] 在未解锁、单人已解锁、联机和重新锁定状态检查三处入口。普通剧情单幕开关关闭时从手账播放普通故事，再返回详情页核对单幕限制。
- [ ] 莉亚现场选择画展、网店、提前结束。全部路线连续观看两条支线，给 4 心和 10 心指定不同版本。自由片单跨角色混入普通剧情和重复幕，保存后换测试存档打开。
- [ ] 验证山姆曲风、艾利欧特朗读、潘妮装修续篇。分别从已婚和未婚、不同农舍等级进入婚后故事，核对风险提示、现有婚礼照插页与无照片时的衔接。
- [ ] 现场检查 1x、2x、4x、原版跳过、主动切幕、定格、F8 抓拍归属、V 立绘对比、手动接手、失焦、换图与淡入淡出。检查实际字体、长文本、输入法、手柄吸附开关及高 UI 缩放。
- [ ] 在受控测试副本上检查正常结束、中途结束、启动失败以及恢复异常。确保全场只有一次备份，无法核验时不覆盖玩家文件。验证自然编年史不记录放映，分支鉴赏仅记录实际体验。
- [ ] 分别与 SVE、Ridgeside Village、East Scarp 组合实测。重点观察事件资源热更新、第三方问题框、扩展命令、回调及跨地图光源。原版快照无法保证还原第三方私有状态或外部文件。
