# Stardew Gallery 2.14.0 · 导演模式 / Director mode

> 2026-12-17 · [下载 / Download](https://github.com/StardewGallery/StardewGallery/releases/download/v2.14.0/StardewGallery-2.14.0-Nexus.zip) · [English](#english)

## 中文

现在可以一口气看完一位村民的故事，也可以把不同角色的剧情排在一起，保存成自己的剧本。同一幕想看另一种选择？重演这一幕，换个回答，再看看故事会走向哪里。

### 新增导演模式

在单人游戏中，先到画廊首页开启当前存档的**一键解锁全部**。从首页的**导演模式**打开剧本库，从个人相册点**导演连播**生成角色故事线，或在剧情详情页点**从本幕连播**，直接从想看的那一幕开始。

| 编排方式 | 放映效果 |
| --- | --- |
| **故事线** | 跟随本场回答，播放对应的后续剧情。 |
| **全部路线** | 连续观看不同支线，共用的前置剧情只放一次。 |
| **自由编排** | 混排不同角色的好感剧情和普通剧情，自定顺序，重复同一幕或加播另一版本。 |

**互动连播**由你现场作答。**自动影院**支持 1×、2×、4× 自动翻页，先高亮预选回答，再确认选择。关键问题没设答案、选项对不上或预选项不可见时，放映会暂停，等你作答。普通问题默认也等你选择。你可以在放映设置中改为“普通问题沿用原回答，无记录选第一项”。原回答有歧义时仍会暂停。

| 放映操作 | 键盘 | 手柄 |
| --- | --- | --- |
| 上一幕 | `PageUp` | `LT` |
| 重演 | `Home` | 按下左摇杆 |
| 下一幕 | `PageDown` | `RT` |
| 切换放映模式 | `Tab` | `Y` |
| 结束放映 | `End` | `Back` |

游戏自带的“跳过”只跳过当前幕。已保存的剧本可在本机多个存档间共用，重新锁定画廊也会保留。

### 电影黑边、气泡与立绘

- **Cinematic Events**　修复电影黑边遮住导演按钮的问题。左右控制栏保留原位置。
- **Dialogue UI Unboxed**　恢复气泡对话。修复回答后普通对白误停、上一题好感提示残留的问题。
- **开场隐藏剧场控制栏**　在 GMCM 中默认关闭，移动鼠标即可唤出。开启后，每幕从开场就隐藏控制栏和曲名，只有滑到任一控制区才会同时显示两组按钮。移开约 3 秒后开始淡出。单幕回放只显示右侧一组，隐藏时快捷键仍可用。
- **回放角色立绘**　在 GMCM 中选择“美化”（默认）或“原版”。只改变回放中的 NPC 对话立绘，地图小人、相册和日常对话保持原样。没有原版立绘的角色沿用当前立绘。已移除 `V` 快捷键、对比按钮和长按分屏。

**窗口大小提示**　Cinematic Events 1.1.0 按剧情开场时的窗口高度计算黑边。放映中最大化或还原窗口后，黑边可能沿用原来的厚度。先调好窗口再开播即可。若已调整窗口，可重新开始放映。

### 回放保护与其他修复

- 为保护存档，进入动态矿层后需先离开矿层才能开始回放。整场放映共用一份备份，期间禁止保存。恢复异常时，只有原存档和备份通过校验才会重载，否则保留备份并返回标题。重载会丢失上次保存后的进度，其他模组的私有状态也可能无法恢复。
- 加强编年史、分支记录、剧照和收藏的数据保护。修复含分支剧情的扫描报告导出失败，改进偶遇时段判断和回放地点的天气处理。

### 升级须知

需要 Stardew Valley 1.6.15+ 和 SMAPI 4.5.2+。更新时保留 `config.json`、`event-photos/` 和整个 `user-data/`，其中包括导演剧本 `director-scripts.json`。无需重置配置。

未安装 GMCM 时，可在 `config.json` 中将 `HideReplayControlsOnStart` 设为 `true` 开启隐藏，或将 `ReplayPortraitMode` 从 `Modded` 改为 `Vanilla` 使用原版立绘。旧设置 `PortraitCompareKeys` 已停用。

## English

Watch a villager’s story from start to finish, or mix scenes from several characters into a script you can save. To explore another outcome, replay a scene and give a different answer.

### Director mode

In single player, enable **Unlock all** for the current save on the gallery home page. Open **Director mode** for your script library, choose **Direct a series** in a character album, or select **Start here** on a story detail page.

| Order | What plays |
| --- | --- |
| **Story** | Follow the branches that match your answers during the show. |
| **All routes** | Watch different branches in sequence, with shared prerequisites playing once. |
| **Custom** | Mix heart events and ordinary stories across characters, change their order, repeat scenes or add another version. |

In **Interactive** mode, you choose each answer as it comes up. **Cinema** turns pages at 1×, 2× or 4× and highlights preset answers before submitting them. It waits for you if a key question has no preset, the choices have changed or the selected row is hidden. Ordinary questions also wait by default. In playback settings, you can opt to reuse your original answer or pick the first option if no answer was recorded. Ambiguous answers still pause playback.

| Playback control | Keyboard | Controller |
| --- | --- | --- |
| Previous scene | `PageUp` | `LT` |
| Repeat | `Home` | Left stick click |
| Next scene | `PageDown` | `RT` |
| Switch modes | `Tab` | `Y` |
| End show | `End` | `Back` |

The game’s Skip button skips just the current scene. Saved scripts are shared across local saves. Locking the gallery again preserves them.

### Letterboxing, bubbles and portraits

- **Cinematic Events**　Director controls now appear above the letterbox bars in their usual positions.
- **Dialogue UI Unboxed**　Dialogue bubbles work again. After answering a question, playback continues through ordinary replies and clears the previous friendship hints.
- **Hide controls at the start of each scene**　Off by default in GMCM. Normally any mouse movement reveals the controls. When enabled, each scene starts with the controls and music title hidden. Hover over either bar’s usual position to reveal both. They begin fading about three seconds after you move away. Single scenes use only the right bar. Shortcuts work while hidden.
- **Replay portraits**　Choose **Modded** (default) or **Vanilla** in GMCM for NPC dialogue portraits during playback. Map sprites, albums and everyday dialogue stay unchanged. Characters without a vanilla portrait keep their current one. The `V` shortcut, comparison button and split view have been removed.

**Window size**　Cinematic Events 1.1.0 calculates bar height when a scene starts. Resizing the window during playback can leave the bars at their previous height. Set the window size before starting, or restart playback after resizing.

### Replay safeguards and fixes

- Leave dynamic mine floors before starting a replay. One backup covers the show and saving is blocked throughout. If recovery fails, the gallery reloads only after verifying both the save and backup. Otherwise it keeps the backup and returns to the title screen. Reloading loses progress since the last save. Other mods’ private state may persist.
- Improved protection for chronicles, branch progress, photos and favorites. Fixed scan report exports for branching stories and improved encounter time checks and replay weather.

### Updating

Requires Stardew Valley 1.6.15+ and SMAPI 4.5.2+. Keep `config.json`, `event-photos/` and all of `user-data/`, including `director-scripts.json`. No configuration reset is needed.

Without GMCM, set `HideReplayControlsOnStart` to `true` to start with hidden controls or change `ReplayPortraitMode` from `Modded` to `Vanilla` for original portraits. The old `PortraitCompareKeys` setting is ignored.

[导演模式详解 / Director guide](DIRECTOR_MODE_DESIGN.md) · [更新日志 / Changelog](../CHANGELOG.md) · [兼容验收 / Validation](RELEASE_2.14.0_ACCEPTANCE.md)
