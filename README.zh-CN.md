# AstralEmotes

[Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3799007500) · [English](README.md) · [简体中文](README.zh-CN.md)

**Ping Everything** 是《杀戮尖塔 2》的联机交流模组。你可以标记卡牌、药水、遗物、敌人、地图地点和奖励。队友将鼠标移到消息中的物品名上，就能查看卡面或物品详情。模组也支持星引擎 Party 动态表情、定型文和文字聊天。

## 安装与使用

在 Steam 创意工坊订阅，或将发布包里的整个 `AstralEmotes` 文件夹解压到游戏的 `mods` 目录。启用模组后重启游戏。装过旧版 `SpireEmotes` 的玩家请先移出旧版。

- 按 **Alt** 后点击目标即可标记，按 **Esc** 取消。
- 点击右上角的表情按钮选图。点星号可收藏或取消收藏。
- 按 **Enter** 或点击 **↵** 打开聊天。其他模组的聊天面板启用时，可使用 **↵** 或自定义快捷键。
- 在 RitsuLib 或游戏常规设置中调整表情分类、快捷键和消息停留时间。

Steam 房间中，装有模组的玩家直接互发消息，房主可以不安装。ENet 房间需要房主安装 AstralEmotes 来转发消息。其他玩家可照常加入。[近期更新](release/README.md)

## 编译与测试

在 Windows 上安装 .NET 9 SDK 和游戏。项目使用 Godot.NET.Sdk 4.5.1，直接引用本机游戏程序集。在仓库根目录执行以下命令。

```powershell
$env:STS2_GAME_DIR = 'C:\Program Files (x86)\Steam\steamapps\common\Slay the Spire 2'
dotnet build AstralEmotes.csproj -c Release
dotnet run --project tests/ProtocolTests.csproj -c Release
```

## 打包表情资源

源码包含表情目录与翻译。打包前，从对应版本的工坊安装目录中，将 `assets` 下的 `emote_*.png` 和 `emote_*.json` 复制到仓库的 `assets/`，保留仓库自带的目录和翻译。也可以把 `assets/catalog.json` 中列出的原图放入与仓库同级的 `starengine-emotes` 文件夹，安装 Pillow 后执行 `python tools/prepare_assets.py`。联机双方依赖固定编号识别表情。

在 PowerShell 7 中运行 `./build.ps1`，发布 ZIP 会生成在 `dist/`。如果仓库旁存在 `ModUploader-win-x64/AstralEmotes` 工作目录，脚本还会更新其中的 `content/` 并镜像同步资源。

运行代码位于 `src/`。协议测试模拟队友收发消息。界面检查位于 `tests/qa/`，需要表情资源和游戏 PCK。使用两套不同版本的游戏程序集，运行 `./verify-compatibility.ps1 -StableDir <正式版目录> -BetaDir <测试版目录> -GodotPath <MegaDot控制台程序>` 可检查跨版本兼容性。

## 许可

原创代码采用 [MIT 许可证](LICENSE)。星引擎 Party 美术素材和《杀戮尖塔 2》游戏内容归各自权利人所有，代码许可证不覆盖这些内容。
