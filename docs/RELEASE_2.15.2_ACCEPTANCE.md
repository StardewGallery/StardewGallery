# Stardew Gallery 2.15.2 更新检查验收

2026-12-26 · [版本说明](RELEASE_2.15.2_NOTES.md)

## 本地安装包

- 使用 .NET SDK 8.0.427、Stardew Valley 1.6.15 和 SMAPI 4.5.2 运行 `tools/Verify-Local.ps1`。Release 构建、Checks、PersistenceChecks、14 组运行时检查和打包全部通过。检查项目仍有 .NET 6 已结束支持的 `NETSDK1138` 提示。
- 将安装包解压到临时目录，用 SMAPI 4.5.2 的 `ModToolkit.GetModFolders` 读取清单。`UpdateKey.Parse` 对 `Nexus:52588` 和 `GitHub:StardewGallery/StardewGallery` 均返回有效结果。清单和程序集版本均为 2.15.2，模组标识及入口保持不变。
- 与本地 2.15.1 发布包逐项比较，两个包均有 73 个文件。仅 `manifest.json`、`StardewGallery.dll`、`README.md` 和 `CHANGELOG.md` 的内容发生变化。
- `StardewGallery-2.15.2-Nexus.zip` 的 SHA-256 为 `1B0FC1E39329ABD871800381264351734D11B45616C5E206809DC5B95659CA5C`。

## 发布前线上查询

向 SMAPI 官方 `/api/v3.0/mods` 接口查询 `Ayulog.StardewGallery`，以 2.14.0 模拟已安装的旧版本。

| 更新来源 | 本次返回 |
| --- | --- |
| 仅 GitHub | 建议更新到 2.15.1，指向 GitHub Releases |
| 仅 Nexus Mods | `Found no Nexus mod with this ID.` |
| 两个来源 | 建议更新到 GitHub 的 2.15.1，同时报告上述 Nexus 错误 |

查询时，[Nexus Mods 52588](https://www.nexusmods.com/stardewvalley/mods/52588) 对访客显示 `Not published`。本次验证了 GitHub 在 Nexus 页面尚未公开时仍能提供更新。未启动游戏或上传发布包。

待页面公开且 SMAPI 刷新后，分别使用两个更新键及其组合，以 2.15.1 模拟旧版本，核对各站的公开版本和建议下载链接。2.15.1 的原始清单只列出 GitHub，需在 GitHub Releases 发布 2.15.2 才能通过原有更新键通知这些玩家。
