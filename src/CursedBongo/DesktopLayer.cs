using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using BongoCat.OSSpecific;
using CursedBongo.Core;
using DG.Tweening;
using UnityEngine;

namespace CursedBongo
{
    public enum MultiMonitorMode { Auto, EventsOnly, HopOnly, Off }

    /// <summary>
    /// Lets the cat leave its monitor: stretches Bongo Cat's own window over every monitor (cut to their exact
    /// shape), or hops it to another monitor. Never writes the game's MAIN_MONITOR preference.
    /// </summary>
    public sealed class DesktopLayer
    {
        private const string MainMonitorKey = "MAIN_MONITOR";

        private IntPtr _hwnd;
        private IntRect _window;
        private (int dx, int dy) _shift;
        private bool _healthFailed;

        public MonitorLayout Layout { get; private set; }
        public bool Stretched { get; private set; }

        /// <summary>
        /// The monitor the cat is on: while stretched, the one under the cat's frame (its resting spot);
        /// otherwise the one the window is on.
        /// </summary>
        public int CurrentMonitor
        {
            get
            {
                var f = GameRefs.Frame;
                return Stretched && f ? MonitorUnder(f.position) : _windowMonitor;
            }
        }

        /// <summary>The monitor the (unstretched) window is on.</summary>
        private int _windowMonitor;

        /// <summary>
        /// True while the cat lives stretched across every monitor between events (MultiMonitor = Auto). The window
        /// only shrinks home when roaming stops (panic, fullscreen, a game menu, quitting).
        /// </summary>
        public bool Roaming { get; private set; }

        /// <summary>Last desktop position of the frame on the home monitor: where it goes back to when roaming stops.</summary>
        private (int x, int y)? _anchor;

        public bool StretchAvailable => !_healthFailed &&
            (Plugin.MultiMonitor.Value == MultiMonitorMode.Auto || Plugin.MultiMonitor.Value == MultiMonitorMode.EventsOnly);

        /// <summary>False once a stretch failed its health check this session (then the cat only hops).</summary>
        public bool StretchHealthy => !_healthFailed;

        /// <summary>The mod has the window on another monitor (for the dev menu).</summary>
        public bool Hopped => _hopped;
        public bool HopAvailable => Plugin.MultiMonitor.Value != MultiMonitorMode.Off && Layout.Monitors.Count >= 2;

        /// <summary>
        /// True while the mod has the window stretched or hopped off its home monitor (the out-of-bounds, position-save
        /// and displaced patches read this). Never true for a window the game itself placed.
        /// </summary>
        public static bool Active { get; private set; }

        /// <summary>The mod hopped the window to another monitor (only then does it ever move it back).</summary>
        private bool _hopped;

        /// <summary>The game is (or just was) switching screens itself: don't stretch, hop or roam until this time.</summary>
        private float _holdUntil;
        public bool Holding => Time.unscaledTime < _holdUntil;
        private const float SwitchHoldSeconds = 4f;

        public static DesktopLayer Instance { get; private set; }

        /// <summary>Stop roaming, unstretch and hop home immediately (used on quit, panic and crashes).</summary>
        public void ReturnHomeNow()
        {
            try { StopRoaming(); Unstretch(); HopHome(); } catch (Exception e) { Plugin.Log.LogError($"desktop: return home failed: {e}"); }
        }

        // ---------------- the game's own screen switch ----------------

        /// <summary>Set while we replay a screen switch we held back: let that one through.</summary>
        private bool _replaying;
        private Action _pendingSwitch;
        private bool _pendingIsSetDisplay;

        /// <summary>
        /// The game is about to move its window (settings dropdown, F8, the first-run screen picker, or a display
        /// change). Returns true to let it run now. While the mod has the window stretched or hopped, the switch is
        /// held back until the window is home and every canvas is re-pinned, then replayed: otherwise the game would
        /// take a stretched window as "the monitor the user wants" and the cat's UI would stay shifted.
        /// </summary>
        public bool BeforeGameSwitch(Action replay, bool isSetDisplay)
        {
            if (_replaying) return true;
            _holdUntil = Time.unscaledTime + SwitchHoldSeconds; // also cancels a Stretch still waiting to place the window
            if (_pendingSwitch != null)
            {
                // Already waiting to switch: the newest choice wins (but a display re-check never replaces a user's pick).
                if (isSetDisplay || !_pendingIsSetDisplay) { _pendingSwitch = replay; _pendingIsSetDisplay = isSetDisplay; }
                return false;
            }
            if (!Active && !Roaming)
            {
                _anchor = null;
                return true;
            }
            if (!_host || !_host.isActiveAndEnabled) { ReturnHomeNow(); return true; }
            Plugin.Log.LogInfo("desktop: the game is switching screens, going home first");
            _pendingSwitch = replay;
            _pendingIsSetDisplay = isSetDisplay;
            _host.StartCoroutine(SwitchAfterHome());
            return false;
        }

