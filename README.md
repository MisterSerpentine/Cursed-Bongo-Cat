# Cursed Bongo Cat

A BepInEx mod that makes Bongo Cat deeply unwell. You no longer control the cat. The cat is starting to
control you. Personal mod for friends, not affiliated with the game.

## Install (for friends)

1. Download `CursedBongo-x.y.z.zip` from the **Releases** page of this repo.
2. Close Bongo Cat. In Steam: right-click Bongo Cat → Manage → Browse local files.
3. Copy everything from the zip into that folder (next to `BongoCat.exe`).
4. Start Bongo Cat.

Upgrading from 1.x: just copy the new zip over the old files.

## What it does

**The takeover (2.0).** The cat decides for itself when to act. It lives across **all** your monitors, any
setup: one screen, three, stacked, mixed sizes. Between tricks it wanders to a random spot on a random
monitor now and then, and you can drag it onto any monitor yourself. It goes back to its home monitor while
a game menu is open, while a fullscreen game or video is in front, for 10 minutes after F10, and when you
quit. It gets bolder the longer you use it:

- **Twitchy** (from the start): long cat, pancake, fat, tiny, upside down, rainbow, teleport, clones,
  farts, drum solos, spinning, vibrating, flickering, staring at you, copying your typing, a fake second
  cursor, peeking in from the screen edge, whispers, fake Windows notifications, and "Bongo Cat (Not
  Responding)" (it greys out and ignores your keys, then snaps back drumming), sneezing hard enough to shake
  the whole game, a fit of hiccups, and sitting on top of your text cursor while you type
- **Bold** (after ~10 min): escapes across every monitor, hopscotches from screen to screen, peekaboo,
  a clone on every monitor, conga lines, bouncing along your taskbars, cat rain, a fake error popup whose
  OK button runs away, alarming fake progress bars, a fake "Installing Cat 2.0" update that reaches 404%, a
  CAPTCHA where every square is the cat and Verify runs away, a hacker terminal, kidnaps your mouse cursor, bullies the window you're
  using, a platformer across the tops of your windows, mitosis (every key you press splits off another
  cat), and laying an egg that hatches
- **Takeover** (after ~25 min): fake blue screen on every monitor, a ransom note for your pets, a giant
  cat spanning your whole desk, a letter in Notepad, draws hearts with your cursor, makes your windows
  dance, and your desktop **melts**, **shatters**, **flips upside down** or gets **eaten**
- **Rare**: about 1 in 100. You'll know.
- **Moods (3.0)**: there's no timer. The cat has energy that follows the clock (sleepy at night, lively in
  the afternoon) and runs down as it plays, and a mood that changes with what you do. It naps and snores,
  gets the zoomies and does several tricks in a row, gets curious when you switch apps, gets mischievous
  when you've been typing a while, pesters you when you ignore it and greets you when you come back. Wake
  it with a typing storm and it's grumpy. After F10 it sulks, and a few minutes later it gets even. Each
  mood leans towards its own kind of trick, and sometimes the cat warns you ("heh.") a moment before.
  It only looks at how much you type and which app is in front, never what you type.
- **Gaslighting** (from Spicy up): every taskbar clock shows the wrong time for 20 seconds, and the cat
  fakes its own death (flatline, a tombstone) and comes back as a ghost for a few minutes.

**Quiet, in the background** (from Spicy up; Feral and Possessed run several at once): over half an hour the
cat slowly turns, shifts colour and changes size, never more than 1% a minute, then snaps back. Sometimes
there were always two cats, until you get close to the second one. And very rarely, for a single frame, the
cat isn't quite a cat. Drop your own `.png` files in `BepInEx\plugins\CursedBongo\subliminal` to add to
those frames.

