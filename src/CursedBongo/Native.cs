using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using CursedBongo.Core;

namespace CursedBongo
{
    /// <summary>Win32 calls for the desktop layer and real tricks. Everything here is reversible.</summary>
    public static class Native
    {
        [StructLayout(LayoutKind.Sequential)] private struct RECT { public int Left, Top, Right, Bottom; }
        [StructLayout(LayoutKind.Sequential)] private struct POINT { public int X, Y; }

        private delegate bool MonitorEnumProc(IntPtr hMonitor, IntPtr hdc, ref RECT rect, IntPtr data);
        public delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        [DllImport("user32.dll")] private static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr clip, MonitorEnumProc proc, IntPtr data);
        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll")] private static extern int SetWindowRgn(IntPtr h, IntPtr rgn, bool redraw);
        [DllImport("gdi32.dll")] private static extern IntPtr CreateRectRgn(int l, int t, int r, int b);
        [DllImport("gdi32.dll")] private static extern int CombineRgn(IntPtr dest, IntPtr a, IntPtr b, int mode);
        [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr o);
        [DllImport("gdi32.dll")] private static extern IntPtr CreatePolygonRgn(POINT[] pts, int count, int mode);
        [DllImport("user32.dll")] private static extern bool GetCursorPos(out POINT p);
        [DllImport("user32.dll")] private static extern bool SetCursorPos(int x, int y);
        [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int vKey);
        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr h, StringBuilder sb, int max);
        [DllImport("user32.dll", EntryPoint = "IsZoomed")] private static extern bool IsZoomedNative(IntPtr h);
        [DllImport("user32.dll", EntryPoint = "IsIconic")] private static extern bool IsIconicNative(IntPtr h);
        [DllImport("user32.dll", EntryPoint = "IsWindowVisible")] private static extern bool IsWindowVisibleNative(IntPtr h);
        [DllImport("user32.dll", EntryPoint = "EnumWindows")] private static extern bool EnumWindowsNative(EnumWindowsProc cb, IntPtr lParam);

        private const uint SWP_NOSIZE = 0x1, SWP_NOZORDER = 0x4, SWP_NOACTIVATE = 0x10, SWP_SHOWWINDOW = 0x40;
        private const int RGN_OR = 2;

        public static List<IntRect> Monitors()
        {
            var list = new List<IntRect>();
            EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (IntPtr _, IntPtr __, ref RECT r, IntPtr ___) =>
            {
                list.Add(new IntRect(r.Left, r.Top, r.Right, r.Bottom));
                return true;
            }, IntPtr.Zero);
            return list;
        }

        public static IntRect WindowRect(IntPtr h) => GetWindowRect(h, out var r) ? new IntRect(r.Left, r.Top, r.Right, r.Bottom) : default;

        /// <summary>Moves and resizes without touching z-order (the game owns always-on-top).</summary>
        public static void Place(IntPtr h, IntRect r) =>
            SetWindowPos(h, IntPtr.Zero, r.Left, r.Top, r.Width, r.Height, SWP_NOZORDER | SWP_NOACTIVATE | SWP_SHOWWINDOW);

        /// <summary>Window region = union of the given desktop rects, so dead corners between monitors aren't covered.</summary>
        public static void SetRegion(IntPtr h, IEnumerable<IntRect> rects, IntRect window)
        {
            IntPtr all = CreateRectRgn(0, 0, 0, 0);
            foreach (var m in rects)
            {
                IntPtr one = CreateRectRgn(m.Left - window.Left, m.Top - window.Top, m.Right - window.Left, m.Bottom - window.Top);
                CombineRgn(all, all, one, RGN_OR);
                DeleteObject(one);
            }
            if (SetWindowRgn(h, all, true) == 0) DeleteObject(all); // on success the window owns the region
        }

        /// <summary>
        /// Same placement as the game's own MoveWindowToMonitor (1px above the monitor, region minus one corner
        /// pixel so Windows doesn't treat it as a fullscreen app), but without activating the window: the game's
        /// version steals keyboard focus from whatever app the user is typing in.
        /// </summary>
        public static void PlaceOnMonitor(IntPtr h, IntRect m)
        {
            SetWindowPos(h, IntPtr.Zero, m.Left, m.Top - 1, m.Width, m.Height, SWP_NOZORDER | SWP_NOACTIVATE | SWP_SHOWWINDOW);
            int w = m.Width, hh = m.Height;
            var pts = new[]
            {
                new POINT { X = 1, Y = 0 }, new POINT { X = w, Y = 0 }, new POINT { X = w, Y = hh },
                new POINT { X = 0, Y = hh }, new POINT { X = 0, Y = 1 }, new POINT { X = 1, Y = 1 },
            };
            IntPtr rgn = CreatePolygonRgn(pts, pts.Length, 1);
            if (rgn != IntPtr.Zero && SetWindowRgn(h, rgn, true) == 0) DeleteObject(rgn);
        }

        public static (int x, int y) Cursor() => GetCursorPos(out var p) ? (p.X, p.Y) : (0, 0);
        public static void SetCursor(int x, int y) => SetCursorPos(x, y);

        public static bool AnyMouseButtonDown() =>
            (GetAsyncKeyState(0x01) & 0x8000) != 0 || (GetAsyncKeyState(0x02) & 0x8000) != 0 || (GetAsyncKeyState(0x04) & 0x8000) != 0;

        public static IntPtr Foreground() => GetForegroundWindow();

        public static uint Pid(IntPtr h) { GetWindowThreadProcessId(h, out uint pid); return pid; }

        public static string ClassName(IntPtr h)
        {
            var sb = new StringBuilder(256);
            return GetClassName(h, sb, sb.Capacity) > 0 ? sb.ToString() : "";
        }

        public static bool IsZoomed(IntPtr h) => IsZoomedNative(h);
        public static bool IsIconic(IntPtr h) => IsIconicNative(h);
        public static bool IsVisible(IntPtr h) => IsWindowVisibleNative(h);

        public static void Move(IntPtr h, int x, int y) => SetWindowPos(h, IntPtr.Zero, x, y, 0, 0, SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE);

        public static void EnumWindows(EnumWindowsProc cb) => EnumWindowsNative(cb, IntPtr.Zero);

        // ---------------- read-only: window tops and the caret (wave 4) ----------------

        [StructLayout(LayoutKind.Sequential)]
        private struct GUITHREADINFO
        {
            public int cbSize, flags;
            public IntPtr hwndActive, hwndFocus, hwndCapture, hwndMenuOwner, hwndMoveSize, hwndCaret;
            public RECT rcCaret;
        }

        [DllImport("user32.dll")] private static extern bool GetGUIThreadInfo(uint thread, ref GUITHREADINFO info);
        [DllImport("user32.dll")] private static extern bool ClientToScreen(IntPtr h, ref POINT p);
        [DllImport("user32.dll")] private static extern int GetWindowTextLength(IntPtr h);
        [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr h, int attr, out int value, int size);

        /// <summary>Has a title (only its length is read, never the text).</summary>
        public static bool HasTitle(IntPtr h) => GetWindowTextLength(h) > 0;

        /// <summary>Hidden by the shell even though "visible" (background UWP apps, other virtual desktops).</summary>
        public static bool IsCloaked(IntPtr h)
        {
            try { return DwmGetWindowAttribute(h, 14 /* DWMWA_CLOAKED */, out int v, 4) == 0 && v != 0; }
            catch { return false; }
        }

        /// <summary>
        /// Where the focused app's text caret is, in desktop pixels: position only, never any text. False when the
        /// app has no Win32 caret (most browsers and Electron apps).
        /// </summary>
        public static bool CaretRect(out IntRect caret)
        {
            caret = default;
            var info = new GUITHREADINFO { cbSize = Marshal.SizeOf(typeof(GUITHREADINFO)) };
            if (!GetGUIThreadInfo(0, ref info) || info.hwndCaret == IntPtr.Zero) return false;
            var r = info.rcCaret;
            if (r.Bottom - r.Top <= 0) return false;
            var p = new POINT { X = r.Left, Y = r.Top };
            if (!ClientToScreen(info.hwndCaret, ref p)) return false;
            caret = new IntRect(p.X, p.Y, p.X + Math.Max(1, r.Right - r.Left), p.Y + (r.Bottom - r.Top));
            return true;
        }
    }
}
