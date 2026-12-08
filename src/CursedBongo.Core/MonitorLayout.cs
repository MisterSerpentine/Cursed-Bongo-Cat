using System;
using System.Collections.Generic;
using System.Linq;

namespace CursedBongo.Core
{
    /// <summary>A rectangle in desktop pixels (origin top-left, y down). Right/Bottom are exclusive.</summary>
    public readonly struct IntRect : IEquatable<IntRect>
    {
        public readonly int Left, Top, Right, Bottom;

        public IntRect(int left, int top, int right, int bottom) { Left = left; Top = top; Right = right; Bottom = bottom; }

        public static IntRect FromXYWH(int x, int y, int w, int h) => new IntRect(x, y, x + w, y + h);

        public int Width => Right - Left;
        public int Height => Bottom - Top;

        public bool Contains(int x, int y) => x >= Left && x < Right && y >= Top && y < Bottom;

        public bool Equals(IntRect o) => Left == o.Left && Top == o.Top && Right == o.Right && Bottom == o.Bottom;
        public override bool Equals(object obj) => obj is IntRect o && Equals(o);
        public override int GetHashCode() => ((Left * 397 ^ Top) * 397 ^ Right) * 397 ^ Bottom;
        public override string ToString() => $"{Left},{Top},{Right},{Bottom}";
    }

    public enum Dir { Left, Right, Up, Down }

    /// <summary>All monitors of the desktop, in Windows' enumeration order (the same order Bongo Cat uses).</summary>
    public sealed class MonitorLayout
    {
        public IReadOnlyList<IntRect> Monitors { get; }
        public IntRect Bounds { get; }

        public MonitorLayout(IReadOnlyList<IntRect> monitors)
        {
            if (monitors == null || monitors.Count == 0) throw new ArgumentException("at least one monitor required", nameof(monitors));
            Monitors = monitors.ToArray();
            Bounds = new IntRect(monitors.Min(m => m.Left), monitors.Min(m => m.Top), monitors.Max(m => m.Right), monitors.Max(m => m.Bottom));
        }

        public int IndexAt(int x, int y)
        {
            for (int i = 0; i < Monitors.Count; i++) if (Monitors[i].Contains(x, y)) return i;
            return -1;
        }

        public (int x, int y) Clamp(int x, int y)
        {
            (int x, int y) best = (x, y);
            long bestD = long.MaxValue;
            foreach (var m in Monitors)
            {
                int cx = Math.Min(Math.Max(x, m.Left), m.Right - 1);
                int cy = Math.Min(Math.Max(y, m.Top), m.Bottom - 1);
                long d = (long)(cx - x) * (cx - x) + (long)(cy - y) * (cy - y);
                if (d < bestD) { bestD = d; best = (cx, cy); }
            }
            return best;
        }

        public (int x, int y) RandomPoint(Random rng, int margin)
        {
            var m = Monitors[rng.Next(Monitors.Count)];
            int mx = Math.Max(0, Math.Min(margin, m.Width / 2 - 1));
            int my = Math.Max(0, Math.Min(margin, m.Height / 2 - 1));
            return (rng.Next(m.Left + mx, m.Right - mx), rng.Next(m.Top + my, m.Bottom - my));
        }

        public int Neighbor(int index, Dir dir)
        {
            var from = Monitors[index];
            double fx = (from.Left + from.Right) / 2.0, fy = (from.Top + from.Bottom) / 2.0;
            int best = -1;
            double bestD = double.MaxValue;
            for (int j = 0; j < Monitors.Count; j++)
            {
                if (j == index) continue;
                var m = Monitors[j];
                double dx = (m.Left + m.Right) / 2.0 - fx, dy = (m.Top + m.Bottom) / 2.0 - fy;
                bool horizontal = Math.Abs(dx) >= Math.Abs(dy);
                bool ok = dir switch
                {
                    Dir.Right => horizontal && dx > 0,
                    Dir.Left => horizontal && dx < 0,
                    Dir.Down => !horizontal && dy > 0,
                    _ => !horizontal && dy < 0,
                };
                if (!ok) continue;
                double d = dx * dx + dy * dy;
                if (d < bestD) { bestD = d; best = j; }
            }
            return best;
        }

        /// <summary>Desktop pixel → Unity window pixel (origin bottom-left of <paramref name="window"/>).</summary>
        public static (float x, float y) DesktopToWindow(float dx, float dy, IntRect window) => (dx - window.Left, window.Bottom - dy);

        public static (float x, float y) WindowToDesktop(float ux, float uy, IntRect window) => (ux + window.Left, window.Bottom - uy);

        /// <summary>How far window-relative objects must move so they stay put on the desktop when the window goes from → to.</summary>
        public static (int dx, int dy) StretchShift(IntRect from, IntRect to) => (from.Left - to.Left, to.Bottom - from.Bottom);
    }
}
