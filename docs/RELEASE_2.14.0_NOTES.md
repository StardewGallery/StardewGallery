# Stardew Gallery 2.14.0

2026-12-17 本地构建，未公开发布。详见[产品需求](REQUIREMENTS.md)、[导演手账与放映](DIRECTOR_MODE_DESIGN.md)和[兼容验收](RELEASE_2.14.0_ACCEPTANCE.md)。

## 中文

- **放映控制**　修复 Cinematic Events 的黑边盖住导演按钮的问题。控制栏与鼠标命中位置保持一致。启用“开场隐藏剧场控制栏”后，每幕开场隐藏，滑到原位置时两组同时出现，移开后延时淡出。单幕只有右侧控件。隐藏期间快捷键直接执行，必要的作答提示保留。
- **对话气泡**　移除触发 Dialogue UI Unboxed 冲突检测的绘制补丁。定格、拍照、选项好感提示和自动影院继续工作。预选目标没有实际显示时，放映会等玩家作答。修复已答问题的旧选项导致后续对白误停和提示残留的问题。
- **回放角色立绘**　在 GMCM 的 Stardew Gallery 页面选择“美化”或“原版”。两者仅作用于单幕、互动连播及自动影院中的 NPC 对话立绘。缺少原版资源时保留当前立绘。取消 `V`、回放对比按钮、长按和分屏。
- **导演模式**　单人开启“一键解锁全部”后，可选角色故事线、全部路线或自由片单，按幕预选版本与回答，保存多套剧本。全场共用快照和备份。恢复失败时先校验备份与原存档，第三方私有状态仍不保证恢复。
- **其他改进**　包含本地预览版的扫描诊断、存储保护、条件时段、天气和回放安全修复。详见[更新日志](../CHANGELOG.md)。

### 升级设置

保留 `config.json`、`event-photos/` 和整个 `user-data/`，包括 `director-scripts.json`。无需重置旧配置。没有 GMCM 时可手动编辑配置。旧 `PortraitCompareKeys` 不再读取。

| 配置 | 默认 | 其他可选值 |
| --- | --- | --- |
| `ReplayPortraitMode` | `Modded`，沿用当前美化 | `Vanilla`，回放使用游戏原版对话立绘 |
| `HideReplayControlsOnStart` | `false`，沿用开场显示 | `true`，每幕从首帧隐藏 |

最低要求为 Stardew Valley 1.6.15 和 SMAPI 4.5.2。兼容标识与入口文件不变。GMCM 和两个演出模组均为可选依赖。

## English

This local build includes Director mode and the storage, diagnostics and replay safeguards from the preview. Enable Unlock All in single player to create playlists and preset answers. Playback uses one backup per show. External mod state may persist after playback.

- **Cinematic Events**　Both control bars draw over the letterbox. Enable **Hide controls at the start of each scene** to reveal them on hover. They fade after the pointer leaves. Shortcuts and required answer prompts remain available.
- **Dialogue UI Unboxed**　The gallery no longer replaces dialogue drawing. Cinema waits for the player when a preset answer cannot be shown. Rows retained after an answer no longer stall the next line or leave friendship hints behind.
- **Replay portraits**　Select **Modded** or **Vanilla** in GMCM. This affects NPC dialogue portraits in single replays, Interactive and Cinema. Missing originals fall back to the current portrait. The `V` shortcut, comparison button and split view have been removed.

Keep `config.json`, `event-photos/` and all of `user-data/` when updating. Without GMCM, set `ReplayPortraitMode` to `Modded` (default) or `Vanilla` and `HideReplayControlsOnStart` to `false` (default) or `true`. The old `PortraitCompareKeys` setting is ignored.
