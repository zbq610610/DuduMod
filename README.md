# 嘟嘟 (Dudu)

《杀戮尖塔 2》(Slay the Spire 2) 的原创角色模组。积攒嘟嘟能量，第 5 点时变身！

*A fan-made character mod for Slay the Spire 2. Text is mainly in Chinese.*

<img src="DuduMod/images/charui/char_select_char_name.png" width="132" alt="嘟嘟">

![战斗骨骼动画](docs/combat.png)

## 安装

推荐在 Steam 创意工坊订阅：[嘟嘟 (Dudu)](https://steamcommunity.com/sharedfiles/filedetails/?id=3852275283)

需要两个前置模组：
- [BaseLib](https://steamcommunity.com/sharedfiles/filedetails/?id=3737335127) 3.4.9 或更高
- [RitsuLib](https://steamcommunity.com/sharedfiles/filedetails/?id=3747602295)

> 本仓库的代码适配游戏 **v0.115.0**，可能比创意工坊版本新。

## 玩法

- **嘟嘟能量**：每个回合开始时获得 1 点。
- **变身**：回合开始时嘟嘟能量达到 5 点，变身 1 回合；回合结束时解除，并消耗 5 点嘟嘟能量。
- **升变**：变身期间，带有「升变」的牌会换上升变名字和卡图，部分牌的效果会大幅强化。

初始生命 61，初始牌组为 4 张打击、4 张防御、吉尔伽美嘟、嘟蛋人。共 113 张卡牌（含 22 张塔罗牌等生成牌）。

## 开发状态

早期版本。只有一部分牌有正式效果，其余标着「效果待定」的牌使用临时效果，完整列表见 [卡牌对照表.csv](卡牌对照表.csv)。药水、遗物效果和联机牌还在制作中。

欢迎在 Issues 里反馈 bug 和建议。

## 自己构建

需要：
- 已安装游戏，并在创意工坊订阅了上面两个前置模组
- .NET 9 SDK
- MegaDot（或 Godot mono）**4.5.1**

在工程根目录新建 `local.props`，填上自己的路径（例子见 `Directory.Build.props`），然后：

```
dotnet publish -c Release
```

编译结果会直接放进游戏的 `mods/DuduMod` 文件夹。

| 位置 | 内容 |
|---|---|
| `DuduModCode/` | C# 代码：角色、卡牌、能力、遗物、时间线、特效 |
| `DuduMod/` | 图片、场景、视频、文本 |
| `DuduMod/scenes/character/` | 战斗骨骼动画 |

## 制作

- 策划：zbq610610、Gott1stToT
- 代码：zbq610610
- 美术：Gott1stToT、Alrphas
- 文案：JosiahLBerry

本模组是粉丝作品，与 Mega Crit 无关。《Slay the Spire 2》的版权归 Mega Crit 所有。
