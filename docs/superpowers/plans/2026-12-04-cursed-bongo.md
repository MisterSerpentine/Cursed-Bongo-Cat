# Cursed Bongo Cat Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** A BepInEx plugin that adds "The Possession" (a 60 s hotkey-triggered cursed show) and random cursed ambushes to Bongo Cat.

**Architecture:** Pure timing logic (act timeline, ambush scheduler) lives in a Unity-free `CursedBongo.Core` library with xUnit tests. The BepInEx plugin `CursedBongo` references the game's assemblies, owns one `MonoBehaviour` that runs coroutines, and drives the game's own objects (`Cat`, `EmoteSpawner`, `CatSpeech`, DOTween). Every effect only touches transforms/images that `CatStateGuard` snapshots and restores.

**Tech Stack:** BepInEx 5.4.x (win x64), HarmonyX (bundled), C# netstandard2.1 plugin, netstandard2.0 core lib, xUnit on net8.0, DOTween (game's copy).

**Spec:** `cursed-bongo/docs/2026-12-04-cursed-bongo-design.md`

## Global Constraints

- Game dir: `D:\SteamLibrary\steamapps\common\BongoCat` — Unity 6000.2.8f1, Mono. Managed DLLs in `BongoCat_Data\Managed`.
- Project root: `C:\Users\emiel\.t3\scratch\2026-12-04-could-you-analise-the-de-f6219f6e\cursed-bongo` (call it `ROOT`). Decompiled reference source: `...\decompiled\Assembly-CSharp`.
- Never call: `Pets.*` directly, `Shop`, `CatInventory` mutators, exchanges/drops, `CatSpeech.SendSpeech`, and any `SteamMultiplayer.Send*` except `SendSpeech`/`SendPat` through `PartyShare` (Task 8).
- Party sharing: config `ShareWithParty` (bool, default `true`). Sends only when `LobbyData.Current.IsValid` and `LobbyData.Current.Type` is `k_ELobbyTypePrivate` or `k_ELobbyTypeFriendsOnly`. Max one speech send per 3 s.
- Allowed (user OK'd, "a bit broken is fine"): `Cat.Tap` (adds pets like typing does), game rotate/flip/scale/position APIs even though they persist. The game's own F1 (`MainCat.Reset`) is the escape hatch for any persisted weirdness; mention it in the README. `CatStateGuard` still restores what it captured at show end.
- Hotkey default `F9`, read with Win32 `GetAsyncKeyState` so it works unfocused. F9 during a show aborts it.
- Show acts (seconds from start): Normal 0–10, Off 10–25, LosingIt 25–45, Climax 45–55, Reset 55–60, Done ≥60.
- Ambush interval default 180–420 s random; `AmbushesEnabled` default true. Config section `General`.
- Bubble lines exactly: `hm?` (act Off), `i see you` (Climax). Ambush whispers pick from: `i see you`, `hm?`, `don't stop typing`, `...`.
- Any missing game field/type → log one warning and skip that effect; never throw out of `Update`/coroutines.
- Rendering: call `OnDemandRenderHelper.Instance.ResumeRendering()` when a show/ambush starts and `TryPauseRendering()` when it ends.

## Review Focus

1. **F9 pressed mid-act (any act)** → show stops within one frame, cat is back to exact pre-show transforms, no clones remain. Test: Task 6 Step 5 abort check in each act.
2. **Game quit mid-show** → next launch may be a bit off (allowed), but must not crash, and F1 restores a normal cat. Verify in Task 6 Steps 5–6.
3. **F9 held down** → triggers once, not every frame (edge detection). Test: Task 2 `HotkeyEdge` tests.
4. **Ambush fires while a show runs** → ambush skipped, scheduler re-arms. Test: Task 2 `AmbushScheduler_SkipsWhileBusy`.
5. **Cat is rotated/flipped/scaled by the user before the show** → restore returns to *those* values, not defaults. Test: Task 4 Step 3 manual check with rotated + flipped cat.

---

### Task 1: BepInEx install + plugin skeleton that loads

**Files:**
- Create: `ROOT/CursedBongo.sln`, `ROOT/src/CursedBongo/CursedBongo.csproj`, `ROOT/src/CursedBongo/Plugin.cs`, `ROOT/.gitignore`
- Game dir: add BepInEx 5 files (`winhttp.dll`, `doorstop_config.ini`, `BepInEx/`)

**Interfaces:**
- Produces: `CursedBongo.Plugin : BaseUnityPlugin` (GUID `com.cursedbongo.mod`, name `Cursed Bongo`, version `1.0.0`), static `Plugin.Log : ManualLogSource`, config entries `Plugin.Hotkey : ConfigEntry<KeyCode>`, `Plugin.AmbushesEnabled : ConfigEntry<bool>`, `Plugin.AmbushMinSeconds/AmbushMaxSeconds : ConfigEntry<float>`.

- [ ] **Step 1:** Confirm Bongo Cat is not running (`Get-Process BongoCat` returns nothing; if it does, ask the user to close it).
- [ ] **Step 2:** Download latest BepInEx 5.4.x `win_x64` zip from `https://github.com/BepInEx/BepInEx/releases` into a new empty scratch dir, list its contents, extract into the game dir. Expected: `winhttp.dll` + `BepInEx\core\BepInEx.dll` exist in game dir.
- [ ] **Step 3:** User launches Bongo Cat once via Steam, then closes it. Expected: `BepInEx\LogOutput.log` exists and contains `Chainloader started`.
- [ ] **Step 4:** `git init` in ROOT; create csproj targeting `netstandard2.1`, `LangVersion latest`, `AllowUnsafeBlocks false`, references (`Private=false`) to game `Assembly-CSharp.dll`, `UnityEngine.dll`, `UnityEngine.CoreModule.dll`, `UnityEngine.UI.dll`, `UnityEngine.InputLegacyModule.dll`, `UnityEngine.IMGUIModule.dll`, `Unity.TextMeshPro.dll`, `DOTween.dll`, and `BepInEx\core\BepInEx.dll`, `0Harmony.dll`. Paths via a `GameDir` MSBuild property. Post-build target copies `CursedBongo.dll` + `CursedBongo.Core.dll` to `$(GameDir)\BepInEx\plugins\CursedBongo\`.
- [ ] **Step 5:** `Plugin.Awake` binds the four config entries with the defaults from Global Constraints and logs `Cursed Bongo loaded`.
- [ ] **Step 6:** `dotnet build ROOT/CursedBongo.sln -c Release` → 0 errors; DLL present in plugins folder. Launch game → log contains `Cursed Bongo loaded`; `BepInEx\config\com.cursedbongo.mod.cfg` exists.
- [ ] **Step 7:** Commit `chore: BepInEx plugin skeleton`.

### Task 2: Core timing logic (tested)

**Files:**
- Create: `ROOT/src/CursedBongo.Core/CursedBongo.Core.csproj` (netstandard2.0), `ShowTimeline.cs`, `AmbushScheduler.cs`, `HotkeyEdge.cs`
- Create: `ROOT/tests/CursedBongo.Core.Tests/CursedBongo.Core.Tests.csproj` (net8.0, xUnit), `ShowTimelineTests.cs`, `AmbushSchedulerTests.cs`, `HotkeyEdgeTests.cs`
- Modify: `CursedBongo.csproj` adds ProjectReference to Core.

**Interfaces:**
- Produces:
  - `enum Act { Normal, Off, LosingIt, Climax, Reset, Done }`
  - `static class ShowTimeline { Act ActAt(float seconds); float ActStart(Act act); float Progress(Act act, float seconds) /* 0..1 within act, clamped */ ; const float TotalSeconds = 60f; }`
  - `class AmbushScheduler { AmbushScheduler(float minSeconds, float maxSeconds, System.Random rng); bool Tick(float deltaSeconds, bool busy); float SecondsUntilNext { get; } }` — `Tick` returns true exactly once when the countdown reaches 0 and `busy` is false; when busy at expiry it returns false and re-arms with a fresh random delay. If min > max, swap them; clamp min ≥ 10.
  - `class HotkeyEdge { bool Update(bool isDown); }` — true only on up→down transition.

- [ ] **Step 1: Write failing tests**

```csharp
[Theory]
[InlineData(0f, Act.Normal)] [InlineData(9.99f, Act.Normal)] [InlineData(10f, Act.Off)]
[InlineData(25f, Act.LosingIt)] [InlineData(45f, Act.Climax)] [InlineData(55f, Act.Reset)]
[InlineData(60f, Act.Done)] [InlineData(-1f, Act.Normal)]
public void ActAt_Boundaries(float s, Act expected) => Assert.Equal(expected, ShowTimeline.ActAt(s));

[Fact] public void Progress_MidClimax() => Assert.Equal(0.5f, ShowTimeline.Progress(Act.Climax, 50f), 3);
[Fact] public void Progress_ClampsOutsideAct() { Assert.Equal(0f, ShowTimeline.Progress(Act.Off, 5f)); Assert.Equal(1f, ShowTimeline.Progress(Act.Off, 30f)); }

[Fact] public void AmbushScheduler_FiresOnceWithinRange() {
  var s = new AmbushScheduler(180, 420, new Random(1));
  Assert.InRange(s.SecondsUntilNext, 180, 420);
  float t = s.SecondsUntilNext; Assert.False(s.Tick(t - 0.01f, false)); Assert.True(s.Tick(0.02f, false));
  Assert.InRange(s.SecondsUntilNext, 180, 420); }
[Fact] public void AmbushScheduler_SkipsWhileBusy() {
  var s = new AmbushScheduler(180, 420, new Random(1));
  Assert.False(s.Tick(s.SecondsUntilNext + 1, busy: true)); Assert.InRange(s.SecondsUntilNext, 180, 420); }
[Fact] public void AmbushScheduler_SwapsAndClamps() {
  var s = new AmbushScheduler(5, 1, new Random(1)); Assert.InRange(s.SecondsUntilNext, 10, 10); }

[Fact] public void HotkeyEdge_HeldFiresOnce() {
  var e = new HotkeyEdge(); Assert.True(e.Update(true)); Assert.False(e.Update(true));
  Assert.False(e.Update(false)); Assert.True(e.Update(true)); }
```

- [ ] **Step 2:** `dotnet test ROOT/tests/CursedBongo.Core.Tests` → FAIL (types missing).
- [ ] **Step 3:** Implement the three types per the Interfaces block. (Swap/clamp: min=max(10,min(a,b)), max=max(min, max(a,b)).)
- [ ] **Step 4:** `dotnet test` → all PASS.
- [ ] **Step 5:** Commit `feat: show timeline, ambush scheduler, hotkey edge`.

### Task 3: Game access layer

**Files:**
- Create: `ROOT/src/CursedBongo/GameRefs.cs`, `ROOT/src/CursedBongo/Win32.cs`

**Interfaces:**
- Consumes: `Plugin.Log`.
- Produces:
  - `static class Win32 { bool IsKeyDown(KeyCode key); Vector2 CursorUnityPos(); }` — `GetAsyncKeyState` (map `KeyCode.F1..F12` → VK 0x70+n; other keys: log warning once, return false). Cursor: `GetCursorPos` then convert to Unity screen space: `x - mainWindowPosition.x`, `Screen.height - (y - mainWindowPosition.y)` using `Screen.mainWindowPosition`.
  - `class GameRefs` with nullable properties, resolved by `bool TryResolve()` (true once `Cat.Instance` and `CatInventory.Instance.IsInitialized`): `Cat Cat`, `Transform CatRoot` (= `Cat.Instance.transform`), `Transform RotTransform` (= `Cat.catRotator.CatTransform`), `EmoteSpawner Emotes` (= `Cat.emoteSpawner`), `CatPatter Patter`, `CatSpeech Speech` (= `Cat.GetComponentInParent<Canvas>().GetComponentInChildren<CatSpeech>(true)`, prefer one whose private `_speechButton` is non-null), `Image BodyImage`, `Image RightPawImage`, `Image HatImage` (private fields `_bodyImage`, `_rightPawImage`, `_hatImage` via `AccessTools.Field`), `Sequence BobSequence` (private `_sequence` on `Cat.catBobbing`, may be null), `Sprite HeartSprite` (private `_heartIcon` on CatPatter).
  - `void Say(string text)` — sets `CatSpeech._speechText.text` and invokes private `ShowSpeech()` via reflection. Local only.

- [ ] **Step 1:** Implement both files. Each reflected member resolved once; missing → `Plugin.Log.LogWarning("CursedBongo: missing <name>")` and property stays null.
- [ ] **Step 2:** In `Plugin`, add a `CursedRunner : MonoBehaviour` (file `CursedRunner.cs`, on a `DontDestroyOnLoad` GameObject) whose `Update` resolves `GameRefs` once and logs `refs ok: speech=<bool> bob=<bool>`; on F9 edge logs `F9` and calls `Say("hm?")`.
- [ ] **Step 3:** Build, launch, press F9 with another window focused. Expected: log shows `refs ok: speech=True bob=True` (bob may be False if bobbing setting is off — acceptable), `F9`, and the bubble "hm?" appears over the cat. No exceptions in log.
- [ ] **Step 4:** Commit `feat: game refs, win32 input, local speech`.

### Task 4: CatStateGuard (snapshot/restore)

**Files:**
- Create: `ROOT/src/CursedBongo/CatStateGuard.cs`

**Interfaces:**
- Consumes: `GameRefs`.
- Produces: `class CatStateGuard { void Capture(GameRefs r); void Restore(GameRefs r); bool HasSnapshot { get; } }` — captures `localPosition/localRotation/localScale` of `CatRoot` and `RotTransform`, `BodyImage.sprite`, `RightPawImage.sprite`, `BodyImage.color`, `BobSequence?.timeScale`. `Restore` kills DOTween tweens on both transforms (`DOKill`), reapplies all values, destroys every plugin-created object registered via `void Track(GameObject go)`, clears the snapshot. Safe to call when nothing captured (no-op).

- [ ] **Step 1:** Implement.
- [ ] **Step 2:** Temporary debug in `CursedRunner`: F9 → Capture, then rotate `RotTransform` 37°, scale `CatRoot` ×2, tint body red, spawn+Track an empty GameObject; F9 again → Restore.
- [ ] **Step 3:** Manual: before testing, rotate the cat once with R and flip it with F (user settings). Press F9 → cat warps; press F9 → cat is back exactly rotated/flipped as before, normal colour. Restart game → cat still in the user's rotation/flip, normal size.
- [ ] **Step 4:** Remove debug, commit `feat: cat state guard`.

### Task 5: Cursed effects library

**Files:**
- Create: `ROOT/src/CursedBongo/CursedFx.cs`

**Interfaces:**
- Consumes: `GameRefs`, `CatStateGuard.Track`, `Win32.CursorUnityPos`.
- Produces (all on `class CursedFx(GameRefs r, CatStateGuard g)`; each returns immediately and no-ops if its ref is null):
  - `void SetBobSpeed(float timeScale)` — sets `BobSequence.timeScale`.
  - `void LookAtCursor(float maxDegrees)` — per-call: rotate `CatRoot` z toward cursor, clamped ±maxDegrees. (Called every frame by the show.)
  - `IEnumerator Flicker(float seconds)` — swap `BodyImage.sprite` to `RightPawImage.sprite` (wrong-looking body) for `seconds`, then back.
  - `void SelfTap()` — `Cat.Tap(1)`.
  - `void Rocket()` — `Emotes.SpawnEmoteParticle(HeartSprite, EmoteBehaviorOverride.Rocket)`.
  - `void Hearts(int n)` — n × `SpawnEmoteParticle(HeartSprite, EmoteBehaviorOverride.PetHearts)`.
  - `Tween Spin(float seconds)` — `RotTransform.DOLocalRotate(new Vector3(0,0,360), seconds, RotateMode.LocalAxisAdd)`.
  - `List<RectTransform> SpawnClones(int count)` — real clones: `Object.Instantiate(CatRoot.gameObject, CatRoot.parent)` at random positions inside `Screen` bounds (10% margin), each `g.Track`ed, so they keep the game's own animations and scripts. Clones are not Tapped by the global key hook (only the original `Cat.Instance` is). If instantiating throws or spams exceptions in the log, fall back to image-only clones (new GameObject with `Image`s copying `BodyImage`/`RightPawImage` sprites).
  - `void FleeCursor(IList<RectTransform> cats, float speedPxPerSec, float dt)` — move each away from cursor when within 300 px, clamped to screen.
  - `Tween GrowHuge(float scale, float seconds)` — `CatRoot.DOScale(CatRoot.localScale * scale, seconds).SetEase(Ease.InOutSine)` and move `CatRoot` toward screen centre over the same time.

- [ ] **Step 1:** Implement.
- [ ] **Step 2:** Temporary debug keys in `CursedRunner` (F10 cycles through effects one by one, logging the effect name), wrapped in Capture/Restore.
- [ ] **Step 3:** Manual: cycle all effects. Expected each visibly happens; after the cycle + Restore no clones remain and cat is normal. Log has no exceptions.
- [ ] **Step 4:** Remove debug keys, commit `feat: cursed effects`.

### Task 6: The Possession show

**Files:**
- Create: `ROOT/src/CursedBongo/PossessionShow.cs`
- Modify: `ROOT/src/CursedBongo/CursedRunner.cs`

**Interfaces:**
- Consumes: `ShowTimeline`, `HotkeyEdge`, `CursedFx`, `CatStateGuard`, `GameRefs`.
- Produces: `class PossessionShow { bool Running { get; } void Start(MonoBehaviour host); void Abort(); }` — `Abort` stops the coroutine, calls `Restore`, `TryPauseRendering`.

Act script (per frame, `t` = seconds since start; use `ShowTimeline.ActAt`/`Progress`):
- Normal: nothing.
- Off: `SetBobSpeed(1 + 2*p)`; `LookAtCursor(15)`; at entry `Say("hm?")`; one `Flicker(0.06f)` at t≈18.
- LosingIt: `SelfTap` every 0.15 s; `Rocket` every 0.8 s; at entry `Spin(1.2f)`; at t≈32 `SpawnClones(6)`; clones `LookAtCursor`-style rotate toward cursor.
- Climax 45–50: `FleeCursor(all incl. CatRoot, 900, dt)`, `Rocket` every 0.3 s. At t=50: stop everything, destroy clones, `SetBobSpeed(0)`, `GrowHuge(4, 3f)`, `Say("i see you")`.
- Reset: `Restore`, then `SelfTap` once, `Hearts(1)`.
- Done: `Running=false`, `TryPauseRendering`.

- [ ] **Step 1:** Implement; `CursedRunner` on F9 edge: if Running → Abort, else Capture + Start.
- [ ] **Step 2:** Build and run the full show. Expected: matches act script; ends with a normal cat.
- [ ] **Step 3:** Abort test: start the show and press F9 once in each act (5 runs). Expected each time: instant normal cat, no clones, no stuck rotation/scale/bob speed.
- [ ] **Step 4:** Hold F9 for 2 s → show starts once (does not toggle repeatedly).
- [ ] **Step 5:** Start show, quit Bongo Cat during Climax, relaunch → normal cat in the user's position/rotation/scale.
- [ ] **Step 6:** If anything stays weird after relaunch, F1 (game's reset) fixes it.
- [ ] **Step 7:** Commit `feat: the possession show`.

### Task 7: Ambushes

**Files:**
- Create: `ROOT/src/CursedBongo/Ambushes.cs`
- Modify: `ROOT/src/CursedBongo/CursedRunner.cs`

**Interfaces:**
- Consumes: `AmbushScheduler`, `CursedFx`, `CatStateGuard`, `PossessionShow.Running`, config entries.
- Produces: `class Ambushes { Ambushes(...); void Tick(float dt, MonoBehaviour host); }` — when scheduler fires and show not running and config enabled: Capture, run one random ambush, Restore. Ambush pool: Stare (`LookAtCursor(25)` for 2 s then freeze 1 s), Spin (`Spin(0.6f)`), Flicker (`Flicker(0.05f)`), Whisper (`Say` random line from Global Constraints).

- [ ] **Step 1:** Implement; log `ambush: <name>`.
- [ ] **Step 2:** Manual: set `AmbushMinSeconds=10`, `AmbushMaxSeconds=15` in the cfg, launch, watch ~2 min. Expected: several ambushes logged and visible, cat normal after each. Start the show right before an ambush is due → log shows no ambush during the show. Set `AmbushesEnabled=false` → none fire. Reset cfg to defaults.
- [ ] **Step 3:** Commit `feat: random ambushes`.

### Task 8: Party sharing

**Files:**
- Create: `ROOT/src/CursedBongo.Core/ShareGate.cs`, `ROOT/tests/CursedBongo.Core.Tests/ShareGateTests.cs`, `ROOT/src/CursedBongo/PartyShare.cs`
- Modify: `Plugin.cs` (config `ShareWithParty`), `PossessionShow.cs`, `Ambushes.cs` (call `PartyShare` where they `Say`)

**Interfaces:**
- Produces:
  - Core: `enum LobbyKind { None, Private, FriendsOnly, Public, Invisible }`; `class ShareGate { ShareGate(float speechCooldownSeconds); bool CanShare(bool enabled, LobbyKind kind); bool TryTakeSpeechSlot(float nowSeconds); }` — `CanShare` true only for enabled && (Private || FriendsOnly). `TryTakeSpeechSlot` true at most once per cooldown.
  - Plugin: `static class PartyShare { void Say(string text); void PatEveryone(); }` — `Say` always shows locally (`GameRefs.Say`) and additionally calls `SteamMultiplayer.SendSpeech(text)` when gate allows; `PatEveryone` calls `SteamMultiplayer.SendPat(member)` once for each lobby member except yourself (members from `LobbyData.Current`'s member list — find the exact property in decompiled Heathen `LobbyData`/`LobbyMemberInstance`) when gate allows. Map `LobbyData.Current.Type` (Steamworks `ELobbyType`) → `LobbyKind`.

- [ ] **Step 1: Failing tests**

```csharp
[Theory]
[InlineData(true, LobbyKind.Private, true)] [InlineData(true, LobbyKind.FriendsOnly, true)]
[InlineData(true, LobbyKind.Public, false)] [InlineData(true, LobbyKind.Invisible, false)]
[InlineData(true, LobbyKind.None, false)] [InlineData(false, LobbyKind.Private, false)]
public void CanShare_OnlyPrivateOrFriends(bool on, LobbyKind k, bool expected) => Assert.Equal(expected, new ShareGate(3).CanShare(on, k));

[Fact] public void SpeechSlot_Cooldown() {
  var g = new ShareGate(3); Assert.True(g.TryTakeSpeechSlot(0)); Assert.False(g.TryTakeSpeechSlot(2.9f)); Assert.True(g.TryTakeSpeechSlot(3f)); }
```

- [ ] **Step 2:** `dotnet test` → FAIL. **Step 3:** implement `ShareGate`. **Step 4:** `dotnet test` → PASS.
- [ ] **Step 5:** Implement `PartyShare`; replace show/ambush `Say` calls with `PartyShare.Say`; at the climax (t=50) call `PartyShare.PatEveryone()`.
- [ ] **Step 6:** Manual with a friend in a FriendsOnly/Private lobby, `ShareWithParty=true`: run the show. Friend sees "hm?", the frantic slapping, "i see you", and a pat on their cat. Then `ShareWithParty=false` → friend sees only the slapping (normal taps). In a public lobby with `true` → no speech or pats sent (log line `party share blocked: Public`).
- [ ] **Step 7:** Commit `feat: party sharing`.

### Task 9: README

- [ ] **Step 1:** `ROOT/README.md`: what it does, install (BepInEx 5 x64 + copy `BepInEx/plugins/CursedBongo`), config keys incl. `ShareWithParty` and the private/friends-only rule, F1 = game's reset, uninstall (delete `BepInEx/plugins/CursedBongo`; full vanilla: also delete `winhttp.dll`, `doorstop_config.ini`, `BepInEx/`, `.doorstop_version`).
- [ ] **Step 2:** Commit `docs: readme`.
