# 当前任务

目标：接入个人工作区共用开发环境，完成仓库克隆与编译验证。

## 完成情况

- [x] 从 StardewGallery/StardewGallery 克隆当前 2.10.0 源码，保留原有构建和协作约定。
- [x] 共用 .NET SDK 8.0.427 / .NET 6.0.36 运行时，并配置已安装 SMAPI 4.5.2 的游戏目录。
- [x] Release 主项目构建通过：0 警告、0 错误；EnableModDeploy=false。
- [x] Checks 的 `--appearance` 定向检查通过：63 项外观检查，并覆盖事件卡片焦点及画廊布局检查。
- [x] PersistenceChecks 项目编译通过，存在 net6.0 生命周期提示。

## 接手说明

环境验证日期：2026-11-03。工作区共用入口与当前环境的 NuGet、Steam 注册表探测兼容命令见 `../../50_TOOLS/dev/README.md`。本机游戏路径只保存在工作区工具的本地配置中，不写入本仓库。

本次未改产品代码，未启动游戏、修改存档、安装 Gallery 到 Mods 或发布。主项目构建产生的 ZIP 是中间产物，正式发布仍按 BUILDING.md 和打包脚本执行。

完整 Checks、PersistenceChecks 运行与游戏内验收尚未执行；现有完整检查会自动删除临时夹具，本次工具准备采用不含该清理步骤的外观检查。后续需要完整回归时，先使夹具清理遵守工作区分类归档约定。

下一项开发任务直接更新本文件；长期使用与产品资料继续保留在 README.md、BUILDING.md 和 docs/。
