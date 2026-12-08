# 天才作家 · Awful Author 2

> 一个糟糕的mod，一个糟糕的作者。添加一个角色：天才作家，用各种糟糕的卡牌挑战尖塔吧。

《杀戮尖塔 2》本地移植版，面向 Steam `v0.114.0`，依赖 RitsuLib `0.6.17`。玩法由 BeySynal 设计。选人背景、立绘、卡图、纸质卡面底板、图标和「动人旋律」音轨来自获授权的塔 1 模组 JAR。

角色以 78 点最大生命、99 金币、10 张起始卡和「杰作」「拼图」开局。五张扩展牌注册在原生衍生牌池，归入图鉴「其它」。「测试用」有对应模型。「裁切」生成防御和剑。「炉石描述」按原版行动的 46 个结果槽位抽取。

另有两张占位先古技能牌。「古老牙齿」将「路径依赖」蜕变为「先古占位一」，「尘封魔典」给予已升级的「先古占位二」。两张牌目前均为 0 费，打出时没有额外效果，使用塔 2 自带的先古占位卡图 `ancient_beta`。

## 构建与安装

构建需要 PowerShell 7、.NET 9 SDK、Godot 4.5.1（含 Windows 导出模板）、Python 3.10+ 和 Pillow。订阅 RitsuLib 0.6.17 或更新的兼容版本，构建会直接使用工坊安装包里的 `0.114.0` 兼容程序集。游戏扫描的所有目录中，每个模组 ID 只保留一个副本。[RitsuLib 创意工坊](https://steamcommunity.com/sharedfiles/filedetails/?id=3747602295)

首次构建时，从本机的 `AwfulAuthor.jar` 与塔 1 本体 `desktop-1.0.jar` 提取卡图、立绘和音频。仓库包含导入脚本、Godot 场景与着色器、本地化和模组代码。以下路径按本机安装位置填写。

```powershell
python -m pip install Pillow
python tools/import_original_art.py 'D:/SlayTheSpire/mods/AwfulAuthor.jar' --base-game-jar 'D:/SlayTheSpire/desktop-1.0.jar'
pwsh -File build.ps1 -GameDir 'D:/Steam/steamapps/common/Slay the Spire 2' -Godot 'D:/Godot/godot_console.exe'
```

`STS2_GAME_DIR` 可代替 `-GameDir`。工坊包在其他 Steam 库时，用 `-RitsuLibDir` 或 `STS2_RITSULIB_DIR` 指向它的完整目录。安装时将 `dist/AwfulAuthor2` 复制到游戏的 `mods`，启用 Awful Author 2 和工坊版 RitsuLib。

原版对照使用 `AwfulAuthor.jar` `0.0.1`，SHA-256 为 `B061ACFD475F3799411927CD2FC53781D8B5DCCFBA29B3935FD149C30D0BCFD2`。

有一代出处的描述保留原文措辞，并按二代简中调整空格、标点、高亮、变量和图标。刻意设计的文本排布及关键字例外按原牌处理。已确认的差异以及尚需实测的边界统一记在[移植差异](PORTING_NOTES.md)，后续发现逐项补录。

## 维护入口

- `AuthorCard.cs` 放卡牌共用的结算和提示内容，`AuthorCardArt.cs` 处理两档卡图和原版卡面底板。能力牌的灰色补底在导入阶段完成。`tools/import_original_art.py` 遇到与已核对轮廓不同的原图时会保留原图并列出文件名，供人工判断。
- `CardPresentation.cs` 处理顶部标签、备注图标和风味文字外观。风味文字沿用原生提示框的背景贴图，只由 `art/flavor_tip.tres` 更改颜色。提示宽度、内边距和排列由游戏负责。
- `CharacterSelectRelics.cs` 复用原生选人页遗物条目，同时展示作家的两件起始遗物。战斗立绘的倒地及复活由 `Author.cs` 的 RitsuLib 动画状态接管。
- `LegacyCombatFx.cs` 从 `AttackCommand.WithHitVfxNode` 接入命中特效，声音由 Godot 播放并走原生 SFX 总线。`OriginalAttackFeedback.cs` 通过 RitsuLib 的攻击开始事件为作家使用的铁斩波和剑柄打击配置演出。
- `AuthorCardTrail.cs` 的鼠标尾迹在原生拖牌节点创建时附加。飞牌沿用二代场景，补丁只调整作家的场景实例。RitsuLib 0.6.16 的轨迹样式接口覆盖部分颜色属性，粒子渐变和换堆轨迹在这里处理。
- 验证外观时分别查看手牌与放大详情。后者应读取 `_p.png`。「无法兼容」触发时两处都应留空，`GunMu.png` 在包内保持缺失。

## 移植规则

- 启用 Boninall 的观者时，「路径依赖」走观者的平静和换姿联动，「白嫖」及转盘的「虔信」累积同一套真言，由观者处理神格。单独启用作家时，平静跨回合保留，切到神格时获得 2 点离场能量和 3 点入场能量。真言和转盘状态用塔 1 图集的状态图标，平静和神格分别复用「如水」图标和神格的眼形粒子。[Boninall 的观者](https://steamcommunity.com/sharedfiles/filedetails/?id=3747526116)
- 「原版套皮」出现在奖励中、战斗开始或进入手牌时会随机选择原版的六种替换结果。重刃、回收的两档卡图和原版攻击素材由导入脚本从塔 1 本体提取。
- RitsuLib 设置页保留原 JAR 的 20 项逐牌设置和扩展包开关。原 JAR 登记了扩展颜色的卡牌，但开关本身只有保存逻辑，移植沿用该行为。「独特玩法」存在于 JAR 的实验代码中，原版初始化也没有注册该牌。
- 取得「启动难题」时，随机为至多两张牌永久添加固有。奖励中出现「模型崩坏」时，处理首尾卡的伤害、格挡与效果数值。保存沿用 BaseLib 版的卡牌 ID 及永久修改字段，旧档由 RitsuLib 读取。
- 「Without Translation」每次开始拖动或选定出牌时重新掷伤害。原代码将四加上零到十五之间的整数。「无法兼容」根据已加载模组数结算伤害，原 JAR 缺少小概率换图引用的 `GunMu.png`。
- 「神谕打击」调用塔 2 的自动打出结算，抽牌堆里的跟打牌由此免费打出。
