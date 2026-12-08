# Cursed Bongo Cat 2.0 — "The Cat Takes Over" — design

## Intent

Version 1 makes the cat react to *you*: your keypresses, your F9. Version 2 turns that around. The cat
decides for itself when to act, breaks out of its monitor, roams across every screen, and messes with your
mouse and windows. You no longer control Bongo Cat; it is starting to control you.

It is for the author and their friends, who all have different monitor setups. It has to stay surprising
over hours and days of normal use, not just the first evening.

## Goals

- The cat escapes its monitor: it moves freely across **all monitors** and also **hops** between them.
- It works on **any monitor setup**: 1 to N monitors, any sizes, any arrangement (side by side, stacked,
  offset), mixed display scaling. One monitor still gets every event, just on that one screen.
- **The cat triggers events itself.** F9 stays as a "release it now" button.
- **Many different chaos events** (30+), with no back-to-back repeats.
- **It keeps escalating and stays fresh**: small creepy stuff first, real takeovers later, rare events that
  only show up once in a while, and memory across sessions.
- It looks and feels **as crazy as possible**.

## Anti-goals (a failure even if it "works")

- **Anything that actually harms a computer or loses work.** No closing, minimizing or maximizing real
  windows, no typing or clicking into other apps, no files outside `%TEMP%\CursedBongo`, no registry, no
  wallpaper, no system cursor or system setting changes, nothing that persists if the game crashes.
- Getting in the way of a **fullscreen game** or someone's screen share in a way they can't stop.
- The same handful of tricks over and over.
- Breaking the game itself: the menus, the saved cat position and the chosen monitor must be exactly as
  before once an event ends.
- Screen captures (used for visual effects) leaving the machine or being saved anywhere.

## Constraints (from the game, checked in the decompiled code)

- The whole game is **one borderless, transparent, always-on-top window** (`WinTransparentWindow`) sized to
  one monitor with `SetWindowPos`. `MoveWindowToMonitor(i)` picks a monitor from `EnumDisplayMonitors`, and
  `SetNonOccludingWindowRegion` sets a polygon window region. `MainScreenSetting` (F8) calls it and saves the
  index to PlayerPrefs `MAIN_MONITOR`.
- There's **no `CanvasScaler`**: UI pixels are screen pixels, so a bigger window doesn't rescale the cat.
  Positions are window-relative, measured from the bottom-left corner. When the window's origin moves,
  everything jumps on the physical desktop unless it is shifted to compensate.
- `Draggable.KeepInBounds` calls `OutOfBoundsFix()` **every second** and clamps the cat back inside
  `ScreenHelper` bounds, which come from `Screen.mainWindowDisplayInfo`. This must be suppressed during
  events, or the cat gets yanked back.
- Clickthrough is managed by `TransparentWindow` (clickthrough unless the mouse is over the cat), so a big
  window doesn't block clicks on other apps.
- Rendering is on demand (`OnDemandRenderHelper`). Events must `ResumeRendering` and `TryPauseRendering`
  after.
- The engine is stripped (see the v1 README): missing Unity APIs are compile errors. Every API a feature
  needs must be checked against the game's DLLs.
- v1 rules still apply: never call Pets, Shop or inventory directly. Network only through `PartyShare`
  (SendSpeech/SendPat, only in private/friends-only lobbies).

## Approaches

1. **Stretch the game's own window over all monitors during an event (chosen).** Resize the window to the
   bounding box of all monitors, set its window region to the union of the monitor rectangles (so the dead
   corners between monitors of different sizes are not covered), and shrink it back to the game's monitor
   afterwards. The real animated cat, with its skins and hats, moves anywhere.
2. **Hop between monitors (chosen, on top of 1).** Move the one-monitor window to another monitor with the
   game's own `MoveWindowToMonitor`, so the cat leaves one screen and bursts in on another. Hopping is its own
   kind of event, and it is also the **automatic fallback** when stretching fails on a setup.
3. *Rejected:* separate native overlay windows per monitor. Unity can't open extra transparent desktop
   windows, so the cat would have to be redrawn outside the game, losing the real cat.
4. *Rejected:* always stretched. Doubles or triples GPU work all the time, and the game's own menus and
   saved positions assume one monitor.

The user picked 1 + 2.

## The design

### 1. Desktop layer (multi-monitor)

- **MonitorLayout** (Unity-free, in Core, unit tested): takes the list of monitor rectangles in desktop
  pixels and gives
  - the bounding box
  - the union region rectangles
  - "is this desktop point on a monitor?"
  - "clamp to the nearest monitor"
  - a random point on a random monitor
  - "which monitor is next in direction X" (for hops and escapes)
  - conversion between **desktop coordinates** (top-left origin, y down) and **window coordinates**
    (bottom-left origin, y up) for any window rectangle.