**It judges you (3.0).** It keeps score: how often you press F10 and F9, how many keys you press, how many
backspaces, how often each letter a–z is pressed, how long you've left it alone, and how many of its tricks
you've survived. Only counts: it never knows what you typed or in which order. The tallies stay in its
memory file on your PC and are **never sent to the party**: its rude remarks about them ("that's 47 panics.
coward.") are shown on your screen only. You also get fake achievements ("Coward", "Touched Grass") and, after
an hour, a performance review. Ignore it for 20 minutes and it writes about you in its diary
(`%TEMP%\CursedBongo\diary.txt`), which it opens in Notepad like the letter.

It remembers you between sessions: it starts each day a bit bolder, greets you, and some things only
happen after a few sessions. It never repeats one of its last 8 tricks.

**Always on, too:** keypresses squash and tilt the cat, typing fast enrages it, idling makes it stalk your
cursor, and it makes rude comments about whatever app you're using.

**F9: the nuclear possession** (~2 minutes) across all monitors: frenzy → clone swarm → a giant spinning
rainbow cat as wide as your desk → implode → 60-rocket boom → "what?" … "anyway". Press F9 again to stop
it early.

**It makes noises.** Every sound is synthesized by the mod, so no audio files ship: wet farts, screams that
collapse into a demon groan, gibberish babble whenever it talks (shouting in CAPS, and sometimes something
much deeper answers), a heartbeat that speeds up as it stalks your cursor over a low drone, a BOO stab,
glitches, boings, an out-of-tune error ding, a meow that goes on too long and sinks into the floor, and a
riser and a boom for F9. It can also **talk out loud** with the Windows text-to-speech voice: by default
about 1 in 4 of its lines (the `Voice` setting). To do that it may start one windowless `powershell.exe`
that loads Windows' own `System.Speech` and turns lines into sound files; `Voice = Babble` or `Off` never
starts it. Sounds are local only (never sent to the party). Bongo Cat itself has no sound (its
Unity audio engine is switched off), so the mod plays through Windows directly: use the volume slider in the
Cursed settings tab, or "Bongo Cat" in the Windows volume mixer. To replace one, put a `.wav` named after it (`fart.wav`, `scream.wav`, `boo.wav`, `drone.wav`,
`heartbeat.wav`, …, see `SoundSynth.All`) in `BepInEx\plugins\CursedBongo\sounds`.

**Party sharing**: in a lobby, the cat's lines, a pat on everyone's cat and one of your own emotes at the
climax are sent to the party, so friends without the mod see some of it. Friends who **also** have the mod
see more: their copy of your cat shakes, spins and makes the noises as your possession plays out, and your
KABOOM briefly haunts their cat. That runs over a channel the game itself ignores. Received effects only
ever touch the cats on screen: never the mouse, windows or items, and they're rate-limited.
Turn them off with `FriendEffects`.

**Friend triggers (3.0):** friends with the mod can make your cat do a trick. Only tricks that stay on your
cat and inside the game, never your mouse, windows, Notepad or desktop, and at most one per friend every 15
seconds. They wait while F10 is active or a fullscreen game is in front. Your chaos level doesn't limit
them; turn them off with **Friend triggers** in the Cursed tab (`FriendTriggers`).

**Party games (3.0)**, for modded cats in a lobby whose owners have both `FriendEffects` and
`FriendTriggers` on. Cats start them by themselves now and then (at most one per lobby every 10 minutes):
- **Hot potato:** a cursed aura jumps from cat to cat, ticking. Whoever holds it when it runs out goes KABOOM.
- **Hivemind:** every cat does the same trick at once and says the same thing.
- **Cat fight:** two cats vanish into a cartoon dust cloud; the winner comes out big, the loser flat. The
  result is posted once to the party, so friends without the mod see who won.

Each screen only animates the cats on it; party games never touch anyone's mouse, windows or files.

**Chaos levels (3.0):**

| Level | | |
|---|---|---|
| 0 | off | only F9 |
| 1 | mild | small cat-only tricks, nothing touches your desktop |
| 2 | spicy | up to the bold tricks |
| 3 | unhinged | the default: everything, escalating over time (the 2.x behaviour) |
| 4 | feral | faster, and the bold tricks from the start |
| 5 | possessed | fastest, the biggest tricks from the start, rare events five times as often |

**Auto-open chests** (off by default): opens the cosmetic and emote chests once they're ready, spending
pets exactly like a click. Automating chests may break the game's rules, so it's opt-in, at your own risk.

## What it never does

It's chaos, not malware. Real windows are only nudged (at most 200 px) and always put back exactly. It
never closes, minimises or types into anything, never clicks, and never changes files, settings, the
registry or your wallpaper. It writes only to `%TEMP%\CursedBongo` (the Notepad letter, and each spoken
line's sound, deleted right after it's read, and the cat's diary) and the cat's memory in `BepInEx\config\CursedBongo.state.txt`.
The wrong taskbar clock only reads where your taskbar is and draws over it; it never touches the real
clock. The platformer cat only reads where your windows are, and the caret sitter only reads where your
text cursor is, never what you type. The judge counts key presses per letter, never what you typed, and
keeps the counts to itself. Fake updates, CAPTCHAs, notifications, terminals and tombstones are drawn by the cat, never real Windows dialogs, and
each ends on its own within 30 seconds, on F10, or when you click it. Desktop snapshots
for the melt effects are never saved: they stay in memory and are wiped right after the effect. It pauses while a
fullscreen game or video is in front. Moving the mouse hard breaks free from a cursor kidnap, and holding a
mouse button stops one.

## Controls and settings

| | |
|---|---|
| F9 | start / stop the nuclear possession |
| **F10** | **panic**: stop whatever the cat is doing and pause it for 10 minutes |
| F1 | the game's own reset if the cat gets stuck weird |

**Settings menu:** everything below is also in the game itself: open the menu → Settings → **Cursed**. Hotkeys
are picked by clicking the row and pressing a key. Changes save immediately; no restart needed.

`BepInEx\config\com.cursedbongo.mod.cfg` (created on first start):

| Setting | Default | |
|---|---|---|
| `Hotkey` | `F9` | F1–F12 or A–Z |
| `ChaosLevel` | `3` | 0 off (F9 still works), 1 mild, 2 spicy, 3 unhinged, 4 feral, 5 possessed. Read live, no restart |
| `ShareWithParty` | `true` | send lines, pats, emotes and possession cues to the lobby |
| `FriendEffects` | `true` | show modded friends' possessions on their cat, let their KABOOM haunt yours |
| `FriendTriggers` | `true` | let modded friends trigger cat tricks on your cat (never mouse, windows or desktop) |
| `AutoOpenChests` | `false` | open ready chests automatically (spends pets) |
| `Takeover` | `true` | the cat acts on its own (false = 1.x behaviour) |
| `MultiMonitor` | `Auto` | `Auto` live across all monitors (falls back to hopping), `EventsOnly` only leave the home monitor during tricks, `HopOnly`, `Off` |
| `RealWorldTricks` | `true` | mouse, window and Notepad tricks |
| `PanicKey` | `F10` | |
| `Sounds` | `true` | the cat's noises |
| `Volume` | `0.6` | 0 to 1, separate from the game's volume |
| `Voice` | `Mixed` | how it talks: `Babble` gibberish, `Speech` the Windows voice, `Mixed` about 1 in 4 lines spoken, `Off`. Speech falls back to gibberish if no voice is installed. Replaces `Babble` (`Babble = false` becomes `Off`) |
| `DebugEvent` | *(empty)* | testing: force one event by name every ~5 s |

The cat's memory is in `BepInEx\config\CursedBongo.state.txt`. Delete it to make the cat forget you.

## Uninstall

Delete `winhttp.dll`, `doorstop_config.ini`, `.doorstop_version` and the `BepInEx` folder from the game folder.

## Why the zip ships extra .NET libraries

Bongo Cat (Unity 6000.2.8, Mono) ships *stripped* .NET class libraries. BepInEx needs classes that were
stripped out (`System.Diagnostics.Trace`, `MethodBody`, …), so on a plain BepInEx install the game crashes
at startup. The zip includes the unstripped **Windows** Mono class libraries in `BepInEx\unstripped_corlib`
and points `doorstop_config.ini` at them. (The Mac/Linux build of those libraries breaks the game, because
it imports `System.Native`.) The game's own files are never modified.

The plugin targets **net472**, not netstandard: the game has no `netstandard.dll`.

## How the monitor escape works

The whole game is one transparent, borderless window on one monitor. The mod stretches that window over
the bounding box of all monitors and cuts its region to the exact monitor rectangles, so dead corners
between differently sized monitors stay clickable. With `MultiMonitor = Auto` it stays stretched, and the
cat's resting spot (the game's own drag frame) can sit on any monitor. It shrinks back to the game's chosen
monitor, with the cat put back on that monitor, whenever it has to go home (see above). Clicks still pass through everywhere except the cat. If stretching misbehaves on a
setup, the mod notices and falls back to hopping the window between monitors. Window moves never take
keyboard focus.

## Building from source

Needs the .NET SDK, Bongo Cat with BepInEx installed (for the reference DLLs), and a Unity 6 editor
(for the unstripped libraries when packaging). Close Bongo Cat before building: the build copies the
plugin into the game folder.

```powershell
dotnet test tests/CursedBongo.Core.Tests               # monitor maths, director, memory, safety rules
dotnet build src/CursedBongo -c Release                 # finds Bongo Cat in your Steam libraries
pwsh -File scripts/package.ps1 -Version 3.0.0          # -> dist\CursedBongo-3.0.0.zip
```

The build finds Bongo Cat in any of your Steam libraries. If it can't (or you have a copy elsewhere), add
`-p:GameDir="X:\path\to\BongoCat"` (or `-GameDir` for `package.ps1`).

**Dev build (for the mod's owner):** `pwsh -File scripts/package.ps1 -DevMenu` builds a DLL with the
developer menu into your own game folder (no zip). Type the code in-game to open it. Running `package.ps1`
without `-DevMenu` later replaces your dev DLL with the release one, so re-run `-DevMenu` afterwards. The
release zip never contains the menu: `package.ps1` refuses to package a DLL that has it.

It compiles against the game's own stripped Unity DLLs, so anything Unity stripped (e.g. `Mathf.PI`,
`DOMoveX`, `RectTransform.offsetMin`'s setter) is a compile error, not a crash.

## Layout

- `src/CursedBongo.Core`: Unity-free logic (monitor layout, director, control meter, session memory,
  real-trick safety rules, show timeline, rage meter, line pools, share gate), unit tested
- `src/CursedBongo`: the BepInEx plugin
  - `DesktopLayer`: stretch and hop the window
  - `Takeover`: the cat's brain
  - `Events/`: every event
  - `Fakes`: drawn popups and blue screens
  - `RealTricks`: everything that touches the real desktop
  - `ScreenGrab`: desktop snapshots
  - `ChaosEngine`: typing reactions, stalker, chatter
  - `PossessionShow`: F9
  - `Sfx`: plays the synthesized sounds (`Core/SoundSynth` makes them)
  - `ModSettingsMenu`: the Cursed tab in the game's settings, built from copies of the game's own rows
- `tests/`: xUnit tests for Core
- `docs/`: designs and plans
