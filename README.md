<div align="center">

# AstralEmotes · Ping Everything

**Share a card, call out an enemy or react with an emote in Slay the Spire 2.**

[![Steam Workshop](https://img.shields.io/badge/Steam%20Workshop-3799007500-1b2838?logo=steam)](https://steamcommunity.com/sharedfiles/filedetails/?id=3799007500)
[![Version](https://img.shields.io/badge/version-0.7.13-blue)](AstralEmotes.json)
[![MIT](https://img.shields.io/badge/Code-MIT-green)](LICENSE)
[![Multiplayer](https://img.shields.io/badge/Multiplayer-Steam%20%26%20ENet-orange)](#multiplayer)

**English** | [简体中文](README.zh-CN.md)

</div>

---

## Install

**Steam** · Subscribe on [Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3799007500), enable AstralEmotes in the game and restart.

**Manual** · Extract the entire `AstralEmotes/` folder into the game's `mods/` directory, then enable it and restart. If you have the older `SpireEmotes`, remove it first.

## In-game controls

| Action | How to use it |
| --- | --- |
| **Ping** | Press <kbd>Alt</kbd> and click a card, potion, relic, enemy, map location or reward. Press <kbd>Esc</kbd> to cancel. |
| **Preview** | Hover over a card, potion or relic name in a message to see its details. |
| **Emotes & phrases** | Use the upper-right buttons to send an Astral Party emote or a preset phrase. Click ★ on an emote to add or remove it from favorites. |
| **Chat** | Press <kbd>Enter</kbd> or click **↵** to open chat. Press <kbd>Enter</kbd> to send. |

Customize categories, shortcuts and message duration in **RitsuLib** or **Settings → General**. If another mod uses Enter for chat, click **↵** or pick a different shortcut.

## Multiplayer

| Room | Who needs AstralEmotes? |
| --- | --- |
| **Steam** | Players exchanging messages. They connect directly, so the host can play without the mod. |
| **ENet / LAN** | The host and players exchanging messages. The host relays the messages. |

Other players can join either type of room without AstralEmotes. [Recent changes (Chinese)](release/README.md)

---

## Build and test

On Windows, install the .NET 9 SDK and the game. The project uses Godot.NET.Sdk 4.5.1 and references the assemblies from the local game installation. Run these commands from the repository root.

```powershell
$env:STS2_GAME_DIR = 'C:\Program Files (x86)\Steam\steamapps\common\Slay the Spire 2'
dotnet build AstralEmotes.csproj -c Release
dotnet run --project tests/ProtocolTests.csproj -c Release
```

### Packaging and verification

The repository includes the emote atlases, animation metadata, catalog and translations. To regenerate the atlases, place the original files listed in `assets/catalog.data` in a sibling directory named `starengine-emotes` and run `python tools/prepare_assets.py` with Pillow installed. Keep catalog IDs stable for multiplayer.

Run `./build.ps1` with PowerShell 7 to produce the release ZIP in `dist/`. If a sibling `ModUploader-win-x64/AstralEmotes` workspace exists, the script also updates its `content/` directory and mirrors its assets.

Production code lives in `src/`. The protocol tests simulate peer delivery. For UI checks, use `tests/qa/` with the emotes and the game's PCK. To check assembly compatibility, run `./verify-compatibility.ps1 -StableDir <path> -BetaDir <path> -GodotPath <MegaDot-console-exe>` with two distinct game builds.

---

## Credits & license

- **Code** · Original mod code is licensed under [MIT](LICENSE).
- **Emotes** · *Astral Party* was developed by STAR ENGINE PROJECT and published by Neverland Entertainment. Thanks to the artists and wiki contributors. [Artwork sources and credits](assets/CREDITS.md)

The artwork and Slay the Spire 2 content belong to their respective rights holders and are outside the code license.
