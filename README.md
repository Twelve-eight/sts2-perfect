# Perfect（完美）

为《杀戮尖塔 2》新增一张可无限升级的无色攻击牌 **Perfect（完美）**：2 费造成 6 点伤害并获得 6 点格挡，随卡组攻击/技能/能力牌实时联动，出厂自带专属 **Perfect 附魔**，拒绝一切其他附魔覆盖。

> **English**: Adds the infinitely upgradable colorless attack card **Perfect** (2-cost, 6 damage + 6 block, deck-type scaling, cumulative upgrade ladder) pre-attached with its own **Perfect Enchantment** so no other enchantment can overwrite it. Includes granular switches in *Settings → Mod Settings → Perfect* and an optional *Acts from the Past* (TimeWarp) compatibility patch.

- **Current Version**: `0.2.5`（built & verified against Slay the Spire 2 **`v0.114.0`**; `min_game_version: 0.111.0` is retained from earlier releases and **has not been runtime-verified on pre-`0.114.0` hosts (`[U]`)** — players on older game builds should upgrade to `v0.114.0` if load issues occur）
- **Steam Workshop**: [3798201953](https://steamcommunity.com/sharedfiles/filedetails/?id=3798201953)
- **Dependency**: [BaseLib](https://steamcommunity.com/sharedfiles/filedetails/?id=3737335127) `>= 3.4.5` ([GitHub Releases](https://github.com/Alchyr/BaseLib-StS2/releases))

## 特性 / Features

- **基础与卡组联动**：每张其他攻击牌 +2 伤害、每张其他技能牌 +2 格挡；打出时每张其他能力牌额外触发联动效果；每升一级 +2 基础伤害 / +2 基础格挡（无上限）。
- **累积升级天梯（`+1` 至 `+7+`）**：逐级解锁天生/回牌堆顶、易伤虚弱、下回合回能与永久成长、偷取增益、金币奖励、击杀溅射及更高阶循环效果。
- **专属附魔**：利用一卡一附魔机制出厂自带 `Perfect` 附魔，免疫路途附魔事件覆盖。
- **分组开关**：支持在 `设置 → Mod 设置 → Perfect` 独立控制总开关、卡牌开关、预附魔开关及可选的 [Acts from the Past](https://steamcommunity.com/sharedfiles/filedetails/?id=3746969593)（AFTP）时空吞噬者 TimeWarp 兼容补丁（修改后下次启动生效，兼容已有存档解析）。

## 安装 / Installation

- **创意工坊**：订阅 [Perfect](https://steamcommunity.com/sharedfiles/filedetails/?id=3798201953) 与 [BaseLib](https://steamcommunity.com/sharedfiles/filedetails/?id=3737335127)。
- **手动安装**：从本仓库 [Releases](https://github.com/Twelve-eight/sts2-perfect/releases) 下载压缩包，解压至 `<Slay the Spire 2>/mods/`，得到 `mods/Perfect/{Perfect.dll,Perfect.pck,Perfect.json}`（**请勿**同时启用工坊版与手动本地版）。

## 从源码构建 / Building from source

前置要求：**.NET 9 SDK** 与已安装的《杀戮尖塔 2》。

```bash
dotnet build mod/Perfect.csproj -c Release \
  -p:Sts2Path="<path-to-Slay-the-Spire-2>" \
  -p:CopyToModsFolderOnBuild=false
```

构建产物位于 `mod/.godot/mono/temp/bin/Release/Perfect.{dll,pck}`（配合 `mod/Perfect.json`）。详细设计与验证记录见 [DEVELOP.md](DEVELOP.md) 与 [DEVLOG.md](DEVLOG.md)。
