# Stardew Gallery 2.15.0 · 沉浸式电影放映 / Cinema presentation

2026-12-18 · 本地构建 / Local build · [验收记录](RELEASE_2.15.0_ACCEPTANCE.md)

## 中文

导演模式的互动连播和自动影院默认开启新外观。普通单幕默认保留原来的对话界面。三个独立开关位于 GMCM → Stardew Gallery → 沉浸式电影放映。日常对话保持原样。

- **常规对白**　默认采用 2.39∶1 画幅。字幕位置和字号自动适配，空间不足时移入画面。单人只显示台词，多人默认搭配头像。两组都可以单独设置头像、姓名、两者或不显示。
- **纯粹观影**　控制栏静置约两秒后淡出，保留开场隐藏、定格和抓拍。双语需要可靠的同页配对，首版支持 QingGo.BilingualText 2.5.0。没有译文时只显示一行。确认先补字，再逐段阅读，长句不缩字、不自动折行。
- **互动抉择**　选项保留原回答、当初选择与可选好感提示。用鼠标、方向键或手柄选择。自动影院需要预选实际可见并且与当前题目一致。按键或滚动接管后等待玩家确认。
- **幕间卡**　深色章节标题和婚礼照片沿用确认跳过、Esc 或 B 结束的操作。四套主题与 18 项颜色可在标题界面预览。

可在 GMCM 单独关闭影院字幕与选项，让已安装的气泡或原版对话继续工作。画廊无法消除其他模组已绘制的更厚黑边。第三方世界层效果可能进入剧照。详见[配置说明](CINEMA_PRESENTATION_DESIGN.md)。

升级时保留配置、剧照、手账数据和历史数据库。回放仍限单人，沿用备份、禁存和恢复保护。游戏本身的快照不能撤销任意第三方文件写入和私有状态。

## English

Director mode uses cinema presentation for both interactive and automatic shows. Single replays keep their existing interface by default. GMCM → Stardew Gallery → Cinema presentation offers independent switches for Director mode, single replays and cinema dialogue. Daily conversations stay unchanged.

- **Dialogue** defaults to a 2.39:1 frame with automatic placement and sizing. Captions move into the picture when needed. A lone speaker has no label by default. With several speakers the current portrait appears. Set each group independently.
- **Viewing** keeps the existing freeze and photo controls. Captions support recognized same-page pairs from QingGo.BilingualText 2.5.0, with one line per language. Confirm to finish typing and then step through long lines without reducing the chosen size.
- **Choices** retain the original answers, previous-choice marks and optional friendship hints. Mouse, keyboard and controller navigation are supported. Automatic playback validates the visible selection before submission and lets you take over.
- **Interludes** show chapter titles and optional wedding photos. Confirm skips the card. Esc or B ends the show. Preview four themes and customize 18 colors in GMCM.

Turn off cinema dialogue to use the installed bubble interface or the game's default. Wider external bars may remain visible. World-layer effects can appear in photos. Keep configuration files, photos, user data and historical databases when updating. Single-player replay protections cannot undo arbitrary private mod state or external file writes.
