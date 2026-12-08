# Cat Takeover (v2.0) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** The cat acts on its own, escapes onto every monitor (stretch and hop), escalates over time and
across sessions through 30+ events, and pokes the real desktop harmlessly.

**Architecture:**
- **Core** (Unity-free, xUnit-tested) holds the decision-making: monitor geometry, the director (event
  picking, cooldowns, tiers), the control meter, session memory, and real-trick safety rules.
- **The plugin** holds the effects:
  - `DesktopLayer`: stretches or hops Bongo Cat's own window
  - `Takeover`: runs the director and the events
  - `Fakes`: drawn UI
  - `RealTricks`: cursor, windows, Notepad
  - `ScreenGrab`: desktop effects
  - events, each a coroutine with metadata
- `ChaosEngine` keeps the v1 per-keypress, stalker and chatter behaviour, but no longer runs mutations.
  The v1 mutations become Tier 1 events.

**Tech Stack:** C# net472 BepInEx 5 plugin, HarmonyX (bundled with BepInEx), DOTween and TMP from the game,
Win32 P/Invoke; Core is net472+netstandard2.0; tests are xUnit on net8.0.

**Spec:** `docs/superpowers/specs/2026-12-08-cat-takeover-design.md` (read it first; the event list lives
there).

## Global Constraints

- Work on a branch: `git checkout -b takeover-v2` before Task 1.
- **Nothing that harms a computer or loses work:**
  - no closing, minimizing or maximizing real windows
  - no `SendInput` or keystrokes into other apps
  - no files outside `%TEMP%\CursedBongo`
  - no registry, wallpaper, system cursor or settings changes
- Real window shoves move at most **200 px** and are restored exactly, so even a crash mid-shove leaves
  nothing important broken.
- Never call Pets, Shop or inventory APIs. Network only via `PartyShare.Say` and `PartyShare.PatEveryone`.
- Screen captures live in memory only and are destroyed after the effect.
- The engine is stripped: if an API doesn't compile against the game's DLLs, use another route; don't add
  Unity DLLs.
- **Close Bongo Cat before every `dotnet build`**, because the post-build copy into
  `BepInEx\plugins\CursedBongo` fails while the game holds the DLL.
- Lines follow the v1 tone: crude, rude, creepy, never sexual.
- All new config keys sit in section `Takeover` of `com.cursedbongo.mod.cfg`:

  | Key | Default |
  |---|---|
  | `Takeover` | `true` |
  | `MultiMonitor` | `Auto` (`Auto` / `HopOnly` / `Off`) |
  | `RealWorldTricks` | `true` |
  | `PanicKey` | `F10` |
  | `DebugEvent` | `""` |

- Test command: `dotnet test tests/CursedBongo.Core.Tests`.
- Build command: `dotnet build src/CursedBongo -c Release`.
- Game log: `D:\SteamLibrary\steamapps\common\BongoCat\BepInEx\LogOutput.log`.

## Review Focus

1. **Bongo Cat quits or crashes mid-stretch.** The next start must look normal. The game's own
   `MainScreenSetting.Start` re-applies the monitor, so never write PlayerPrefs `MAIN_MONITOR`. Task 4 checks
   this by hand.