- **Stretch**:
  1. Remember the current window rect.
  2. `SetWindowPos` to the bounding box (keep topmost, `SWP_NOACTIVATE`).
  3. `SetWindowRgn` with the union of the monitor rects (`CreateRectRgn` + `CombineRgn`).
  4. Shift every tracked object by the change in origin, so nothing visibly jumps.

  **Unstretch** reverses this and restores the game's own monitor via `MoveWindowToMonitor(saved index)`.
  That never writes PlayerPrefs, because we call the OS instance, not `MainScreenSetting`.
- **Health check**: after stretching, within a few frames, check that `GetWindowRect` matches and that
  `Screen.width/height` follow. If not, unstretch and mark stretching unavailable for this session: events
  then use hopping or a single screen. Log it.
- **OutOfBoundsFix suppression**: a Harmony prefix on `Draggable.OutOfBoundsFix` returns `false` (no fix)
  while a takeover is active.
- **Safety net**: unstretch and restore on event end, on F9/panic, on exception (the existing "go dormant"
  path), and in `OnApplicationQuit`. A restart always starts normal.
- **DPI**: verify that the game process is per-monitor DPI aware, so `EnumDisplayMonitors` and
  `SetWindowPos` use the same physical pixels. If it isn't, use `GetDpiForMonitor` to convert. Check this on
  the author's mixed-scaling laptop.

### 2. The Director (the cat's brain)

Replaces the fixed "mutation every 10–30 s" timer as the thing that decides **what happens next**. The
v1 per-keypress reactions (squish, rage) stay as they are.

- **Control meter** (0–100), "how much control the cat has". It rises with session time, events run, and
  typing rage, and is scaled by `ChaosLevel`. Tiers unlock at thresholds (my call, tunable):
  - 0+ Tier 1 **Twitchy**
  - 30+ Tier 2 **Bold**
  - 65+ Tier 3 **Takeover**

  At `ChaosLevel` 3 a session should reach Tier 2 in about 10 minutes and Tier 3 in about 25.
- **Memory across sessions** (a small JSON in `BepInEx\config\CursedBongo.state.json`):
  - total sessions and time spent
  - last session's peak control. The next session starts at 30% of it.
  - which events have ever been seen

  The cat references this ("you came back.", "day 4. still here."). Some events only unlock after N
  sessions, so the mod changes over days.
- **Picking**: a weighted random choice among unlocked events. Rules:
  - none of the last 8 events
  - a per-event cooldown
  - skip events whose needs aren't met (≥2 monitors, stretching available, real tricks allowed)
  - **rare events** have weight ≈1%

  The gap between events is 20–90 s, divided by intensity, and shrinks as control rises.
- **The cat acts on its own**: the director runs whether you type or not. Idle time is a trigger too:
  stalking, plus "it got bored" events.
- **F9** = jump control to 100 and run the nuclear show, which is upgraded to span all monitors.
- **Pauses**, during which the director does nothing beyond v1 keypress reactions:
  - a fullscreen app is in the foreground. That means a foreground window covers its whole monitor and
    isn't the desktop, the shell, or Bongo Cat's own window, which is itself monitor-sized
    (compare process ids).
  - the panic cooldown is running
  - `ChaosLevel` is 0

### 3. Event library

Every event is a self-contained coroutine with metadata: `tier`, `weight`, `cooldown`, `needsMultiMonitor`,
`needsStretch`, `usesRealTricks`, `rare`, `minSessions`. It must always clean up (restore the cat, windows
and cursor) through the safety net, even if interrupted. Lines go through `PartyShare.Say`, so friends see
them.

The starting list is below. The builder may add more in the same spirit, and **must** reach at least 30.

**Tier 1 — Twitchy** (one screen, creepy and small)
- the 13 v1 mutations (long, pancake, fat, tiny, upside down, rainbow, teleport, clone burst, fart, drum
  solo, spin, vibrate, flicker)
- **Stare**: it slowly turns to follow your cursor for 10 s, dead silent, then "..."
- **Mimic**: it replays your last ~20 keypresses as taps, two seconds late
- **Fake cursor**: a second (drawn) cursor appears next to yours and copies you badly, then wanders off
- **Peek**: it slides off its screen edge and peeks back in from the same edge, twice
- **Whisper**: tiny-text lines, three in a row ("psst", "behind you", "jk")

**Tier 2 — Bold** (multi-monitor and harmless real tricks)
- **Escape**: it runs off its monitor edge, across every other screen, and back. Stretch.
- **Hopscotch**: it hops monitor to monitor three to five times, taunting at each. Hop.
- **Peekaboo**: it hides at the edge of another monitor and ducks away when your cursor gets close. Stretch.
- **Clone on every monitor**: one clone per screen, all staring at your cursor at once. Stretch.
- **Conga line**: a train of clones snakes across all screens. Stretch.
- **Gravity**: it drops to the bottom of the screen and bounces along the taskbars across monitors.
  Stretch.
- **Cat rain**: clones rain down every monitor and pop. Stretch.
- **Cursor kidnap** (real): it grabs your real mouse cursor and drags it in a loop, or towards itself, for up
  to 3 s. Never while a mouse button is held. Moving the mouse hard breaks free ("fine, keep it").