        private IEnumerator SwitchAfterHome()
        {
            ReturnHomeNow();
            _anchor = null; // the old home's resting spot means nothing on the new one
            for (int i = 0; i < 120 && _pendingPin != null; i++) yield return null;
            yield return null;
            var replay = _pendingSwitch;
            _pendingSwitch = null;
            _holdUntil = Time.unscaledTime + SwitchHoldSeconds;
            _replaying = true;
            try { replay?.Invoke(); }
            catch (Exception e) { Plugin.Log.LogError($"desktop: replaying the game's screen switch failed: {e}"); }
            finally { _replaying = false; }
            AfterGameSwitch();
        }

        /// <summary>The game placed its window: forget any stale idea of where it is.</summary>
        public void AfterGameSwitch()
        {
            _holdUntil = Time.unscaledTime + SwitchHoldSeconds;
            if (Stretched) return; // only if the game moved a stretched window behind our back; CheckStretchLost handles it
            _hopped = false;
            Refresh();
        }

        /// <summary>After an event: stay stretched while roaming, otherwise go home as before.</summary>
        public void Settle()
        {
            if (Roaming && Stretched) return;
            ReturnHomeNow();
        }

        // ---------------- roaming ----------------

        /// <summary>Stretch over every monitor and stay there. Releases the stretch's render hold once settled.</summary>
        public IEnumerator StartRoaming()
        {
            if (Roaming || Holding) yield break;
            Refresh();
            if (!StretchAvailable || Layout.Monitors.Count < 2 || _hwnd == IntPtr.Zero) yield break;
            Roaming = true;
            Plugin.Log.LogInfo("desktop: roaming");
            yield return Stretch();
            if (!Roaming) yield break; // stopped while stretching
            if (!Stretched) { Roaming = false; Plugin.Log.LogWarning("desktop: roaming failed to stretch"); yield break; }
            // Settled: let the game go back to drawing on demand, a stretched window doesn't need constant frames.
            if (_holdingRender) { _holdingRender = false; BongoCat.OnDemandRenderHelper.Instance?.TryPauseRendering(); }
            TrackAnchor();
        }

        /// <summary>Puts the cat's frame back on the home monitor (if it wandered off), then shrinks the window home.</summary>
        public void StopRoaming(string why = null)
        {
            if (!Roaming) return;
            Roaming = false;
            _generation++; // cancels a Stretch that is still waiting to place the window
            Plugin.Log.LogInfo("desktop: roaming stopped" + (why != null ? $" ({why})" : ""));
            var f = GameRefs.Frame;
            if (f) f.DOKill(); // a wander in flight would keep sliding toward a stretched-space target
            if (Stretched && f && MonitorUnder(f.position) != Home)
            {
                if (_anchor.HasValue) f.position = ToUnity(_anchor.Value.x, _anchor.Value.y);
                else f.position = MonitorCenterUnity(Home);
            }
            Unstretch();
        }

        /// <summary>
        /// The game (or Windows) moved the window behind our back, e.g. after a monitor was plugged in: the stretch is
        /// gone. Forget it without re-pinning anything (the game has already laid itself out for its new window).
        /// </summary>
        public bool CheckStretchLost()
        {
            if (!Stretched || _hwnd == IntPtr.Zero) return false;
            var now = Native.WindowRect(_hwnd);
            if (now.Equals(_window)) return false;
            Plugin.Log.LogWarning($"desktop: window moved to {now} while stretched over {_window}; stretch lost");
            _generation++;
            _pendingPin = null;
            Stretched = false;
            Roaming = false;
            _anchor = null;
            if (_holdingRender) { _holdingRender = false; BongoCat.OnDemandRenderHelper.Instance?.TryPauseRendering(); }
            Refresh();
            return true;
        }

        /// <summary>Remembers where the frame sits while it is on the home monitor (called about once a second).</summary>
        public void TrackAnchor()
        {
            var f = GameRefs.Frame;
            if (Stretched && f && MonitorUnder(f.position) == Home) _anchor = ToDesktop(f.position);
        }

