# Stardew Gallery 2.13.1

2026-12-10 发布。需求依据：[REQUIREMENTS.md](REQUIREMENTS.md)。

## 中文

### 修复与加固

- **回放异常退出保护**：进入恢复流程时，在存档保护仍激活状态下主动安全退出仍挂载于当前地点的回放事件并清理非当前地点的残留引用；恢复状态机在存在活动事件或残留事件引用时绝不提前结束解除 `ReplaySaveGuard`，若持续无法清理则超时触发 `FailSafe` 回滚备份。
- **纯只读剧情变体条件探针**：同 ID 多变体事件筛选不再调用游戏原生 `GameLocation.checkEventPrecondition`，改为统一通过画廊纯只读条件引擎（含白名单内只读 `SafeGameQuery`）求值，杜绝第三方 Mod 覆写原版前置条件委托或补丁原生检查在浏览画廊时被触发。
- **八音盒试听曲目清理**：停止试听时仅移除本次试听曲目本身（且仅当试听前玩家未听过），不再误删试听期间正常解锁的其他曲目。
- **详情页回放检查性能**：详情页每帧评估回放按钮状态时直接复用当前会话目录快照（已看或已解锁条目直接短路），消除每帧重建全事件索引的开销。
- **编年史写入失败重试**：自然触发剧情首次落盘遇到单次瞬态 I/O 异常时，保留首次观察到的农场日期并在后续非回放帧按退避策略自动重试，避免永久漏记首次观看日期。
- **发布打包与本地验证加固**：`tools/Package-Release.ps1` 新增 `UniqueID`、`EntryDll` 一致性及主 DLL 存在且非空校验；`tools/Verify-Local.ps1` 补全 `--stage2`、`--stage3`、`--stage4`，一键执行全部 13 组 SMAPI 运行时回归检查。

### 更新说明

保留 `config.json`、`event-photos/` 和 `user-data/`。12 种语言保持各 685 个翻译键，玩家数据格式保持兼容。迁移版的模组标识为 `Ayulog.StardewGallery`，升级步骤见 [README](../README.md#安装与可选配置)。

## English

### Fixes & Hardening

- **Replay restore guard against attached events**: Entering restore now proactively exits an attached replay event while `ReplaySaveGuard` is still active and detaches stale references on non-current locations. Restore transitions and completion now strictly require no active or attached event, escalating to `FailSafe` on timeout instead of disarming save protection early.
- **Pure read-only variant precondition probing**: Same-ID event variant selection no longer calls `GameLocation.checkEventPrecondition`. It now uses the gallery's pure read-only condition evaluator (including whitelisted read-only `SafeGameQuery` clauses), preventing third-party precondition overrides or patches from running while browsing the gallery.
- **Scoped jukebox cleanup**: Stopping a jukebox preview now removes only the previewed cue (and only if it was not already in `songsHeard` beforehand), preserving any songs legitimately unlocked during playback.
- **Detail-page replay access caching**: Detail-page replay button checks now reuse the active session catalog snapshot and short-circuit already-seen or unlocked entries, eliminating per-frame `ResolvedEventIndex` rebuilds.
- **Chronicle transient write retry**: A transient I/O error while saving a newly observed story no longer drops its first-seen date; the observer retains the original observed farm date and retries with bounded backoff on subsequent non-replay ticks.
- **Packaging and local verification checks**: `tools/Package-Release.ps1` now verifies matching `UniqueID`, `EntryDll`, and a non-empty entry DLL in the build archive, and `tools/Verify-Local.ps1` now executes all 13 SMAPI runtime check modes including `--stage2`, `--stage3`, and `--stage4`.

### Updating

Preserve `config.json`, `event-photos/`, and `user-data/`. All 12 locales retain 685 keys, and player data formats stay compatible. The migrated build uses `Ayulog.StardewGallery`. See [installation instructions](../README.md#installation--optional-dependencies) when upgrading.
