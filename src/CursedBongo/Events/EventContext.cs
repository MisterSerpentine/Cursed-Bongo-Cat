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

        /// <summary>Unscaled times of the most recent cat taps (newest last), for Mimic.</summary>
        public readonly List<float> RecentTaps = new List<float>();

        /// <summary>Extra undo steps an event registers; CleanUp runs and clears them.</summary>
        public readonly List<Action> OnCleanUp = new List<Action>();

        /// <summary>1 at level 1, 2 at level 2, 3.5 at level 3.</summary>
        public float Intensity
        {
            get { int l = Mathf.Clamp(Plugin.ChaosLevel.Value, 0, 3); return l == 3 ? 3.5f : Mathf.Max(1, l); }
        }

        public Transform Root => Fx.Root;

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
            foreach (var undo in OnCleanUp.ToArray()) Try(undo);
            OnCleanUp.Clear();
            Try(() => Fakes?.Clear());
            Try(() => Desk.ReturnHomeNow());
            Try(() => G.Restore(R));
            Try(() => Fx.ForgetTilts());
            Try(() => BongoCat.OnDemandRenderHelper.Instance?.TryPauseRendering());
        }

        private static void Try(Action a)
        {
            try { a(); } catch (Exception e) { Plugin.Log.LogError($"cleanup step failed: {e}"); }
        }
    }
}
