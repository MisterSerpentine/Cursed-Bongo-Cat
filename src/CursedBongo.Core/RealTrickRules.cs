using System;

namespace CursedBongo.Core
{
    /// <summary>The safety rules for touching the real desktop.</summary>
    public static class RealTrickRules
    {
        public const int MaxShove = 200;

        public static bool IsFullscreen(IntRect window, IntRect monitor) =>
            window.Left <= monitor.Left && window.Top <= monitor.Top && window.Right >= monitor.Right && window.Bottom >= monitor.Bottom;

        public static bool KidnapAllowed(bool mouseButtonDown, bool fullscreen) => !mouseButtonDown && !fullscreen;

        public static bool BrokeFree((int x, int y) expected, (int x, int y) actual)
        {
            long dx = actual.x - expected.x, dy = actual.y - expected.y;
            return dx * dx + dy * dy > 60L * 60L;
        }

        /// <summary>New top-left for a window shoved by (dx, dy): at most MaxShove, title bar kept on a monitor.</summary>
        public static (int x, int y) ShoveTarget(IntRect window, int dx, int dy, MonitorLayout layout)
        {
            dx = Math.Max(-MaxShove, Math.Min(MaxShove, dx));
            dy = Math.Max(-MaxShove, Math.Min(MaxShove, dy));
            int x = window.Left + dx, y = window.Top + dy;
            int ax = x + window.Width / 2, ay = y + 20;
            var (cx, cy) = layout.Clamp(ax, ay);
            return (x + cx - ax, y + cy - ay);
        }
    }
}