        /// <summary>
        /// While roaming: an event or the stalker left the cat somewhere else on the desktop. Move its resting spot
        /// there (kept on a monitor), so the clean-up that follows doesn't snap it back across the screens.
        /// Returns true if the spot moved.
        /// </summary>
        public bool AdoptCatSpot(Transform root, Vector3 homeLocal)
        {
            var f = GameRefs.Frame;
            if (!Roaming || !Stretched || Holding || !f || !root || !root.parent) return false;
            if (root.localScale.sqrMagnitude < 0.01f) return false; // vanished (Teleport): reappearing at home is fine
            var delta = root.position - root.parent.TransformPoint(homeLocal);
            if (delta.sqrMagnitude < 4f) return false;
            f.DOKill();
            f.position = new Vector3(f.position.x + delta.x, f.position.y + delta.y, f.position.z);
            KeepOnCurrentMonitor(f, 150f);
            TrackAnchor();
            return true;
        }

        /// <summary>Moves the cat's resting spot (the game's drag frame) to a point in Unity coordinates.</summary>
        public void MoveFrameTo(Vector3 unityPos)
        {
            var f = GameRefs.Frame;
            if (f) f.position = new Vector3(unityPos.x, unityPos.y, f.position.z);
        }

        /// <summary>The monitor containing a Unity point, else the nearest one.</summary>
        public int MonitorUnder(Vector3 unityPos)
        {
            var (x, y) = ToDesktop(unityPos);
            int i = Layout.IndexAt(x, y);
            if (i >= 0) return i;
            var (cx, cy) = Layout.Clamp(x, y);
            i = Layout.IndexAt(cx, cy);
            return i >= 0 ? i : Home;
        }

        private readonly MonoBehaviour _host;

        public DesktopLayer(MonoBehaviour host)
        {
            _host = host;
            Instance = this;
            Refresh();
            var chain = new List<string>();
            for (var t = BongoCat.Cat.Instance ? BongoCat.Cat.Instance.transform : null; t; t = t.parent)
                chain.Add(t.name + (t.GetComponent<Canvas>() ? $"[canvas {t.GetComponent<Canvas>().renderMode}]" : ""));
            Plugin.Log.LogInfo("desktop: cat hierarchy " + string.Join(" < ", chain));
            Plugin.Log.LogInfo($"desktop: {Layout.Monitors.Count} monitors, bounds {Layout.Bounds} ({string.Join(" | ", Layout.Monitors)})");
        }

        /// <summary>The monitor the user picked in the game's settings (the game's default is the primary monitor).</summary>
        private int Home
        {
            get
            {
                int fallback = 0;
                for (int i = 0; i < Layout.Monitors.Count; i++)
                    if (Layout.Monitors[i].Left == 0 && Layout.Monitors[i].Top == 0) { fallback = i; break; }
                return Mathf.Clamp(PlayerPrefs.GetInt(MainMonitorKey, fallback), 0, Layout.Monitors.Count - 1);
            }
        }

        /// <summary>Re-reads monitors and the window (monitors can be plugged in, F8 can move the window).</summary>
        public void Refresh()
        {
            var mons = Native.Monitors();
            if (mons.Count == 0) mons.Add(new IntRect(0, 0, Screen.width, Screen.height));
            Layout = new MonitorLayout(mons);
            _hwnd = Win32.MainWindow();
            if (!Stretched)
            {
                _window = Native.WindowRect(_hwnd);
                int cx = (_window.Left + _window.Right) / 2, cy = (_window.Top + _window.Bottom) / 2;
                int i = Layout.IndexAt(cx, cy);
                _windowMonitor = i >= 0 ? i : Home;
                if (_windowMonitor == Home) _hopped = false;
            }
            UpdateActive();
        }

        // ---------------- stretch ----------------

