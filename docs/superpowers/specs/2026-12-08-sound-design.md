# Cursed Sound Effects: design

Status: approach chosen by the user (option 3, "mixed"), toggle location chosen by the user (the game's own
settings menu). Not built yet.

## Why

"Sound would give it more umf, more weight." The takeover is purely visual today. Sounds should make the
cat's actions land: a boom when the desktop shatters, a shutdown jingle on the fake blue screen, the cat's
own bongos going feral during the F9 show.

## Goals

- Every chaos event (all 42 in `EventCatalog`) and the F9 possession get a sound. Small events get a short
  sting, big ones get weight (sub-bass booms, drops, distorted noise).
- Sounds come from three layers:
  1. **Code-made** (synthesised in the mod): booms, bass drops, glitch noise, sirens, error dings, a
     shutdown jingle.
  2. **The game's own clips**, abused at runtime: bongo hits and any other clip the game loaded, fired in
     rapid overlapping bursts. Played from memory only. Never copied, saved or shipped.
  3. **Drop-in `.wav` files**: `BepInEx\plugins\CursedBongo\sounds\<CueName>.wav` replaces that cue.
     Any PCM 8/16/24-bit or 32-bit float, mono or stereo, any sample rate.
- An on/off switch **in Bongo Cat's own settings menu** ("Cursed sound effects"), saved like the game's
  other switches. Default **on**.

## Non-goals

- No bundled third-party recordings (no licences to vet). Friends can add their own via the sounds folder.
- No music, no looping ambience, no sounds for the always-on reactions (typing squash, chatter). Those
  fire too often and would get annoying.
- No changes to the game's own sounds or their volume.

## Anti-goals (failure even if it "works")

- Ear-rape: nothing louder than the game's own bongos at the same volume; booms are limited to peak 0.9.
- Sounds that keep playing after F10 panic, after an event is cancelled or after the toggle is turned off.
- Breaking the game's settings menu (layout, other toggles, the MuteChats handlers the cloned row came
  from) or crashing when the game updates its menu. If cloning fails, sound still works and stays
  controllable through the config file.
- Sound in a fullscreen game (the takeover already pauses then, sounds must too).

## Constraints (found in the game)

- Stripped `UnityEngine.AudioModule`: `AudioClip.SetData`/`GetData`, `pitch` and `spatialBlend` are gone.
  `AudioClip.Create(name, lengthSamples, channels, frequency, stream, PCMReaderCallback)` survives, so
  every generated or decoded sound is fed through the reader callback. Game clips cannot be re-pitched;
  they can be layered, repeated and chopped by timing only.
- `AudioSource`: `Play`, `PlayOneShot`, `Stop`, `clip`, `loop`, `volume`, `mute` survive.
- `BongoAudioSettings` (game): volume key `VOLUME` **defaults to 0**, mute key `MUTE`. Has
  `RegisterAudioSource`.
- `PlayerPrefsToggle` (game): serialized `_playerPrefsKey`, `_defaultValue`, `_toggle`, `_imageColor`,
  `_invert`; reads the pref in `Awake`; `OnToggleUpdated` / `OnToggledOn` / `OnToggledOff` are serialized
  UnityEvents. `SettingsManager.Instance.MuteChats` (a `PlayerPrefsToggle`) is a good row to clone.

## Approaches considered

1. Code-made only: small, no licences, but never sounds like a real cat or crash.
2. Bundled CC0 recordings: most weight, but every file needs a licence check and the zip grows.
3. **Mixed (chosen):** code-made base + the game's own clips abused + a drop-in folder. Real-sounding
   because the cat uses its own voice, no licence risk, easy to make funnier later.

## Decisions made by Claude (check these)

- **Volume:** cursed sounds have their own level, `SoundVolume` in the mod config (default `0.6`), and are
  *not* tied to the game's volume slider, because that slider defaults to 0 and would silence the cat for
  most players. They *do* respect the game's mute button (`MUTE` = 1 → silent).
- **The menu toggle is the master switch.** The config file gets `Sound` (default `true`) as a fallback
  for when the menu row can't be built. Both must be on for sound to play.
- **Pref key:** `CURSED_SOUND` in PlayerPrefs (the game's own store), so it survives mod updates.
- **Cue names = event names** (`Shatter`, `BSOD`, `Escape`, ...) plus `F9Start`, `F9Climax`, `F9Boom`,
  `F9End`, `Panic`. That makes the drop-in folder self-explanatory.
- Max 8 cursed sounds at once; a new one steals the oldest.

## Left to the builder

The exact synthesis recipes (frequencies, envelopes) as long as they meet the loudness cap, and which
game clips exist (found at runtime and logged).