2. **The user presses F8 (game's monitor switch) or plugs/unplugs a monitor between events.** Every event
   start calls `DesktopLayer.Refresh()`, and `Unstretch` reads the home monitor from PlayerPrefs at that
   moment, not a cached value. Task 4's tests check that the layout is rebuilt, and Task 4 has a manual F8
   check.
3. **A fullscreen game starts while an event runs.** `Takeover.Tick` checks once a second and aborts the
   event with cleanup. Task 3 tests the rule; Task 5 checks it by hand.
4. **Clicks on other apps during a stretch.** The big window must stay click-through except over the cat.
   Task 4 checks this by hand.
5. **Monitor layouts other than the author's:** single, stacked, a negative origin, dead space between
   different sizes. Task 1 tests these.

---

### Task 1: MonitorLayout (Core)

**Files:**
- Create: `src/CursedBongo.Core/MonitorLayout.cs`
- Test: `tests/CursedBongo.Core.Tests/MonitorLayoutTests.cs`

**Interfaces:**
- Produces:
  - `public readonly struct IntRect`
    - fields `Left`, `Top`, `Right`, `Bottom`
    - `Width`, `Height`
    - `static IntRect FromXYWH(int x, int y, int w, int h)`
    - `bool Contains(int x, int y)` (right/bottom exclusive)
    - `Equals`
  - `public enum Dir { Left, Right, Up, Down }`
  - `public sealed class MonitorLayout`
    - ctor `(IReadOnlyList<IntRect> monitors)`: throws `ArgumentException` if empty
    - `IReadOnlyList<IntRect> Monitors`
    - `IntRect Bounds`
    - `int IndexAt(int x, int y)`: -1 if on no monitor
    - `(int x, int y) Clamp(int x, int y)`: nearest point on any monitor
    - `(int x, int y) RandomPoint(System.Random rng, int margin)`: a uniformly random monitor, then a point
      at least `margin` px inside it
    - `int Neighbor(int index, Dir dir)`: the monitor whose centre lies in that direction (the dominant
      axis must agree), nearest by centre distance; -1 if none
    - `static (float x, float y) DesktopToWindow(float dx, float dy, IntRect window)` →
      `(dx - window.Left, window.Bottom - dy)`
    - `static (float x, float y) WindowToDesktop(float ux, float uy, IntRect window)`
    - `static (int dx, int dy) StretchShift(IntRect from, IntRect to)` →
      `(from.Left - to.Left, to.Bottom - from.Bottom)`: how far window-relative objects must move so they
      stay put on the desktop

- [ ] **Step 1: Write the failing tests**

```csharp
using CursedBongo.Core;
using Xunit;

public class MonitorLayoutTests
{
    // The author's setup: left 1920x1200 raised 72px, laptop, right 1920x1080.
    static readonly IntRect L = IntRect.FromXYWH(-1920, -72, 1920, 1200);
    static readonly IntRect P = IntRect.FromXYWH(0, 0, 1920, 1200);
    static readonly IntRect R = IntRect.FromXYWH(1920, 0, 1920, 1080);
    static MonitorLayout Three() => new MonitorLayout(new[] { P, L, R }); // enumeration order is not spatial

    [Fact] public void Bounds_CoverAll() => Assert.Equal(new IntRect(-1920, -72, 3840, 1200), Three().Bounds);
    [Fact] public void IndexAt_OnMonitor() { Assert.Equal(0, Three().IndexAt(100, 100)); Assert.Equal(1, Three().IndexAt(-100, -50)); }
    [Fact] public void IndexAt_DeadSpace() => Assert.Equal(-1, Three().IndexAt(3000, 1150));
    [Fact] public void Clamp_DeadSpaceToNearest() => Assert.Equal((3000, 1079), Three().Clamp(3000, 1150));
    [Fact] public void Clamp_OnMonitorUnchanged() => Assert.Equal((10, 10), Three().Clamp(10, 10));
    [Fact] public void Neighbor_SideBySide() { var m = Three(); Assert.Equal(2, m.Neighbor(0, Dir.Right)); Assert.Equal(1, m.Neighbor(0, Dir.Left)); Assert.Equal(-1, m.Neighbor(2, Dir.Right)); }
    [Fact] public void Neighbor_Stacked()
    {
        var m = new MonitorLayout(new[] { IntRect.FromXYWH(0, 0, 1920, 1080), IntRect.FromXYWH(0, -1080, 1920, 1080) });
        Assert.Equal(1, m.Neighbor(0, Dir.Up)); Assert.Equal(0, m.Neighbor(1, Dir.Down)); Assert.Equal(-1, m.Neighbor(0, Dir.Left));
    }
    [Fact] public void Single_NoNeighbors()
    {
        var m = new MonitorLayout(new[] { P });
        foreach (Dir d in Enum.GetValues(typeof(Dir))) Assert.Equal(-1, m.Neighbor(0, d));
    }
    [Fact] public void RandomPoint_AlwaysOnAMonitor()
    {
        var m = Three(); var rng = new Random(1);
        for (int i = 0; i < 1000; i++) { var (x, y) = m.RandomPoint(rng, 50); Assert.NotEqual(-1, m.IndexAt(x, y)); }
    }
    [Fact] public void Empty_Throws() => Assert.Throws<ArgumentException>(() => new MonitorLayout(Array.Empty<IntRect>()));
    [Fact] public void DesktopToWindow_TopLeftOrigin()
    {
        var win = Three().Bounds;
        Assert.Equal((1920f, 1200f), MonitorLayout.DesktopToWindow(0, 0, win));
        Assert.Equal((0f, 1272f), MonitorLayout.DesktopToWindow(-1920, -72, win));
    }
    [Fact] public void WindowToDesktop_RoundTrips()
    {
        var win = Three().Bounds; var (ux, uy) = MonitorLayout.DesktopToWindow(123, 456, win);
        Assert.Equal((123f, 456f), MonitorLayout.WindowToDesktop(ux, uy, win));
    }
    [Fact] public void StretchShift_FromPrimary() => Assert.Equal((1920, 0), MonitorLayout.StretchShift(P, Three().Bounds));
    [Fact] public void StretchShift_FromRight() => Assert.Equal((3840, 120), MonitorLayout.StretchShift(R, Three().Bounds));
}
```

(`IntRect`'s primary ctor is `(left, top, right, bottom)`.)

- [ ] **Step 2: Run the tests and make sure they fail.** Expected: a compile error, because `IntRect`
  isn't defined.
- [ ] **Step 3: Implement `MonitorLayout.cs`** with the members above.
- [ ] **Step 4: Run the tests.** Expected: all pass, and the 36 v1 tests still pass.
- [ ] **Step 5: Commit** with `feat(core): monitor layout geometry`.

---

### Task 2: Director and ControlMeter (Core)

**Files:**
- Create: `src/CursedBongo.Core/Director.cs`
- Test: `tests/CursedBongo.Core.Tests/DirectorTests.cs`

**Interfaces:**
- Produces:
  - `[Flags] public enum Needs { None = 0, MultiMonitor = 1, Stretch = 2, RealTricks = 4 }`
  - `public sealed class EventSpec`
    - ctor `(string name, int tier, float weight = 1f, float cooldown = 60f, Needs needs = Needs.None,
      bool rare = false, int minSessions = 0)`
    - read-only properties of the same names
  - `public struct Abilities { public int Monitors; public bool StretchOk; public bool RealTricks; public int Sessions; }`
  - `public sealed class Director`
    - ctor `(IReadOnlyList<EventSpec> catalog, System.Random rng)`
    - `const int HistorySize = 8`
    - `const float RareChance = 0.01f`
    - `EventSpec Pick(float now, int tier, Abilities a, string forced = null)`
    - `void Record(EventSpec e, float now)`
    - `float NextGap(float control, float intensity)`
  - `public sealed class ControlMeter`
    - ctor `(float start)`
    - `float Value`, clamped to 0..100
    - `void Add(float v)`
    - `void Tick(float dt, float intensity, bool raging)`
    - `int Tier`: 1 below 30, 2 from 30, 3 from 65
    - `static float RatePerSecond(float intensity) => intensity / 70f`. Raging doubles the rate.

**Pick rules, in order:**
1. If `forced` names an event in the catalog, return it, ignoring every other rule.
2. Eligible events are those with `Tier <= tier`, needs met by `a`, `MinSessions <= a.Sessions`, and off
   cooldown (`now >= lastRun + Cooldown`).
3. With probability `RareChance`, choose among eligible rare events, if any. Otherwise choose among eligible
   non-rare events, weighted by `Weight`. Exclude events in the last `HistorySize` records; if that excludes
   everything, use the least recently run one.
4. Return `null` if nothing is eligible.

**NextGap:** `uniform(20, 90) / max(1, intensity) * (1 - 0.5 * control / 100)`.

- [ ] **Step 1: Write the failing tests** in `DirectorTests.cs`. Use the helper
  `static EventSpec E(string n, int tier = 1, ...)`. Facts:
  - `Pick_RespectsTier`: catalog with tier 1, 2 and 3 events, `tier: 1`, 500 picks (with Record): never
    tier >1.
  - `Pick_NoRepeatWithinHistory`: 12 tier-1 events, 300 picks with Record: every window of 8 consecutive
    picks is distinct.
  - `Pick_FewEvents_StillPicksAndNeverBackToBack`: 3 events, 100 picks: never null, never the same as the
    previous pick.
  - `Pick_Cooldown`: "A" (cooldown 100) and "B". After Record(A, 0), `Pick(50)` is never A in 50 tries;
    with B removed (catalog [A] only) `Pick(150)` returns A.
  - `Pick_Needs`: an event needing MultiMonitor is never picked with `Monitors = 1`. The same holds for
    Stretch with `StretchOk = false`, RealTricks with `RealTricks = false`, and `minSessions: 3` with
    `Sessions = 2`.
  - `Pick_Forced`: `forced: "Escape"` returns Escape even when it is tier 3, `tier: 1`, and on cooldown.
    An unknown forced name picks normally.
  - `Pick_RareAboutOnePercent`: 20 normal events and 1 rare event, seed 7, 20000 picks with Record: rare
    count between 100 and 400.
  - `Pick_NothingEligible_Null`: a catalog of only tier-3 events with `tier: 1` returns null.
  - `NextGap_Bounds`: at intensity 1 and control 0, all of 1000 gaps are in [20, 90]. At intensity 3.5 and
    control 100, all are in [2.857, 12.858].
  - `Control_TierThresholds`: 29.9 → 1, 30 → 2, 64.9 → 2, 65 → 3. `Add(500)` clamps to 100.
  - `Control_TenMinutesToTier2`: from 0, 600 × `Tick(1, 3.5f, false)` gives Value in [28, 32]. 1500 ticks
    give Tier 3.
  - `Control_RagingDoubles`: 10 s raging adds twice what 10 s calm adds.
- [ ] **Step 2: Run the tests.** Expected: they fail with a compile error.
- [ ] **Step 3: Implement `Director.cs`.**
- [ ] **Step 4: Run the tests.** Expected: all pass.
- [ ] **Step 5: Commit** with `feat(core): director and control meter`.

---

### Task 3: SessionMemory and RealTrickRules (Core)

**Files:**
- Create: `src/CursedBongo.Core/SessionMemory.cs`
- Create: `src/CursedBongo.Core/RealTrickRules.cs`
- Test: `tests/CursedBongo.Core.Tests/SessionAndRulesTests.cs`

**Interfaces:**
- Produces:
  - `public sealed class SessionState`
    - `int Sessions`
    - `double TotalMinutes`
    - `float LastPeak`
    - `HashSet<string> Seen`
  - `public static class SessionMemory`
    - `SessionState Load(string path)`: missing or corrupt file gives defaults, never throws
    - `void Save(string path, SessionState s)`
    - `float StartingControl(SessionState s) => 0.3f * s.LastPeak`
  - File format: plain `key=value` lines (`sessions`, `minutes`, `peak`, `seen` as a comma list), at
    `BepInEx\config\CursedBongo.state.txt`. This is my call, replacing the spec's "JSON": no JSON library
    exists on net472/netstandard2.0 without a new dependency.
  - `public static class RealTrickRules`
    - `bool IsFullscreen(IntRect window, IntRect monitor)`: window covers the monitor
    - `bool KidnapAllowed(bool mouseButtonDown, bool fullscreen)`
    - `bool BrokeFree((int x, int y) expected, (int x, int y) actual)`: distance > 60
    - `const int MaxShove = 200`
    - `(int x, int y) ShoveTarget(IntRect window, int dx, int dy, MonitorLayout layout)`: clamps `dx` and
      `dy` to ±MaxShove, then clamps so the point 20 px below the window's top-centre stays on a monitor
      (`layout.Clamp`), and returns the new top-left

- [ ] **Step 1: Write the failing tests:**
  - `Load_Missing_Defaults` (Sessions 0)
  - `RoundTrip` (Sessions 3, minutes 42.5, peak 71, Seen {"Escape", "BSOD"})
  - `Load_Garbage_Defaults` (file with `"\0\0{{{"`)
  - `StartingControl_ThirtyPercent` (peak 80 gives 24)
  - `IsFullscreen` cases: equal, larger and smaller rects
  - `KidnapAllowed` truth table
  - `BrokeFree` at 59 / 61 px
  - `ShoveTarget_Clamped`: dx 900 moves by exactly 200
  - `ShoveTarget_StaysOnMonitor`: a window near the right edge of the single monitor P, dx +200, ends with
    its top-centre + 20 on P

  Use `Path.GetTempFileName()` for files.
- [ ] **Step 2: Run the tests.** Expected: they fail with a compile error.
- [ ] **Step 3: Implement both files.**
- [ ] **Step 4: Run the tests.** Expected: all pass.
- [ ] **Step 5: Commit** with `feat(core): session memory and real-trick safety rules`.

---

### Task 4: Native calls, DesktopLayer, OutOfBounds patch

**Files:**
- Create: `src/CursedBongo/Native.cs`. New P/Invokes only; `Win32.cs` stays for hotkeys and the
  cursor-to-Unity conversion. Make `Win32.MainWindow()` public.
- Create: `src/CursedBongo/DesktopLayer.cs`
- Create: `src/CursedBongo/OutOfBoundsPatch.cs`
- Modify: `src/CursedBongo/Plugin.cs`: add the `Takeover` config keys, and call
  `new Harmony("com.cursedbongo.mod").PatchAll(typeof(OutOfBoundsPatch))` in `Awake`
- Modify: `src/CursedBongo/Win32.cs:73-79`: `CursorUnityPos` stays correct when stretched (it already uses
  `ScreenToClient`, so just verify)

**Interfaces:**
- Consumes: `IntRect` and `MonitorLayout` (Task 1).
- Produces:
  - `Native` (static), with these calls:
    - `List<IntRect> Monitors()`: `EnumDisplayMonitors`, the same order the game uses
    - `IntRect WindowRect(IntPtr h)`
    - `void Place(IntPtr h, IntRect r)`: `SetWindowPos` with `HWND_TOPMOST`,
      `SWP_NOACTIVATE | SWP_SHOWWINDOW`
    - `void SetRegion(IntPtr h, IEnumerable<IntRect> rects, IntRect window)`: `CreateRectRgn` per monitor,
      offset to window-relative, combined with `CombineRgn(RGN_OR)`, then `SetWindowRgn`
    - `(int x, int y) Cursor()`
    - `void SetCursor(int x, int y)`
    - `bool AnyMouseButtonDown()`: VK 1, 2, 4
    - `IntPtr Foreground()`
    - `uint Pid(IntPtr h)`
    - `string ClassName(IntPtr h)`
    - `bool IsZoomed(IntPtr h)`
    - `bool IsIconic(IntPtr h)`
    - `void Move(IntPtr h, int x, int y)`: `SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE`
  - `public sealed class DesktopLayer`
    - `MonitorLayout Layout`
    - `bool Stretched`
    - `bool StretchAvailable`: false after a failed health check, or if `MultiMonitor != Auto`
    - `int CurrentMonitor`
    - `static bool Active`: true while stretched or hopped away from home; read by the patch
    - `void Refresh()`
    - `IEnumerator Stretch()`: sets `Stretched`, or on a failed health check unstretches, sets
      `StretchAvailable = false` and logs
    - `void Unstretch()`
    - `bool HopTo(int monitor)`
    - `void HopHome()`
    - `Vector3 ToUnity(int x, int y)`
    - `(int x, int y) ToDesktop(Vector3 p)`
    - `Vector3 RandomPoint(int margin)`: Unity coords on a monitor currently covered by the window
    - `Vector3 Clamp(Vector3 unityPos)`
    - `IntRect MonitorRectUnity(int i)`: that monitor's rect in Unity coords

**Behaviour:**
- **Stretch:**
  1. Remember the window rect.
  2. `Native.Place(Layout.Bounds)`, then `Native.SetRegion`.
  3. Shift every direct child of every root `Canvas` by `StretchShift(old, Bounds)` (in Unity units: x is
     +dx, y is +dy).
  4. `ResumeRendering`, then wait 3 frames.
  5. Health check: `WindowRect == Bounds` and `Screen.width == Bounds.Width` (±2).
- **Unstretch:**
  1. Shift back by the negative of the stretch shift.
  2. `TransparentWindow.OSInstance.MoveWindowToMonitor(PlayerPrefs.GetInt("MAIN_MONITOR", 0))`. Reading
     the index fresh handles F8.
  3. Never write PlayerPrefs.
- **Hops** use `TransparentWindow.OSInstance.MoveWindowToMonitor(i)` too. Canvas children stay
  window-relative, so nothing to shift.
- **Log lines:**
  - `desktop: N monitors, bounds L,T,R,B`
  - `desktop: stretch ok` or `desktop: stretch FAILED (...), hop only`
  - `harmony: patched OutOfBoundsFix`
- **OutOfBoundsPatch:** `[HarmonyPatch(typeof(BongoCat.Draggable), nameof(BongoCat.Draggable.OutOfBoundsFix))]`.
  The prefix sets `__result = false; return false;` when `DesktopLayer.Active`.

- [ ] **Step 1: Write the code above.** Add a temporary debug hook to `CursedRunner`: F11 toggles
  Stretch/Unstretch, F12 hops to the next monitor. It is removed in Task 5.
- [ ] **Step 2: Build.** Run `dotnet build src/CursedBongo -c Release`. Expected: `Build succeeded`. Any
  stripped-API compile error has to be routed around here.
- [ ] **Step 3: Check it in the game.** The log shows the monitor line and the harmony line. Then:
  - F11: the cat stays visually in place; dragging it onto another monitor works; clicking other apps
    anywhere works; dead corners stay clickable.
  - F11 again: back to normal.
  - F12: the cat appears on the next monitor; F12 cycles home.
  - F8 while stretched, then F11: it lands on the monitor F8 chose.
  - Quit while stretched and restart: normal.
  - Mixed scaling: drag the cat across the laptop/monitor border while stretched. There must be no jump
    or offset, and the cat must line up with the cursor. If it doesn't, the process isn't per-monitor DPI
    aware: convert with `GetDpiForMonitor` in `Native.Monitors()` and log which path is used.
- [ ] **Step 4: Commit** with `feat: desktop layer (stretch + hop) and out-of-bounds patch`.

---

### Task 5: Event framework, Takeover runner, ported mutations, Escape and Hopscotch

**Files:**
- Create:
  - `src/CursedBongo/Events/CatEvent.cs`
  - `src/CursedBongo/Events/EventContext.cs`
  - `src/CursedBongo/Events/Tier1Events.cs`
  - `src/CursedBongo/Events/Tier2Events.cs`
  - `src/CursedBongo/Events/EventCatalog.cs`
  - `src/CursedBongo/Takeover.cs`
- Modify: `src/CursedBongo/ChaosEngine.cs`:
  - delete `RunMutation`, `_mutation` and `_nextMutation`
  - `Mutating` becomes `public Func<bool> Busy` (set to `() => takeover.Running`)
  - expose `public bool Raging => _rage.TapsPerSecond > 5f`
- Modify: `src/CursedBongo/CursedRunner.cs`:
  - create `DesktopLayer`, the `EventContext` and `Takeover`
  - remove the F11/F12 debug hook
  - panic key edge goes to `takeover.Panic()`
  - F9 calls `takeover.AbortCurrent()` before the show
  - the exception path and `OnApplicationQuit` call `takeover.AbortCurrent()` and `takeover.SaveMemory()`
- Modify: `src/CursedBongo/Lines.cs`: add `Taunt` (hop/escape taunts) and `Panic` pools

**Interfaces:**
- Consumes: `Director`, `ControlMeter`, `EventSpec`, `Abilities` (Task 2); `SessionMemory` (Task 3);
  `DesktopLayer` (Task 4).
- Produces:
  - `public sealed class CatEvent`
    - `EventSpec Spec`
    - `Func<EventContext, IEnumerator> Run`
    - ctor `(EventSpec spec, Func<EventContext, IEnumerator> run)`
  - `public sealed class EventContext`
    - fields `GameRefs R`, `CatStateGuard G`, `CursedFx Fx`, `DesktopLayer Desk`, `MonoBehaviour Host`,
      `RealTricks Real`, `Fakes Fakes`, `SessionState Memory`
    - `float Intensity`
    - `void Say(string s)` (calls `PartyShare.Say`)
    - `void CleanUp()`: `Real?.RestoreAll()`, `Fakes?.Clear()`, `Desk.Unstretch()` / `HopHome()`,
      `G.Restore(R)`, `Fx.ForgetTilts()`, `TryPauseRendering()`
    - `Real` and `Fakes` stay null until Tasks 6 and 8
  - `static class EventCatalog`: `IReadOnlyList<CatEvent> All` built from `Tier1Events.All`,
    `Tier2Events.All`, and later tiers
  - `public sealed class Takeover`
    - ctor `(EventContext ctx, IReadOnlyList<CatEvent> catalog, string memoryPath)`
    - `bool Running`
    - `float Control`
    - `void Tick(float dt, bool raging)`
    - `void Panic()`
    - `void AbortCurrent()`
    - `void SaveMemory()`

**Takeover.Tick:**
- If `Takeover` is off or `ChaosLevel` is 0: do nothing.
- Once a second, if the foreground window is fullscreen (`RealTrickRules.IsFullscreen`, excluding our pid
  and the classes `Progman`, `WorkerW`, `Shell_TrayWnd`): abort any event and pause.
- While the panic pause is on (10 min): do nothing.
- Otherwise, when idle and past `_nextEvent`:
  1. `Desk.Refresh()`
  2. Build `Abilities` (monitors, `StretchAvailable`, `RealWorldTricks`, `Memory.Sessions`).
  3. `Pick(now, meter.Tier, abilities, DebugEvent)`, then `Record` it, `meter.Add(2)`, and start the
     coroutine wrapped so `CleanUp()` always runs.
  4. Log `takeover: <name> (control NN, tier T)`.
  5. `_nextEvent = now + NextGap(...)`, or 5 s if `DebugEvent` is set.
- Every tick: `meter.Tick(dt, intensity, raging)`. The peak goes into `Memory.LastPeak`.
- **Panic:** `AbortCurrent()`, then `Say(Lines.Panic.Next())`, then pause for 10 minutes. Log
  `takeover: panic`.
- **Memory:** loaded at construction, `Sessions++`; the meter starts at
  `SessionMemory.StartingControl(prev)`; `SaveMemory` adds minutes.

**Events in this task:**
- **Tier 1 (13):** the v1 mutation cases, moved verbatim from `ChaosEngine.RunMutation`, one `CatEvent`
  each. Names: `LongCat`, `Pancake`, `FatCat`, `Tiny`, `UpsideDown`, `Rainbow`, `Teleport`, `CloneBurst`,
  `Fart`, `DrumSolo`, `SpinOut`, `Vibrate`, `Flicker`. Cooldown 60, weight 1. Teleport and CloneBurst use
  `Desk.RandomPoint` rather than `CursedFx.RandomOnScreen`.
- **Tier 2:**
  - `Escape` (`Needs.Stretch`, cooldown 180). Stretch, then run off the nearest edge of the home monitor,
    visit 2–4 random points on other monitors (`DOMove`, OutCubic, ~1.2 s each, taunting), and come back.
    On a single monitor, `Needs` keeps it out.
  - `Hopscotch` (`Needs.MultiMonitor`, cooldown 180). 3–5 hops: shrink to zero, `HopTo` the next monitor,
    pop in with OutBack, `Say(Lines.Taunt.Next())`, wait 1.5 s. End with `HopHome`.
- `CursedFx.RandomOnScreen/ClampToScreen/ScreenCenter` keep working for single-screen code. New
  multi-monitor code uses `Desk`.

- [ ] **Step 1: Write the code above.**
- [ ] **Step 2: Run the build and tests.** Expected: `Build succeeded`; all Core tests pass.
- [ ] **Step 3: Check it in the game:**
  - With `DebugEvent = Escape`, the cat escapes across all monitors every ~5 s and returns. The log shows
    `takeover: Escape`.
  - With `DebugEvent = Hopscotch`, it hops.
  - F10 mid-event restores everything and logs a panic.
  - With `DebugEvent` empty, events appear on their own while you're idle, and v1 typing reactions still
    work.
  - A fullscreen video in the foreground: no events.
  - `MultiMonitor = HopOnly`: Escape is never picked.
- [ ] **Step 4: Commit** with `feat: takeover director with ported mutations, escape and hopscotch`.

---

### Task 6: Fakes (drawn UI) and the events that use them

**Files:**
- Create:
  - `src/CursedBongo/Fakes.cs`
  - `src/CursedBongo/Events/Tier3Events.cs`
- Modify:
  - `src/CursedBongo/Events/Tier1Events.cs`
  - `src/CursedBongo/Events/Tier2Events.cs`
  - `src/CursedBongo/Events/EventCatalog.cs`
  - `src/CursedBongo/CursedRunner.cs` (set `ctx.Fakes`)
  - `src/CursedBongo/Lines.cs`: pools `ErrorPopup`, `Progress`, `Whisper`, `Ransom`

**Interfaces:**
- Produces: `public sealed class Fakes`
  - ctor `(GameRefs r)`
    - creates its own `Canvas` (`ScreenSpaceOverlay`, `sortingOrder = 32000`) with a `GraphicRaycaster`
    - full-stretch anchors, so it covers the whole window when stretched
    - `HideAndDontSave`
    - TMP font from `r.Speech`'s `_speechText.font`
  - `TMP_Text Text(RectTransform parent, string s, float size, Color c)`
  - `RectTransform Panel(Vector3 unityPos, Vector2 size, Color bg)`
  - `RectTransform ErrorPopup(string title, string body, string button, Vector3 at)`: the child named
    `"Button"` has a `Button` component
  - `FakeProgress Progress(string label, Vector3 at)`, with `void Set(float t01)` and
    `RectTransform Root`
  - `RectTransform FullScreen(IntRect monitorUnityRect, Color bg)`
  - `RectTransform FakeCursor()`: a white arrow built from Images or a TMP glyph the font has
  - `void Clear()`: destroys everything it made

**Events:**
- **Tier 1:**
  - `Stare` (10 s `LookAtCursor`, silent, then "...")
  - `Mimic`: record the last 20 `Cat.OnTap` times while waiting, then replay them 2 s later as
    `Fx.SelfTap()` with the same spacing. Listen through a static recorder in `Takeover` that ChaosEngine's
    OnTap feeds.
  - `FakeCursor` (follows the real cursor with a 0.4 s lag and an offset, then wanders off)
  - `Peek` (slide 80% off the home monitor's nearest edge, peek back twice)
  - `Whisper` (three `Lines.Whisper`, tiny speech scale)
- **Tier 2:**
  - `ErrorPopup`: the popup flees the cursor within 150 px, using `CursedFx.FleeCursor` logic. After 8 s it
    pops in hearts.
  - `ProgressBar`: a joke label that goes to 87% and stalls; "jk" at the end.
- **Tier 3:**
  - `BSOD` (`Needs.None`; stretched if available). A blue `FullScreen` on every monitor in the window,
    6 s, with the text "Your PC ran into a cat :(" and a "QR code" that is a clone of the cat. Then "jk".
    Cooldown 600.
  - `Ransom` (popup "your pets have been encrypted. send 1000 pats", a pay button that `SelfTap`s 20×).
    Cooldown 600.

- [ ] **Step 1: Write the code above.**
- [ ] **Step 2: Build.** Expected: `Build succeeded`.
- [ ] **Step 3: Check it in the game:** force each of the 9 new events with `DebugEvent`. They're visible,
  they clean up (nothing left on screen afterwards), and F10 mid-BSOD clears it at once.
- [ ] **Step 4: Commit** with `feat: drawn fakes and nine events`.

---

### Task 7: Multi-monitor spectacle events

**Files:**
- Modify:
  - `src/CursedBongo/Events/Tier2Events.cs`
  - `src/CursedBongo/Events/Tier3Events.cs`
  - `src/CursedBongo/Events/EventCatalog.cs`

**Events** (all `Needs.Stretch` unless noted; each stretches at the start and relies on `CleanUp` to
unstretch):
- **Tier 2:**
  - `Peekaboo` (`MultiMonitor`): hide at the edge of another monitor; within 300 px of the cursor, duck
    out and reappear elsewhere, ×4.
  - `CloneEveryMonitor`: one clone in the centre of each monitor (`MonitorRectUnity`), all
    `LookAtCursor` for 6 s, then pop.
  - `Conga`: 8 + 4×intensity clones follow the cat along a path through every monitor's centre (each clone
    lags the leader's position history by 0.15 s × index).
  - `Gravity`: fall to the bottom of the current monitor with OutBounce, then bounce horizontally along the
    monitors' bottoms (`Clamp` keeps it on-screen).
  - `CatRain`: clones spawn at random x on each monitor's top, fall with InQuad, and pop into hearts at the
    bottom. 3 s.
- **Tier 3:**
  - `Giant`: move to the bounds centre clamped to a monitor, scale until the cat is as wide as
    `Bounds.Width`, `LookAtCursor` for 8 s, `Say("you work for me now")`.

- [ ] **Step 1: Write the events.**
- [ ] **Step 2: Build.** Expected: `Build succeeded`.
- [ ] **Step 3: Check it in the game:** force each of the 6 events on 3 monitors. Then, with
  `MultiMonitor = HopOnly`, check that none of them are picked unforced. Run 10 minutes unforced at
  `ChaosLevel` 3 and check in the log that there are no repeats within any 8 events.
- [ ] **Step 4: Commit** with `feat: multi-monitor spectacle events`.

---

### Task 8: RealTricks and real-desktop events

**Files:**
- Create: `src/CursedBongo/RealTricks.cs`
- Modify:
  - `src/CursedBongo/Events/Tier2Events.cs`
  - `src/CursedBongo/Events/Tier3Events.cs`
  - `src/CursedBongo/Events/EventCatalog.cs`
  - `src/CursedBongo/CursedRunner.cs` (set `ctx.Real`)
  - `src/CursedBongo/Lines.cs`: pool `Letter`, a function `Lines.Letter(SessionState)` that returns the
    letter text using sessions and minutes

**Interfaces:**
- Consumes: `RealTrickRules`, `Native`, `DesktopLayer`.
- Produces: `public sealed class RealTricks`
  - `IEnumerator Kidnap(float seconds, Func<float, (int x, int y)> path)`: per frame, stop if
    `!KidnapAllowed` or `BrokeFree` (log `real: broke free`, Say "fine, keep it"). Max 5 s, enforced inside.
  - `bool TryShove(IntPtr h, int dx, int dy)`:
    - skip if `IsZoomed`, `IsIconic`, fullscreen, own pid, or a shell class
    - remember the original rect the first time
    - move to `ShoveTarget`
    - return false on failure
  - `IntPtr ForegroundTarget()` (the foreground window if shove-able, else `Zero`)
  - `void RestoreAll()`: moves every remembered window back exactly, then clears
  - `bool OpenLetter(string text)`: write `%TEMP%\CursedBongo\dear_human.txt` and
    `Process.Start("notepad.exe", path)`. Rate-limited to once per 30 min inside the class.

All public methods are no-ops when `RealWorldTricks` is false.

**Events** (all `Needs.RealTricks`):
- **Tier 2:**
  - `CursorKidnap`: 3 s, the cursor circles the cat (radius 120).
  - `WindowBully`: walk the cat to the foreground window's edge (desktop to Unity via `Desk.ToUnity`),
    shove 3×, then return. `CleanUp` restores.
- **Tier 3:**
  - `NotepadLetter` (cooldown 1800, `minSessions: 2`): "i wrote you something".
  - `CursorPossession`: 5 s, the cursor draws a heart curve.
  - `WindowConga` (cooldown 600): the foreground window plus up to 2 other visible top-level windows,
    found via `EnumWindows` and filtered with `TryShove`, wiggle ±40 px for 4 s, then restore.

- [ ] **Step 1: Write the code above.**
- [ ] **Step 2: Build.** Expected: `Build succeeded`.
- [ ] **Step 3: Check it in the game:** force each event and check:
  - Kidnap: hold the left mouse button during it and it stops at once; yank the mouse and it "breaks
    free".
  - Bully: the window goes back to the exact same spot. A maximized window is never touched.
  - Letter: Notepad opens with the file, and nothing gets typed.
  - With `RealWorldTricks = false`, none of them are picked.
  - F10 mid-WindowConga puts the windows back.
- [ ] **Step 4: Commit** with `feat: harmless real-desktop tricks`.

---

### Task 9: Desktop screen effects

**Files:**
- Create: `src/CursedBongo/ScreenGrab.cs`
- Modify:
  - `src/CursedBongo/Events/Tier3Events.cs`
  - `src/CursedBongo/Events/EventCatalog.cs`

**Interfaces:**
- Produces: `public static class ScreenGrab`
  - `Texture2D Capture(IntRect desktopRect)`:
    1. `GetDC(IntPtr.Zero)`, `CreateCompatibleDC`, `CreateDIBSection` (32 bpp, top-down), `BitBlt`
       `SRCCOPY`
    2. copy to a `byte[]`
    3. `new Texture2D(w, h, TextureFormat.BGRA32, false)`
    4. flip rows for Unity's bottom-up order
    5. `LoadRawTextureData`, `Apply`
    6. release all GDI objects in `finally`
  - `RawImage Show(Fakes f, Texture2D tex, IntRect monitorUnityRect, Rect uv)`

  The texture is destroyed in `Fakes.Clear()`; register it there.

**Events** (Tier 3, `Needs.None`, cooldown 900 each; capture the home monitor, or every monitor when
stretched):
- `Melt`: 24 vertical slices, each sliding down at a random speed, 4 s.
- `Shatter`: an 8×6 tile grid flies outward with spin, 2.5 s.
- `Flip`: the snapshot rotates 180° with OutBack, holds 3 s, flips back.
- `Eaten`: the cat crosses the monitor; tiles within 150 px of it vanish with a punch, then everything
  fades.

- [ ] **Step 1: Write the code above.**
- [ ] **Step 2: Build.** Expected: `Build succeeded`. If `LoadRawTextureData` or `RawImage` isn't
  available in the stripped DLLs and `SetPixels32` doesn't work either, **drop this task**: delete
  `ScreenGrab.cs`, note it in the README, and move on.
- [ ] **Step 3: Check it in the game:** force each effect. The snapshot lines up with the real desktop
  (with no visible offset on the mixed-scaling laptop), nothing is left after cleanup, and memory doesn't
  grow over 10 forced runs (Task Manager).
- [ ] **Step 4: Commit** with `feat: desktop melt/shatter/flip/eaten effects`.

---

### Task 10: Rare events, session-memory callbacks, extra events to reach 30+

**Files:**
- Create: `src/CursedBongo/Events/RareEvents.cs`
- Modify:
  - `src/CursedBongo/Events/EventCatalog.cs`
  - `src/CursedBongo/Lines.cs`: pool `Memory` with `{sessions}` / `{minutes}` placeholders, formatted from
    `SessionState`
  - `src/CursedBongo/Takeover.cs`

**Events** (rare = `rare: true`):
- `TheCatLeaves`: walk off-screen, stay hidden 60 s (the cat root is scaled to zero, and the director
  doesn't pick during this time because the event is running), then come back with sunglasses (a black
  TMP "▀▀" over the face, or two black `Panel`s) and say "anyway".
- `WrongCat`: tint all with inverted home colours for 8 s, then say "who are you".
- `MemoryCallback` (`minSessions: 3`): a `Lines.Memory` line, e.g. "day {sessions}. still here.".

**Takeover:** on the first event of a session with `Sessions > 1`, say one memory line ("you came back.").

**The 30+ rule:** add events until `EventCatalog.All.Count >= 30`. Count after Tasks 5–9 is 13 + 2 + 9 + 6 +
5 + 4 = 39. If Task 9 was dropped it is 35, so this holds either way. Add an assertion at startup that logs
`takeover: N events` and warns if below 30.

- [ ] **Step 1: Write the code above.**
- [ ] **Step 2: Build.** Expected: `Build succeeded`.
- [ ] **Step 3: Check it in the game:**
  - Force each rare event.
  - Delete `CursedBongo.state.txt` and restart 3 times: the log shows sessions 1, 2, 3.
  - The second start greets you.
  - The control value at start is about 30% of the last peak.
- [ ] **Step 4: Commit** with `feat: rare events and session memory`.

---

### Task 11: Nuclear show across all monitors

**Files:**
- Modify:
  - `src/CursedBongo/PossessionShow.cs`
  - `src/CursedBongo/CursedRunner.cs` (pass `DesktopLayer`)

**Changes:**
- `Start()` begins the `Desk.Stretch()` coroutine, when available.
- Swarm orbits and DVD-bounces inside `Desk` bounds, clamped to monitors.
- Climax centres on the bounds centre (clamped) and scales so the cat's width is at least `Bounds.Width`.
- Rockets spawn from clones on every monitor.
- `Finish` and `Abort` call `Desk.Unstretch()`.

Single-monitor or `HopOnly` setups get the v1 show unchanged, except the Aftermath hops to a random monitor
first when there are ≥2.

- [ ] **Step 1: Make the changes above.**
- [ ] **Step 2: Build and run the tests.** Expected: the build succeeds and all tests pass.
- [ ] **Step 3: Check it in the game:**
  - F9 on 3 monitors: the swarm and climax span every screen, and the window returns to normal after
    120 s.
  - F9 again mid-show: back to normal at once.
  - `HopOnly`: the show still runs fine.
- [ ] **Step 4: Commit** with `feat: nuclear show spans all monitors`.

---

### Task 12: Docs, version 2.0.0, package

**Files:**
- Modify:
  - `src/CursedBongo/Plugin.cs` (version `"2.0.0"`)
  - `README.md` (what it does now, the new config table, F10 panic, multi-monitor, real tricks, what is
    never touched)
  - `INSTALL.txt` (F10, `RealWorldTricks`, `MultiMonitor`)

- [ ] **Step 1: Update the docs and the version.**
- [ ] **Step 2: Package.** Run `pwsh -File scripts/package.ps1 -Version 2.0.0`. Expected:
  `Built ...\dist\CursedBongo-2.0.0.zip`.
- [ ] **Step 3: Final check by hand:**
  - Install the zip over a clean game folder copy.
  - Run 30 minutes unforced at `ChaosLevel` 3 with `DebugEvent` empty.
  - The log shows tiers 1→2→3 being reached, no exceptions, and no repeats within 8.
  - Quit mid-event and restart: normal.
- [ ] **Step 4: Commit** with `docs: v2.0.0 takeover`.