        public IEnumerator Stretch()
        {
            if (Stretched || !StretchAvailable || Holding || _hwnd == IntPtr.Zero) yield break;
            int gen = ++_generation;
            // If a shrink was just done (F9 cutting a stretched event short), let Unity catch up with it first:
            // stretching while that resize is still pending leaves the backbuffer at the old, small size.
            var cur = Native.WindowRect(_hwnd);
            for (int i = 0; i < 60 && (Math.Abs(Screen.width - cur.Width) > 2 || Math.Abs(Screen.height - cur.Height) > 2); i++) yield return null;
            if (Stretched || gen != _generation) yield break;
            if (_pendingPin != null)
            {
                // Our ++_generation cancelled that shrink's re-pin; do it here, after the canvas re-layout.
                yield return null;
                if (Stretched || gen != _generation) yield break;
                var (ps, px, py) = _pendingPin.Value;
                Pin(ps, px, py);
                _pendingPin = null;
            }
            if (Holding) yield break; // the game started switching screens while we waited
            var before = Native.WindowRect(_hwnd);
            var snap = Snapshot();
            if (Layout.Monitors.Count > 1)
            {
                Native.Place(_hwnd, Layout.Bounds);
                Native.SetRegion(_hwnd, Layout.Monitors, Layout.Bounds);
            }
            _window = Native.WindowRect(_hwnd);
            _shift = MonitorLayout.StretchShift(before, _window);
            Stretched = true;
            UpdateActive();
            if (!_holdingRender) { _holdingRender = true; BongoCat.OnDemandRenderHelper.Instance?.ResumeRendering(); }

            // Canvases re-layout their anchored children when the window resizes; wait for that, then put
            // everything back where it was on the desktop.
            yield return PinAfterResize(snap, _shift.dx, _shift.dy, _window);

            if (!Stretched || gen != _generation) yield break; // unstretched while we waited
            if (!(RectOk() && SizeOk()) && Layout.Monitors.Count > 1)
            {
                // A shrink right before this stretch (F9 cutting an event short) can leave Unity's backbuffer a
                // resize behind. Place the window once more and re-pin (pinning is idempotent) before giving up.
                Plugin.Log.LogInfo($"desktop: stretch not settled (backbuffer {Screen.width}x{Screen.height}), retrying");
                var b = Layout.Bounds;
                Native.Place(_hwnd, new IntRect(b.Left, b.Top, b.Right - 1, b.Bottom)); // same size = no resize message
                Native.Place(_hwnd, b);
                Native.SetRegion(_hwnd, Layout.Monitors, b);
                _window = Native.WindowRect(_hwnd);
                yield return PinAfterResize(snap, _shift.dx, _shift.dy, _window);
                if (!Stretched || gen != _generation) yield break;
            }
            if (RectOk() && SizeOk())
            {
                if (!_loggedOk) { Plugin.Log.LogInfo($"desktop: stretch ok ({Screen.width}x{Screen.height})"); _loggedOk = true; }
                yield break;
            }
            Plugin.Log.LogWarning($"desktop: stretch FAILED (window {_window}, wanted {Layout.Bounds}, backbuffer {Screen.width}x{Screen.height}), hop only");
            Unstretch();
            _healthFailed = true;
        }

        private bool RectOk() => Layout.Monitors.Count == 1 || _window.Equals(Layout.Bounds);
        private bool SizeOk() => Math.Abs(Screen.width - _window.Width) <= 2 && Math.Abs(Screen.height - _window.Height) <= 2;

        private bool _loggedOk;
        private bool _holdingRender;

        public void Unstretch()
        {
            if (!Stretched) return;
            _generation++;
            var snap = Snapshot();
            Stretched = false;
            if (_holdingRender) { _holdingRender = false; BongoCat.OnDemandRenderHelper.Instance?.TryPauseRendering(); }
            MoveTo(Home);
            // Set right away (correct for the game's quit-time position save), and again after the re-layout.
            Pin(snap, -_shift.dx, -_shift.dy);
            _pendingPin = (snap, -_shift.dx, -_shift.dy);
            if (_host && _host.isActiveAndEnabled) _host.StartCoroutine(PinAfterResize(snap, -_shift.dx, -_shift.dy, _window));
        }

        // ---------------- hop ----------------

        public bool HopTo(int monitor)
        {
            if (Stretched || Holding || !HopAvailable || monitor < 0 || monitor >= Layout.Monitors.Count || monitor == _windowMonitor) return false;
            MoveTo(monitor);
            _hopped = monitor != Home;
            UpdateActive();
            return true;
        }

        /// <summary>Brings a window the mod hopped away back home. Never moves a window the game placed itself.</summary>
        public void HopHome()
        {
            if (!Stretched && _hopped) MoveTo(Home);
            _hopped = false;
            UpdateActive();
        }

        private void MoveTo(int monitor)
        {
            if (_hwnd != IntPtr.Zero && monitor >= 0 && monitor < Layout.Monitors.Count) Native.PlaceOnMonitor(_hwnd, Layout.Monitors[monitor]);
            else TransparentWindow.OSInstance?.MoveWindowToMonitor(monitor);
            _windowMonitor = monitor;
            _window = Native.WindowRect(_hwnd);
            if (monitor == Home) { _hopped = false; GameWindowSync.MarkPlaced(); }
            UpdateActive();
        }

