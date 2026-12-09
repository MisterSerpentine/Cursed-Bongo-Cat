# Roaming cat (always stretched): design

Status: approved by the user (option B). Built before v3 wave 1, released together with v3.

## Why

The bug report was: "it shows up on all monitors for a little while, then returns to the main monitor
only." Nothing is failing; the log shows `stretch ok` every time. The problem is the design:
- every multi-monitor event stretches the window and then `EventContext.CleanUp` →
  `DesktopLayer.ReturnHomeNow()` unstretches it and hops it home;
- so between events the cat always lives on the home monitor;
- the README promises it "roams all your monitors".

The user chose to make the cat live across all monitors all the time.

## Goals

- **Stay stretched.** While roaming, the game window stays stretched over every monitor (cut to their
  shapes) and doesn't shrink back after events.
- **The cat's resting spot can be on any monitor.**
  - The cat wanders its resting spot to a random point on a random monitor now and then, every 1 to 4
    minutes while idle, as a 2 to 4 s glide.
  - The user can drag the cat anywhere, including onto other monitors.
  - Hopscotch and the F9 Aftermath ("wakes up on the wrong monitor") move the resting spot too, so the cat
    stays where it lands.
- **After an event, the cat returns to its resting spot, not to the home monitor.**
- **Going home.** The window unstretches and the cat goes home only in these cases:
  - F10 panic: for the whole 10-minute pause;
  - a fullscreen app in front: until it's gone;
  - quitting the game;
  - a crash;
  - while one of the game's own menus or panels is open;
  - the chaos level 0, `Takeover` off, or `MultiMonitor` not `Auto`;
  - a single monitor.
- **Setting.** `MultiMonitor = Auto` now means roaming. This is the default, and it is what existing
  configs already say. A new `EventsOnly` value keeps the old behaviour (stretch only during events).
  `HopOnly` and `Off` are unchanged.

## Anti-goals

- **A broken game position.** The game saves the cat's position relative to its window. When it quits
  while the cat is on another monitor, the cat must come back on the home monitor at the next start, and
  never be stuck off-screen.
- **Game menus in the wrong place.** The game anchors its menus to the window. While stretched, a menu
  centred on the 4920×2286 bounding box could land on the wrong monitor or in a cut-out dead zone (here:
  the centre is on the middle-left monitor). So the window must be home whenever a game menu is open.
- **A constant GPU cost.** `Stretch()` holds the game's on-demand rendering for as long as it's
  stretched. Roaming must release that hold once the stretch has settled, and keep the game's normal
  on-demand rendering. Events and wandering hold rendering only while they animate.
- **Clicks lost on the desktop.** Clicks already pass through everywhere except the cat during events.
  This must stay true for hours, not just 150 s.

## How it works

- **The resting spot is the cat's frame.** Today the stretch pins every direct child of the
  screen-space root canvases, so things don't move on the physical desktop. The cat chain is
  `Cat < CatVisuals < DraggableFrame < MainCat < MainCanvas`.
  - `CatStateGuard.Restore` resets only the cat's *local* transform, relative to its parent chain.
  - So moving the pinned frame (the `MainCat` child of `MainCanvas`, which is what the game's `Draggable`
    drags) moves the resting spot, and every event's cleanup naturally returns the cat to it. *(The
    builder confirms which transform the game's drag moves, and uses that one.)*
- **`DesktopLayer` gets a roaming state.**
  - `Roaming` is on when all roaming conditions hold.
  - When roaming switches on, it stretches and records the frame's **anchor**: its desktop position on
    the home monitor at that moment.
  - When roaming switches off for any reason:
    1. if the frame is not on the home monitor, put it back at the anchor;
    2. then unstretch, as today.
  - `ReturnHomeNow()` (quit, crash, panic) always does this full going-home sequence.
  - `EventContext.CleanUp` calls a new `Settle()` instead of `ReturnHomeNow()`. `Settle` keeps the window
    stretched while roaming, and goes home otherwise, as today.
- **Which monitor the cat is on.** `CurrentMonitor`, `KeepOnCurrentMonitor`, `OtherMonitor(s)` and
  Hopscotch use the monitor **under the cat's frame** while stretched, instead of the window's monitor.
  - Hopscotch moves the frame to a point on another monitor while roaming. It hops the window when not
    roaming, as today.
  - F9 Aftermath likewise moves the frame while roaming.
- **The roaming controller.** It is ticked by the runner once a second.
  - It decides whether roaming should be on. The conditions are listed in Goals; the menu-open signal is
    the game's own UI views being active, and the builder finds the signal.
  - It refreshes the monitors. If the layout or the window rect changed (a monitor was plugged in, or the
    game moved its own window), it re-stretches.
  - It runs the idle wander. Wandering waits while an event, the F9 show or stalking runs.
- **Never saving a stretched position.** `OutOfBoundsPatch` and `RecordPositionPatch` already key off
  `DesktopLayer.Active`, which is true while stretched, so the game neither pulls the cat back nor saves
  a stretched position. `QuitPatch` → `ReturnHomeNow()` runs before the game's quit save.

## Testing

- **Unit tests (Core).** The roaming decision is a pure function of the conditions, and picking a wander
  target is a point inside a random monitor, never in a dead zone.
- **Manual, on the user's 3-monitor setup:**
  - The cat stays stretched across all three after events.
  - It wanders between monitors.
  - Dragging it to the portrait monitor works.
  - Opening the game's settings brings everything home, and closing them resumes roaming.
  - F10 brings it home for 10 minutes.
  - Quitting with the cat on another monitor brings it back on the home monitor at the next start.
  - GPU use in Task Manager while idle is about the same as before.
