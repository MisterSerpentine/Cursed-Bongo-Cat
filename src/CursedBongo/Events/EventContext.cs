using System;
using System.Collections.Generic;
using CursedBongo.Core;
using UnityEngine;
using Random = UnityEngine.Random;

namespace CursedBongo
{
    /// <summary>Everything an event can touch, plus the one cleanup that always runs after it.</summary>
    public sealed class EventContext
    {
        public GameRefs R;
        public CatStateGuard G;
        public CursedFx Fx;
        public DesktopLayer Desk;
        public MonoBehaviour Host;
        public SessionState Memory;
        public Fakes Fakes;
        public RealTricks Real;
        public AmbientLayer Ambient;

        /// <summary>Unscaled times of the most recent cat taps (newest last), for Mimic.</summary>
        public readonly List<float> RecentTaps = new List<float>();

        /// <summary>Extra undo steps an event registers; CleanUp runs and clears them.</summary>
        public readonly List<Action> OnCleanUp = new List<Action>();

        /// <summary>The chaos level's intensity, at least 1 (events can run at level 0 when forced).</summary>
        public float Intensity => Mathf.Max(1f, Plugin.Chaos.Intensity);

        public Transform Root => Fx.Root;

        /// <summary>The cat's on-screen width in pixels (200 if unknown).</summary>
        public float CatWidth
        {
            get
            {
                float w = Root is RectTransform rt ? rt.rect.width * Mathf.Abs(Root.lossyScale.x) : 0f;
                return w > 20f ? w : 200f;
            }
        }

        /// <summary>
        /// After a hop the cat keeps its window coordinates, which can be outside a smaller monitor: pull it back
        /// inside the monitor the window is on now (CleanUp restores the real spot afterwards).
        /// </summary>
        public void KeepCatOnScreen() => Desk.KeepOnCurrentMonitor(Root, CatWidth * 0.5f);

        /// <summary>The monitor (index) whose Unity rect contains p, else the nearest one.</summary>
        public int MonitorAt(Vector3 p)
        {
            int best = Desk.CurrentMonitor; float bestD = float.MaxValue;
            for (int i = 0; i < Desk.Layout.Monitors.Count; i++)
            {
                var r = Desk.MonitorRectUnity(i);
                if (r.Contains(p)) return i;
                float dx = Mathf.Max(Mathf.Max(r.xMin - p.x, 0f), p.x - r.xMax), dy = Mathf.Max(Mathf.Max(r.yMin - p.y, 0f), p.y - r.yMax);
                if (dx * dx + dy * dy < bestD) { bestD = dx * dx + dy * dy; best = i; }
            }
            return best;
        }

        public void Say(string s) => PartyShare.Say(R, s);

        /// <summary>A random monitor index other than the one the window is on (or -1 with one monitor).</summary>
        public int OtherMonitor()
        {
            int n = Desk.Layout.Monitors.Count;
            if (n < 2) return -1;
            int i = Random.Range(0, n - 1);
            return i >= Desk.CurrentMonitor ? i + 1 : i;
        }

        /// <summary>Monitor indices other than the current one, shuffled.</summary>
        public List<int> OtherMonitors()
        {
            var list = new List<int>();
            for (int i = 0; i < Desk.Layout.Monitors.Count; i++) if (i != Desk.CurrentMonitor) list.Add(i);
            for (int i = list.Count - 1; i > 0; i--) { int j = Random.Range(0, i + 1); (list[i], list[j]) = (list[j], list[i]); }
            return list;
        }

        /// <summary>A random point inside monitor i, in Unity coordinates.</summary>
        public Vector3 PointOn(int monitor, float marginFraction = 0.2f)
        {
            var r = Desk.MonitorRectUnity(monitor);
            return new Vector3(Random.Range(r.xMin + r.width * marginFraction, r.xMax - r.width * marginFraction),
                Random.Range(r.yMin + r.height * marginFraction, r.yMax - r.height * marginFraction), 0f);
        }

        /// <summary>Puts everything back: window home, cat home, clones gone. Safe to call any number of times.</summary>
        public void CleanUp()
        {
            Try(() => Real?.RestoreAll());
            foreach (var undo in OnCleanUp.ToArray()) Try(undo);
            OnCleanUp.Clear();
            Try(() => Fakes?.Clear());
            Try(() => Desk.Settle());
            Try(() => Desk.AdoptCatSpot(R.CatRoot, G.HomeLocalPos));
            Try(() => G.Restore(R));
            Try(() => Fx.ForgetTilts());
            Try(ReleaseRendering);
        }

        private bool _clickable;

        /// <summary>This event's fakes take clicks, even in Gaming Mode. Undone at clean-up.</summary>
        public void Clickable()
        {
            if (_clickable) return;
            _clickable = true;
            Interactive.Hold(this);
            OnCleanUp.Add(() => { _clickable = false; Interactive.Release(this); });
        }

        private bool _holdingRender;

        /// <summary>
        /// The game renders on demand with a request counter; every request must be released exactly once or it
        /// either stops drawing mid-event (too many releases) or never idles (too few). We hold at most one.
        /// </summary>
        public void HoldRendering()
        {
            if (_holdingRender) return;
            _holdingRender = true;
            BongoCat.OnDemandRenderHelper.Instance?.ResumeRendering();
        }

        public void ReleaseRendering()
        {
            if (!_holdingRender) return;
            _holdingRender = false;
            BongoCat.OnDemandRenderHelper.Instance?.TryPauseRendering();
        }

        private static void Try(Action a)
        {
            try { a(); } catch (Exception e) { Plugin.Log.LogError($"cleanup step failed: {e}"); }
        }
    }
}