        private void UpdateActive() => Active = Stretched || _hopped;

        // ---------------- coordinates ----------------

        public IntRect Window => _window;

        public Vector3 ToUnity(int x, int y)
        {
            var (ux, uy) = MonitorLayout.DesktopToWindow(x, y, _window);
            return new Vector3(ux, uy, 0f);
        }

        public (int x, int y) ToDesktop(Vector3 p)
        {
            var (dx, dy) = MonitorLayout.WindowToDesktop(p.x, p.y, _window);
            return ((int)dx, (int)dy);
        }

        /// <summary>Monitors the window currently covers: all of them when stretched, else the current one.</summary>
        public MonitorLayout Covered => Stretched ? Layout : new MonitorLayout(new[] { Layout.Monitors[Mathf.Clamp(_windowMonitor, 0, Layout.Monitors.Count - 1)] });

        public Vector3 RandomPoint(int margin)
        {
            var (x, y) = Covered.RandomPoint(_rng, margin);
            return ToUnity(x, y);
        }

        public Vector3 Clamp(Vector3 unityPos)
        {
            var (x, y) = ToDesktop(unityPos);
            var (cx, cy) = Covered.Clamp(x, y);
            return ToUnity(cx, cy);
        }

        /// <summary>A monitor's rect in Unity coordinates (origin bottom-left of the window).</summary>
        public Rect MonitorRectUnity(int i)
        {
            var m = Layout.Monitors[i];
            return new Rect(m.Left - _window.Left, _window.Bottom - m.Bottom, m.Width, m.Height);
        }

        public Vector3 MonitorCenterUnity(int i) => MonitorRectUnity(i).center;

        /// <summary>Moves t (if needed) so it sits at least margin px inside the monitor the window is on.</summary>
        public void KeepOnCurrentMonitor(Transform t, float margin)
        {
            if (!t) return;
            var r = MonitorRectUnity(Mathf.Clamp(CurrentMonitor, 0, Layout.Monitors.Count - 1));
            float mx = Mathf.Min(margin, r.width / 2f), my = Mathf.Min(margin, r.height / 2f);
            var p = t.position;
            t.position = new Vector3(Mathf.Clamp(p.x, r.xMin + mx, r.xMax - mx), Mathf.Clamp(p.y, r.yMin + my, r.yMax - my), p.z);
        }

        private readonly System.Random _rng = new System.Random();

        /// <summary>World positions of every direct child of every screen-space root canvas.</summary>
        private static List<(Transform t, Vector3 pos)> Snapshot()
        {
            var list = new List<(Transform, Vector3)>();
            foreach (var c in UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None).Where(c => c.isRootCanvas && c.renderMode == RenderMode.ScreenSpaceOverlay))
                foreach (Transform child in c.transform) list.Add((child, child.position));
            return list;
        }

        /// <summary>Window-relative canvases: re-place children so nothing moves on the physical desktop.</summary>
        private static void Pin(List<(Transform t, Vector3 pos)> snap, int dx, int dy)
        {
            var delta = new Vector3(dx, dy, 0f);
            foreach (var (t, pos) in snap) if (t) t.position = pos + delta;
        }

        /// <summary>
        /// Re-pins after the canvas re-layout, unless the window changed again in the meantime (a newer Stretch or
        /// Unstretch bumps the generation): a stale pin would displace everything by the old shift.
        /// </summary>
        private IEnumerator PinAfterResize(List<(Transform t, Vector3 pos)> snap, int dx, int dy, IntRect window)
        {
            int gen = _generation;
            // At least 2 frames first: right after a quick shrink+stretch Screen.width can still show the *old*
            // stretched size and look "done" before Unity has even processed the shrink. Then up to ~1 s.
            yield return null;
            yield return null;
            for (int i = 0; i < 60 && (Math.Abs(Screen.width - window.Width) > 2 || Math.Abs(Screen.height - window.Height) > 2); i++) yield return null;
            yield return null; // one more frame for the canvas re-layout
            if (gen != _generation) yield break;
            Pin(snap, dx, dy);
            _pendingPin = null;
        }

        private int _generation;
        private (List<(Transform t, Vector3 pos)> snap, int dx, int dy)? _pendingPin;
    }
}
