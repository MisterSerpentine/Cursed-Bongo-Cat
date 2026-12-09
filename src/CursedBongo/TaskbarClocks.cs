using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using CursedBongo.Core;

namespace CursedBongo
{
    /// <summary>
    /// Finds where the taskbar clocks are (desktop pixels). Only reads window positions. Windows 10 has a clock
    /// window (TrayClockWClass / ClockButton); Windows 11 draws its clock inside the taskbar, so there the clock is
    /// taken as the taskbar's right end.
    /// </summary>
    public static class TaskbarClocks
    {
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr FindWindow(string cls, string title);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string cls, string title);
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr h);

        public static List<IntRect> Find()
        {
            var list = new List<IntRect>();
            try
            {
                var primary = FindWindow("Shell_TrayWnd", null);
                if (primary != IntPtr.Zero)
                {
                    var notify = FindWindowEx(primary, IntPtr.Zero, "TrayNotifyWnd", null);
                    var clock = notify != IntPtr.Zero ? FindWindowEx(notify, IntPtr.Zero, "TrayClockWClass", null) : IntPtr.Zero;
                    Add(list, primary, clock);
                }
                IntPtr h = IntPtr.Zero;
                for (int guard = 0; guard < 16; guard++)
                {
                    h = FindWindowEx(IntPtr.Zero, h, "Shell_SecondaryTrayWnd", null);
                    if (h == IntPtr.Zero) break;
                    Add(list, h, FindWindowEx(h, IntPtr.Zero, "ClockButton", null));
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning($"clock: couldn't find taskbar clocks: {e.Message}"); }
            return list;
        }

        private static void Add(List<IntRect> list, IntPtr taskbar, IntPtr clock)
        {
            if (taskbar == IntPtr.Zero || !IsWindowVisible(taskbar)) return;
            if (clock != IntPtr.Zero && IsWindowVisible(clock))
            {
                var c = Native.WindowRect(clock);
                if (c.Width > 8 && c.Height > 8) { list.Add(c); return; }
            }
            var r = Native.WindowRect(taskbar);
            if (r.Width <= 0 || r.Height <= 0) return;
            if (r.Width >= r.Height)
            {
                int h = r.Height, w = Math.Min(170, (int)(h * 2.6f));
                int right = r.Right - Math.Max(8, h / 6);
                list.Add(new IntRect(right - w, r.Top, right, r.Bottom));
            }
            else
            {
                int w = r.Width;
                list.Add(new IntRect(r.Left, r.Bottom - 80, r.Right, r.Bottom - Math.Max(8, w / 6)));
            }
        }
    }
}
