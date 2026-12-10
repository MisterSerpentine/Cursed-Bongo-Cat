using System;
using System.Collections.Generic;

namespace CursedBongo.Core
{
    /// <summary>A walkable horizontal edge in Unity coordinates (y up): from X0 to X1 at height Y.</summary>
    public struct Platform
    {
        public long Id;
        public float X0, X1, Y;
        public Platform(long id, float x0, float x1, float y) { Id = id; X0 = x0; X1 = x1; Y = y; }
        public bool Covers(float x) => x >= X0 && x <= X1;
    }

    public static class Platforms
    {
        /// <summary>
        /// The visible parts of each window's top edge. Windows come front to back (z-order) in desktop pixels
        /// (y down); an edge is hidden where a window in front of it covers that row. Pieces shorter than minLength
        /// are dropped. Ids are the window index, so a piece can be followed while its window is dragged.
        /// </summary>
        public static List<(int window, int x0, int x1, int y)> VisibleTops(IReadOnlyList<IntRect> frontToBack, int minLength)
        {
            var result = new List<(int, int, int, int)>();
            for (int i = 0; i < frontToBack.Count; i++)
            {
                var w = frontToBack[i];
                var pieces = new List<(int a, int b)> { (w.Left, w.Right) };
                for (int j = 0; j < i && pieces.Count > 0; j++)
                {
                    var f = frontToBack[j];
                    if (w.Top < f.Top || w.Top >= f.Bottom) continue; // the front window doesn't cover this row
                    pieces = Cut(pieces, f.Left, f.Right);
                }
                foreach (var p in pieces)
                    if (p.b - p.a >= minLength) result.Add((i, p.a, p.b, w.Top));
            }
            return result;
        }

        private static List<(int a, int b)> Cut(List<(int a, int b)> pieces, int l, int r)
        {
            var o = new List<(int, int)>();
            foreach (var p in pieces)
            {
                if (r <= p.a || l >= p.b) { o.Add(p); continue; }
                if (l > p.a) o.Add((p.a, l));
                if (r < p.b) o.Add((r, p.b));
            }
            return o;
        }

        /// <summary>
        /// Launch velocity that goes from (x, y) to (tx, ty) under gravity g, peaking `arc` above the higher end.
        /// </summary>
        public static (float vx, float vy) JumpTo(float x, float y, float tx, float ty, float g, float arc)
        {
            float apex = Math.Max(y, ty) + Math.Max(1f, arc);
            float vy = (float)Math.Sqrt(2f * g * (apex - y));
            float t = vy / g + (float)Math.Sqrt(2f * (apex - ty) / g);
            return ((tx - x) / t, vy);
        }
    }

    /// <summary>
    /// A point (the cat's feet) that walks along platforms, falls off their ends, and lands on the first edge it
    /// crosses from above. Platforms can move between steps: a standing walker rides its platform (by Id).
    /// </summary>
    public sealed class PlatformWalker
    {
        public float X, Y, Vx, Vy;
        public long? On { get; private set; }
        public float Gravity = 2600f;

        /// <summary>The id of the screen's floor, which is always there and has no ends.</summary>
        public const long FloorId = -1;

        public PlatformWalker(float x, float y) { X = x; Y = y; }

        public bool Airborne => On == null;

        public void Jump(float vx, float vy) { Vx = vx; Vy = vy; On = null; }

        /// <summary>Advances dt seconds. floorY is the lowest anything can fall (the bottom of the screen).</summary>
        public void Step(float dt, IReadOnlyList<Platform> platforms, float floorY)
        {
            if (On == FloorId) { X += Vx * dt; Y = floorY; return; }
            if (On != null)
            {
                int i = Find(platforms, On.Value);
                if (i < 0) { On = null; Vy = 0f; } // its window went away: fall
                else
                {
                    var p = platforms[i];
                    X += Vx * dt;
                    Y = p.Y;
                    if (!p.Covers(X)) { On = null; Vy = 0f; } // walked off the end
                    return;
                }
            }

            Vy -= Gravity * dt;
            float ny = Y + Vy * dt;
            X += Vx * dt;
            if (Vy <= 0f)
            {
                long? best = null;
                float bestY = float.MinValue;
                foreach (var p in platforms)
                    if (p.Covers(X) && p.Y <= Y && p.Y >= ny && p.Y > bestY) { best = p.Id; bestY = p.Y; }
                if (best != null) { Land(best, bestY); return; }
                if (ny <= floorY) { Land(FloorId, floorY); return; }
            }
            Y = ny;
        }

        private void Land(long? id, float y) { Y = y; Vy = 0f; On = id; }

        private static int Find(IReadOnlyList<Platform> ps, long id)
        {
            for (int i = 0; i < ps.Count; i++) if (ps[i].Id == id) return i;
            return -1;
        }
    }
}
