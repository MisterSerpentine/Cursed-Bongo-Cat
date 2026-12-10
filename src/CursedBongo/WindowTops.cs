using System;
using System.Collections.Generic;
using System.Linq;
using CursedBongo.Core;

namespace CursedBongo
{
    /// <summary>
    /// The top edges of the user's windows and taskbars, as platforms for the platformer cat. Only reads window
    /// positions (and whether a title exists, never the title itself); never moves or focuses anything.
    /// </summary>
    public static class WindowTops
    {
        private static readonly string[] Skip = { "Progman", "WorkerW" };
        private static readonly string[] Taskbars = { "Shell_TrayWnd", "Shell_SecondaryTrayWnd" };
        private static readonly uint OwnPid = (uint)System.Diagnostics.Process.GetCurrentProcess().Id;

        /// <summary>Visible pieces of every usable top edge, in Unity coordinates of the (stretched) window.</summary>
        public static List<Platform> Read(DesktopLayer desk, int minLength)
        {
            var list = new List<Platform>();
            try
            {
                var handles = new List<IntPtr>();
                var rects = new List<IntRect>();
                Native.EnumWindows((h, _) =>
                {
                    if (Usable(h)) { handles.Add(h); rects.Add(Native.WindowRect(h)); }
                    return rects.Count < 64;
                });
                int lastWindow = -1, piece = 0;
                foreach (var (wi, x0, x1, y) in Platforms.VisibleTops(rects, minLength))
                {
                    piece = wi == lastWindow ? piece + 1 : 0;
                    lastWindow = wi;
                    var a = desk.ToUnity(x0, y);
                    var b = desk.ToUnity(x1, y);
                    list.Add(new Platform((handles[wi].ToInt64() << 3) | (uint)(piece & 7), a.x, b.x, a.y));
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning($"platforms: couldn't read windows: {e.Message}"); }
            return list;
        }

        /// <summary>The taskbars' rects in desktop pixels.</summary>
        public static List<IntRect> TaskbarRects()
        {
            var list = new List<IntRect>();
            try
            {
                Native.EnumWindows((h, _) =>
                {
                    if (Native.IsVisible(h) && Taskbars.Contains(Native.ClassName(h))) list.Add(Native.WindowRect(h));
                    return true;
                });
            }
            catch { }
            return list;
        }

        private static bool Usable(IntPtr h)
        {
            if (!Native.IsVisible(h) || Native.IsIconic(h) || Native.Pid(h) == OwnPid) return false;
            string cls = Native.ClassName(h);
            if (Skip.Contains(cls)) return false;
            if (!Taskbars.Contains(cls) && (!Native.HasTitle(h) || Native.IsCloaked(h))) return false;
            var r = Native.WindowRect(h);
            return r.Width >= 120 && r.Height >= 40;
        }
    }
}
