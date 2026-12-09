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
        public bool HopAvailable => Plugin.MultiMonitor.Value != MultiMonitorMode.Off && Layout.Monitors.Count >= 2;

        /// <summary>True while the window is stretched or away from its home monitor (the out-of-bounds patch reads this).</summary>
        public static bool Active { get; private set; }

        public static DesktopLayer Instance { get; private set; }

        /// <summary>Stop roaming, unstretch and hop home immediately (used on quit, panic and crashes).</summary>
        public void ReturnHomeNow()
        {
            try { StopRoaming(); Unstretch(); HopHome(); } catch (Exception e) { Plugin.Log.LogError($"desktop: return home failed: {e}"); }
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
            if (Roaming) yield break;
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
        public void StopRoaming()
        {
            if (!Roaming) return;
            Roaming = false;
            _generation++; // cancels a Stretch that is still waiting to place the window
            Plugin.Log.LogInfo("desktop: roaming stopped");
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

        private int Home => Mathf.Clamp(PlayerPrefs.GetInt(MainMonitorKey, 0), 0, Layout.Monitors.Count - 1);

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
            }
            UpdateActive();
        }

        // ---------------- stretch ----------------

        public IEnumerator Stretch()
        {
            if (Stretched || !StretchAvailable || _hwnd == IntPtr.Zero) yield break;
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
            if (Stretched || !HopAvailable || monitor < 0 || monitor >= Layout.Monitors.Count || monitor == _windowMonitor) return false;
            MoveTo(monitor);
            return true;
        }

        public void HopHome()
        {
            if (!Stretched && _windowMonitor != Home) MoveTo(Home);
        }

        private void MoveTo(int monitor)
        {
            if (_hwnd != IntPtr.Zero && monitor >= 0 && monitor < Layout.Monitors.Count) Native.PlaceOnMonitor(_hwnd, Layout.Monitors[monitor]);
            else TransparentWindow.OSInstance?.MoveWindowToMonitor(monitor);
            _windowMonitor = monitor;
            _window = Native.WindowRect(_hwnd);
            UpdateActive();
        }

        private void UpdateActive() => Active = Stretched || _windowMonitor != Home;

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
