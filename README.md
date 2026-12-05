# AstralEmotes

[Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3799007500) · [English](README.md) · [简体中文](README.zh-CN.md)

**Ping Everything** is a co-op communication mod for *Slay the Spire 2*. Ping cards, potions, relics, enemies, map locations and rewards. Teammates can hover over item names to see the card or item details. You can also send animated Astral Party emotes, preset phrases and chat messages.

## Play

Subscribe on Steam Workshop or extract the entire `AstralEmotes` folder into the game's `mods` directory. Enable the mod and restart the game. Remove the old `SpireEmotes` installation if you have one.

- Press **Alt**, then click a target. Press **Esc** to cancel.
- Open the emote picker in the upper right. Click a star to add or remove a favorite.
- Press **Enter** or click **↵** to chat. If another mod has an active chat panel, use **↵** or change the shortcut.
- Configure categories, shortcuts and message duration in RitsuLib or in the game's general settings.

In Steam rooms, players with the mod communicate directly. The host can play without it. In ENet rooms the host needs AstralEmotes to relay messages. Players without the mod can still join. [Recent changes (Chinese)](release/README.md)

## Build and test

On Windows, install the .NET 9 SDK and the game. The project uses Godot.NET.Sdk 4.5.1 and references the assemblies from the local game installation. Run these commands from the repository root.

```powershell
$env:STS2_GAME_DIR = 'C:\Program Files (x86)\Steam\steamapps\common\Slay the Spire 2'
dotnet build AstralEmotes.csproj -c Release
dotnet run --project tests/ProtocolTests.csproj -c Release
```

## Package with emotes

The repository includes the emote atlases, animation metadata, catalog and translations. To regenerate the atlases, place the original files listed in `assets/catalog.json` in a sibling directory named `starengine-emotes` and run `python tools/prepare_assets.py` with Pillow installed. Keep catalog IDs stable for multiplayer.

Run `./build.ps1` with PowerShell 7 to produce the release ZIP in `dist/`. If a sibling `ModUploader-win-x64/AstralEmotes` workspace exists, the script also updates its `content/` directory and mirrors its assets.

Production code lives in `src/`. The protocol tests simulate peer delivery. For UI checks, use `tests/qa/` with the emotes and the game's PCK. To check assembly compatibility, run `./verify-compatibility.ps1 -StableDir <path> -BetaDir <path> -GodotPath <MegaDot-console-exe>` with two distinct game builds.

## Emote credits

The emotes come from *Astral Party*, developed by STAR ENGINE PROJECT and published by Neverland Entertainment. Thanks to the original artists and the Astral Party Wiki contributors. AstralEmotes converts animations from the wiki’s emote collection into sprite sheets and frame timings. Original filenames are listed in `assets/catalog.json`. [Game on Steam](https://store.steampowered.com/app/2622000/) · [Wiki emote collection](https://wiki.biligame.com/starengine/Category:文件/表情)

## License

Original code is under the [MIT license](LICENSE). Astral Party artwork and Slay the Spire 2 content belong to their respective rights holders and are outside the code license.
