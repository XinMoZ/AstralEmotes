<div align="center">

# AstralEmotes · 杀戮尖塔 2 联机标记与表情

**点一张牌给队友看，标记要集火的敌人，或发个表情回应。**

[![Steam Workshop](https://img.shields.io/badge/Steam%20Workshop-3799007500-1b2838?logo=steam)](https://steamcommunity.com/sharedfiles/filedetails/?id=3799007500)
[![Version](https://img.shields.io/badge/version-0.7.13-blue)](AstralEmotes.json)
[![MIT](https://img.shields.io/badge/Code-MIT-green)](LICENSE)
[![Multiplayer](https://img.shields.io/badge/Multiplayer-Steam%20%26%20ENet-orange)](#联机兼容性)

[English](README.md) | **简体中文**

</div>

---

## 安装

**Steam 订阅** · 在[创意工坊](https://steamcommunity.com/sharedfiles/filedetails/?id=3799007500)订阅 AstralEmotes，在游戏中启用模组后重启。

**手动安装** · 将发布包里的整个 `AstralEmotes/` 文件夹解压到游戏的 `mods/` 目录，启用后重启。装过旧版 `SpireEmotes` 的玩家请先移出旧版。

## 游戏内操作

| 功能 | 操作 |
| --- | --- |
| **标记目标** | 按 <kbd>Alt</kbd> 后点击卡牌、药水、遗物、敌人、地图地点或奖励。按 <kbd>Esc</kbd> 取消。 |
| **查看详情** | 将鼠标移到消息中的卡牌、药水或遗物名称上，即可预览卡面或物品说明。 |
| **表情与定型文** | 用右上角的按钮发送《星引擎 Party》表情或定型文。点击表情右下角的 ★ 可收藏或取消收藏。 |
| **文字聊天** | 按 <kbd>Enter</kbd> 或点击 **↵** 打开输入框，再按 <kbd>Enter</kbd> 发送。 |

在 **RitsuLib** 或 **游戏设置 → 常规** 中调整表情分类、快捷键和消息停留时间。其他模组使用 Enter 聊天时，可点击 **↵** 或另设快捷键。

## 联机兼容性

| 房间类型 | 谁需要安装 AstralEmotes？ |
| --- | --- |
| **Steam** | 需要互发消息的玩家。队友之间直接通信，房主可不安装。 |
| **ENet / 局域网** | 房主和需要互发消息的玩家。消息由房主转发。 |

两种房间都允许未安装 AstralEmotes 的玩家加入。[近期版本更新](release/README.md)

---

## 编译与测试

在 Windows 上安装 .NET 9 SDK 和游戏。项目使用 Godot.NET.Sdk 4.5.1，直接引用本机游戏程序集。在仓库根目录执行以下命令。

```powershell
$env:STS2_GAME_DIR = 'C:\Program Files (x86)\Steam\steamapps\common\Slay the Spire 2'
dotnet build AstralEmotes.csproj -c Release
dotnet run --project tests/ProtocolTests.csproj -c Release
```

### 打包与验证

仓库已包含表情图集、动画数据、表情目录和翻译，可直接打包。如需重新生成图集，将 `assets/catalog.data` 中列出的原图放入与仓库同级的 `starengine-emotes` 文件夹，安装 Pillow 后执行 `python tools/prepare_assets.py`。联机双方依赖固定编号识别表情。

在 PowerShell 7 中运行 `./build.ps1`，发布 ZIP 会生成在 `dist/`。如果仓库旁存在 `ModUploader-win-x64/AstralEmotes` 工作目录，脚本还会更新其中的 `content/` 并镜像同步资源。

运行代码位于 `src/`。协议测试模拟队友收发消息。界面检查位于 `tests/qa/`，需要表情资源和游戏 PCK。使用两套不同版本的游戏程序集，运行 `./verify-compatibility.ps1 -StableDir <正式版目录> -BetaDir <测试版目录> -GodotPath <MegaDot控制台程序>` 可检查跨版本兼容性。

---

## 致谢与许可

- **代码** · 模组原创代码采用 [MIT 许可证](LICENSE)。
- **表情** · 原作《星引擎 Party》由 STAR ENGINE PROJECT 开发、Neverland Entertainment 发行。感谢原作美术团队与 Wiki 贡献者。[素材来源与署名](assets/CREDITS.md)

表情美术和《杀戮尖塔 2》游戏内容归各自权利人所有，代码许可证不覆盖这些内容。
