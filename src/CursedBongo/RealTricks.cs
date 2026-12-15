using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CursedBongo.Core;
using UnityEngine;

namespace CursedBongo
{
    /// <summary>
    /// Everything that touches the real desktop, in one auditable place. All of it is harmless and undone:
    /// the cursor is only moved (never clicked), windows are only nudged at most 200 px and put back exactly
    /// (unless the user maximised/minimised them meanwhile), and the only file written here is a letter in
    /// %TEMP%\CursedBongo. Nothing runs while a fullscreen app is up, while a mouse button is held, or when
    /// RealWorldTricks is off.
    /// </summary>
    public sealed class RealTricks
    {
        private const float LetterCooldown = 1800f;
        private static readonly string[] ShellClasses = { "Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd" };

        private readonly DesktopLayer _desk;
        private readonly uint _ownPid = (uint)System.Diagnostics.Process.GetCurrentProcess().Id;
        private readonly Dictionary<IntPtr, IntRect> _moved = new Dictionary<IntPtr, IntRect>();
        private float _lastLetter = -LetterCooldown;

        public RealTricks(DesktopLayer desk) { _desk = desk; }

        private static bool Enabled => Plugin.RealWorldTricks.Value;

        public bool IsForegroundFullscreen()
        {
            try
            {
                var fg = Native.Foreground();
                if (fg == IntPtr.Zero || Native.Pid(fg) == _ownPid) return false;
                if (ShellClasses.Contains(Native.ClassName(fg))) return false;
                // A maximized window covers a monitor that has no taskbar too; it isn't a fullscreen app.
                if (Native.IsZoomed(fg)) return false;
                return CoversItsMonitor(Native.WindowRect(fg));
            }
            catch { return false; }
        }

        private bool CoversItsMonitor(IntRect w)
        {
            int i = _desk.Layout.IndexAt((w.Left + w.Right) / 2, (w.Top + w.Bottom) / 2);
            return i >= 0 && RealTrickRules.IsFullscreen(w, _desk.Layout.Monitors[i]);
        }

        // ---------------- cursor ----------------

        /// <summary>
        /// Drags the real cursor along path(t) (desktop px) for up to 5 s. Stops the moment a mouse button is
        /// held, a fullscreen app shows up, or the user yanks the mouse away (then calls onBrokeFree).
        /// </summary>
        public IEnumerator Kidnap(float seconds, Func<float, (int x, int y)> path, Action onBrokeFree)
        {
            if (!Enabled) yield break;
            seconds = Mathf.Min(seconds, 5f);
            var last = Native.Cursor();
            for (float t = 0; t < seconds; t += Time.unscaledDeltaTime)
            {
                if (!Enabled || !RealTrickRules.KidnapAllowed(Native.AnyMouseButtonDown(), IsForegroundFullscreen())) yield break;
                var now = Native.Cursor();
                if (RealTrickRules.BrokeFree(last, now)) { Plugin.Log.LogInfo("real: broke free"); onBrokeFree?.Invoke(); yield break; }
                var want = path(t);
                last = _desk.Layout.Clamp(want.x, want.y); // Windows clamps off-screen targets; match it so it isn't a "yank"
                Native.SetCursor(last.x, last.y);
                yield return null;
            }
        }

        // ---------------- windows ----------------

        public bool Shoveable(IntPtr h)
        {
            if (h == IntPtr.Zero || !Native.IsVisible(h) || Native.IsIconic(h) || Native.IsZoomed(h)) return false;
            if (Native.Pid(h) == _ownPid || ShellClasses.Contains(Native.ClassName(h))) return false;
            var r = Native.WindowRect(h);
            if (r.Width < 150 || r.Height < 100) return false;
            if (_desk.Layout.IndexAt((r.Left + r.Right) / 2, r.Top + 20) < 0) return false;
            return !CoversItsMonitor(r);
        }