- **Window bully** (real): it walks up to the foreground window and shoves or shakes it, then puts it back
  exactly. Skips maximized, minimized, fullscreen, shell and its own window.
- **Fake error popup** (drawn): "BongoCat.exe has stopped your computer". The OK button runs away from the
  cursor.
- **Fake progress bar** (drawn): "uploading browser history to mom… 87%" and similar rotating jokes.

**Tier 3 — Takeover** (big, across all monitors)
- **Fake BSOD** (drawn, all monitors, 6 s): "Your PC ran into a cat". The QR code is a cat. Then "jk".
- **Ransom note** (drawn): "your pets have been encrypted. send 1000 pats". A pay button
  self-taps the cat.
- **Notepad letter** (real): it writes a letter to `%TEMP%\CursedBongo\dear_human.txt` and opens it in
  Notepad. Nothing is ever typed. At most once per 30 min.
- **Giant**: the cat grows to span all monitors, its eyes following the cursor: "you work for me now".
- **Cursor possession** (real): longer kidnap, up to 5 s, where the cursor draws a circle or a heart.
  Same safety rules.
- **Window conga** (real): the foreground window and up to two others shuffle a bit and dance, then all
  return exactly.
- **Desktop effects** (screen capture, local only, never saved or sent): the overlay shows a snapshot
  of the desktop that **melts**, **shatters**, **flips upside down** or gets **eaten** by the cat, then
  vanishes. *Feasibility depends on the stripped engine*: a GDI `BitBlt` into a byte array, then a texture
  upload (`Texture2D.LoadRawTextureData` or `SetPixels32`). Check both exist. If they don't, drop these.

**Rare** (≈1%, any tier unlocked)
- **The cat leaves**: it walks off the screen. Nothing for 60 s. It comes back wearing sunglasses: "anyway"
- **Wrong cat**: it flips its own skin colours to inverted for one event: "who are you"
- **Session-memory callbacks**: "this is the 10th time I've done this. you never learn."

### 4. Real-world tricks: guardrails

All of this lives in one `RealTricks` class, so it is easy to audit:
- `SetCursorPos` only, at most 5 s, never while a mouse button is down (`GetAsyncKeyState` on the mouse
  buttons), and never in fullscreen.
- Window moves: `GetWindowRect` first, `SetWindowPos` with `SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE`, and
  exact restore at the end. Restore also runs in the safety net. Skip windows that are maximized,
  minimized, fullscreen, belong to the shell (`Progman`, `WorkerW`, `Shell_TrayWnd`), are our own, or won't
  move (elevated apps fail silently, and that's fine).
- Notepad: `Process.Start("notepad.exe", path)` on a file we wrote in `%TEMP%\CursedBongo`. Never
  `SendInput` or keystrokes.
- Screen captures stay in memory and are discarded after the effect.
- Config `RealWorldTricks` (default true) turns all of these off; the drawn fakes keep working.

### 5. Panic key

`PanicKey` (default **F10**) instantly:
- ends the current event
- restores the window, cursor and any moved windows
- puts the cat home
- pauses the director for 10 minutes

The cat sulks: "fine." F9 still works during the pause.

### 6. Config additions

| Key | Default | |
|---|---|---|
| `Takeover` | `true` | the director and the events (off = v1 behaviour) |
| `MultiMonitor` | `Auto` | `Auto` (stretch, fall back to hop) / `HopOnly` / `Off` |
| `RealWorldTricks` | `true` | cursor, windows, Notepad |
| `PanicKey` | `F10` | |
| `DebugEvent` | empty | event name: the next pick is forced to it (for testing) |

## Testing

- **Core unit tests** (xUnit, like v1):
  - MonitorLayout: bounding box, union, point-on-monitor, clamp, next monitor in a direction, desktop ↔
    window conversion, with layouts for 1 monitor, 2 side by side, the author's 3 (offset and mixed size),
    stacked, and a negative-coordinate left monitor
  - Director: tier unlocks, no repeat in the last 8, cooldowns, needs filtering, rare weight, pause rules
  - control meter maths, session-memory load/save, tolerating a missing or corrupt file
- **By hand in the game**: each event forced with `DebugEvent` on the author's 3-monitor setup and with
  `MultiMonitor=HopOnly`; F10 mid-event; quitting mid-stretch (the window must come back normal on the next
  start); a fullscreen app in the foreground (the director must pause).
- A friend's setup is the real multi-setup test. Ask for `BepInEx\LogOutput.log`, which must log the
  monitor layout, whether stretching worked, and each event.

## Left to the builder

- exact tier thresholds, weights, cooldowns and timings (tune by feel)
- how the drawn fakes (popups, BSOD, progress bar, fake cursor) are built from the game's UI / TMP pieces
- the extra events to reach 30+, the line pools for the new events, and the session-memory lines
- whether the nuclear show reuses the new desktop layer fully or just goes stretched

## Later (not in 2.0)

- sounds (synthesized or bundled)
- events that react to specific apps beyond the existing roasts
