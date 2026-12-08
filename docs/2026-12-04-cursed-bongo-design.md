# Cursed Bongo Cat — Design

## Intent
A mod that makes Bongo Cat the most memorable, funny-cursed desktop cat people have seen.
"Funny first, a bit creepy is welcome." The success test: someone watching it says
"what did your cat just do?" and remembers it.

## Goals
- **The Possession**: a ~60 s scripted show triggered by a hotkey (F9), in five acts:
  1. *Normal* (0–10 s): untouched behaviour.
  2. *Something's off* (10–25 s): bobbing speeds up, cat rotation tracks the mouse,
     speech bubble "hm?", one-frame skin flicker.
  3. *Losing it* (25–45 s): cat taps by itself, rockets with random hue fire,
     cat spins, clones spawn (from the game's `CatBot` test prefab) and stare.
  4. *Climax* (45–55 s): every cat flees the mouse while rockets fire; then freeze,
     clones vanish, last cat scales up huge in screen centre, bubble "i see you".
  5. *Reset* (55–60 s): back to normal size/rotation/bobbing, one innocent tap + heart.
- **Ambushes**: between shows, a random small cursed event fires every few minutes
  (one-frame stare/flicker, sudden spin, whispered bubble line). Toggleable.
- Pressing F9 during a show aborts it and restores the normal cat.
- **Party sharing** (config `ShareWithParty`, default on; personal mod, never published): friends with the vanilla
  game see part of the curse through the game's normal lobby messages — speech bubbles
  ("hm?", "i see you", ambush whispers), the frantic self-taps (sent automatically by
  `Cat.Tap` like typing), and at the climax one pat on every friend's cat. Only active when
  the current lobby type is Private or FriendsOnly; never in public lobbies.
  Rockets/spin/clones/giant cat stay local (vanilla clients can't show them).

## Non-goals
- No changes to pets, stats, shop, inventory, exchanges, drops.
- Nothing sent to public lobbies beyond the taps normal typing already sends. No emote,
  chest, snowball, item or leaderboard messages, ever.
- Full-show sync for friends who install the mod (possible follow-up).
- No editing game files; no sound (game has no generic SFX hook worth abusing — later idea).

## Anti-goals
- Leaving the cat in a broken state (stuck huge, rotated, clones left behind, bobbing wrong)
  after a show or after an abort.
- Anything that looks like a real system crash or error dialog.
- Crashing the game or spamming the log if a game field is missing after an update.

## Constraints
- Game: Bongo Cat, Unity 6000.2.8f1, **Mono** backend, `D:\SteamLibrary\steamapps\common\BongoCat`.
- Loader: **BepInEx 5 (x64, latest 5.4.x)** + Harmony (bundled). Plugin is a separate DLL in
  `BepInEx\plugins`; removing it restores vanilla.
- Game classes are mostly `static Instance` singletons with private serialized fields;
  access private fields via Harmony `AccessTools`/`Traverse`.
- Bongo Cat pauses rendering when idle (`OnDemandRenderHelper`); the show must call
  `ResumeRendering()` at start and `TryPauseRendering()` at end or animations freeze.
- Key input: game uses `UnityEngine.Input` for in-focus keys; F9 must work when the cat
  window is not focused → use the game's `GlobalKeyHook`? It only reports counts, not keys.
  So use Win32 `GetAsyncKeyState(VK_F9)` polled in `Update`.

## Approaches considered
1. **BepInEx plugin + Harmony (chosen).** Survives game updates, fully reversible, can use
   all game classes directly.
2. Patch `Assembly-CSharp.dll` in dnSpy. Wiped by every update, hard to undo, no gain.
3. External overlay app drawing over the cat. Can't move/animate the real cat; fake.

## Decided parts of the how
- Show is a coroutine-driven state machine on a plugin-owned `MonoBehaviour`.
- Reuse game systems: `Cat.Instance.Tap`, `EmoteSpawner.SpawnEmoteParticle(..., Rocket/PetHearts)`,
  `CatPatter.GetPat`, `CatRotator.CatTransform`, `CatBobbing`, `MainCat.SetPos`,
  `CatSpeech` bubble, `BotManager`/`CatBot` prefab for clones, DOTween for tweens.
- Snapshot all touched state at show start; restore it in one `Restore()` used by both
  normal end and abort.
- Config via BepInEx config file: hotkey, ambushes on/off, ambush interval range.

## Left to the builder
- Exact way to get the `CatBot` prefab and clone parent at runtime (find `BotManager`
  in scene incl. inactive objects; fall back to instantiating a copy of the main `Cat`).
- Exact way to show a local speech bubble without sending (likely set `_speechText.text`
  and invoke private `ShowSpeech` via reflection).
- Timing/easing polish.