        /// <summary>The focused window, if it may be shoved; else Zero.</summary>
        public IntPtr ForegroundTarget()
        {
            var fg = Native.Foreground();
            return Enabled && Shoveable(fg) ? fg : IntPtr.Zero;
        }

        /// <summary>Up to max other visible, shove-able top-level windows (front to back).</summary>
        public List<IntPtr> OtherTargets(int max, IntPtr except)
        {
            var list = new List<IntPtr>();
            if (!Enabled) return list;
            Native.EnumWindows((h, _) =>
            {
                if (h != except && Shoveable(h)) list.Add(h);
                return list.Count < max;
            });
            return list;
        }

        /// <summary>
        /// Moves window h to its ORIGINAL position + (dx, dy), so the total displacement never exceeds 200 px.
        /// Remembers the original the first time. False if the window may not be touched or didn't move.
        /// </summary>
        public bool TryShove(IntPtr h, int dx, int dy)
        {
            if (!Enabled || Native.AnyMouseButtonDown()) return false; // never fight the user dragging a window
            if (!_moved.ContainsKey(h))
            {
                if (!Shoveable(h)) return false;
                _moved[h] = Native.WindowRect(h);
            }
            var original = _moved[h];
            var (x, y) = RealTrickRules.ShoveTarget(original, dx, dy, _desk.Layout);
            Native.Move(h, x, y);
            return true;
        }

        /// <summary>Puts every window we touched back exactly where it was.</summary>
        public void RestoreAll()
        {
            foreach (var kv in _moved)
            {
                // Leave windows alone that the user maximised or minimised in the meantime (moving those breaks them).
                try { if (!Native.IsZoomed(kv.Key) && !Native.IsIconic(kv.Key)) Native.Move(kv.Key, kv.Value.Left, kv.Value.Top); } catch { }
            }
            if (_moved.Count > 0) Plugin.Log.LogInfo($"real: restored {_moved.Count} window(s)");
            _moved.Clear();
        }

        // ---------------- notepad ----------------

        /// <summary>Writes a letter to %TEMP%\CursedBongo\dear_human.txt and opens it in Notepad. At most every 30 min.</summary>
        public bool OpenLetter(string text)
        {
            if (!Enabled || Time.unscaledTime - _lastLetter < LetterCooldown) return false;
            try
            {
                string dir = Path.Combine(Path.GetTempPath(), "CursedBongo");
                Directory.CreateDirectory(dir);
                string path = Path.Combine(dir, "dear_human.txt");
                File.WriteAllText(path, text.Replace("\n", "\r\n"));
                System.Diagnostics.Process.Start("notepad.exe", "\"" + path + "\"");
                _lastLetter = Time.unscaledTime;
                Plugin.Log.LogInfo("real: opened letter");
                return true;
            }
            catch (Exception e) { Plugin.Log.LogWarning($"real: letter failed: {e.Message}"); return false; }
        }

        /// <summary>
        /// Appends a dated entry to %TEMP%\CursedBongo\diary.txt and opens it in Notepad, exactly like the letter
        /// (same switch, same 30-minute limit shared with the letter).
        /// </summary>
        public bool OpenDiary(string entry)
        {
            if (!Enabled || Time.unscaledTime - _lastLetter < LetterCooldown) return false;
            try
            {
                string dir = Path.Combine(Path.GetTempPath(), "CursedBongo");
                Directory.CreateDirectory(dir);
                string path = Path.Combine(dir, "diary.txt");
                if (File.Exists(path) && new FileInfo(path).Length > 256 * 1024) File.Delete(path); // never grows without end
                File.AppendAllText(path, entry);
                System.Diagnostics.Process.Start("notepad.exe", "\"" + path + "\"");
                _lastLetter = Time.unscaledTime;
                Plugin.Log.LogInfo("real: opened diary");
                return true;
            }
            catch (Exception e) { Plugin.Log.LogWarning($"real: diary failed: {e.Message}"); return false; }
        }
    }
}
