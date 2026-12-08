# Cursed Bongo Cat

A BepInEx mod that makes Bongo Cat deeply unwell. Personal mod for friends — not affiliated with the game.

## Install (for friends)

1. Download `CursedBongo-x.y.z.zip` from the **Releases** page of this repo.
2. Close Bongo Cat. In Steam: right-click Bongo Cat → Manage → Browse local files.
3. Copy everything from the zip into that folder (next to `BongoCat.exe`).
4. Start Bongo Cat.

## What it does

**Always on** (`ChaosLevel` 1–3):
- every keypress squashes, stretches or tilts the cat
- typing fast builds rage: red, shaking, rockets, screaming
- random mutations every few seconds: long cat, pancake, fat, tiny, upside down, rainbow, teleport,
  clone burst, fart, drum solo, spin-out, vibrate, creepy flicker
- stop typing and it stalks your mouse cursor (BOO)
- rude commentary, and roasts of whatever app you're using

**F9 – the nuclear possession** (~2 minutes): ramp → frenzy → a 25-clone swarm orbiting your cursor
while the cat DVD-bounces around → screen-filling spinning rainbow climax → implode → 60-rocket boom →
"what?" … "anyway". Press F9 again to stop it early.

**Party sharing**: in a *private or friends-only* lobby, the cat's lines and a pat on everyone's cat at the
climax are sent to the party, so friends without the mod see some of it. Never in public lobbies.

## Controls and settings

| | |
|---|---|
| F9 | start / stop the nuclear possession |
| F1 | the game's own reset if the cat gets stuck weird |

`BepInEx\config\com.cursedbongo.mod.cfg` (created on first start):

| Setting | Default | |
|---|---|---|
| `Hotkey` | `F9` | F1–F12 or A–Z |
| `ChaosLevel` | `3` | 0 off (F9 still works), 1 mild, 2 spicy, 3 unhinged — read live, no restart |
| `ShareWithParty` | `true` | send lines/pats in private or friends-only lobbies |

## Uninstall

Delete `winhttp.dll`, `doorstop_config.ini`, `.doorstop_version` and the `BepInEx` folder from the game folder.

## Why the zip ships extra .NET libraries

Bongo Cat (Unity 6000.2.8, Mono) ships *stripped* .NET class libraries. BepInEx needs classes that were
stripped out (`System.Diagnostics.Trace`, `MethodBody`, …), so on a plain BepInEx install the game crashes
at startup. The zip includes the unstripped **Windows** Mono class libraries in `BepInEx\unstripped_corlib`
and points `doorstop_config.ini` at them. (The Mac/Linux build of those libraries breaks the game — it
imports `System.Native`.) The game's own files are never modified.

The plugin targets **net472**, not netstandard: the game has no `netstandard.dll`.

## Building from source

Needs the .NET SDK, Bongo Cat with BepInEx installed (for the reference DLLs), and a Unity 6 editor
(for the unstripped libraries when packaging).

```powershell
dotnet test tests/CursedBongo.Core.Tests               # timing / rage / line logic
dotnet build src/CursedBongo -c Release -p:GameDir="D:\SteamLibrary\steamapps\common\BongoCat"
.\scripts\package.ps1 -Version 1.0.0                    # -> dist\CursedBongo-1.0.0.zip
```

The build copies the plugin into `<GameDir>\BepInEx\plugins\CursedBongo`. It compiles against the game's
own stripped Unity DLLs, so anything Unity stripped (e.g. `Mathf.LerpAngle`) is a compile error, not a crash.

## Layout

- `src/CursedBongo.Core` – Unity-free logic (show timeline, rage meter, line pools, share gate), unit tested
- `src/CursedBongo` – the BepInEx plugin (chaos engine, nuclear show, effects, party sharing)
- `tests/` – xUnit tests for Core
- `docs/` – original design and plan
