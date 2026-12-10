using System;
using System.Collections.Generic;
using System.Linq;

namespace CursedBongo.Core
{
    [Flags]
    public enum Needs { None = 0, MultiMonitor = 1, Stretch = 2, RealTricks = 4 }

    /// <summary>What the director needs to know about one chaos event.</summary>
    public sealed class EventSpec
    {
        public string Name { get; }
        public int Tier { get; }
        public float Weight { get; }
        public float Cooldown { get; }
        public Needs Needs { get; }
        public bool Rare { get; }
        public int MinSessions { get; }
        private readonly bool _remoteSafe;

        /// <summary>Optional: the event is only eligible while this says so (e.g. the diary needs you to ignore the cat).</summary>
        public Func<bool> Ready { get; set; }

        /// <summary>A friend may trigger it: it only touches the cats and the game. Never true for real-world tricks.</summary>
        public bool RemoteSafe => _remoteSafe && !Needs.HasFlag(Needs.RealTricks);

        public EventSpec(string name, int tier, float weight = 1f, float cooldown = 60f, Needs needs = Needs.None,
            bool rare = false, int minSessions = 0, bool remoteSafe = false)
        {
            Name = name; Tier = tier; Weight = weight; Cooldown = cooldown; Needs = needs; Rare = rare; MinSessions = minSessions;
            _remoteSafe = remoteSafe;
        }
    }

    /// <summary>What this PC and session can do right now.</summary>
    public struct Abilities
    {
        public int Monitors;
        public bool StretchOk;
        public bool RealTricks;
        public int Sessions;
    }

    /// <summary>The cat's brain: picks the next event, never repeating recent ones.</summary>
    public sealed class Director
    {
        public const int HistorySize = 8;
        public const float RareChance = 0.01f;

        private readonly IReadOnlyList<EventSpec> _catalog;
        private readonly Random _rng;
        private readonly List<string> _history = new List<string>();
        private readonly Dictionary<string, float> _lastRun = new Dictionary<string, float>();

        public Director(IReadOnlyList<EventSpec> catalog, Random rng) { _catalog = catalog; _rng = rng; }

        /// <summary>Dev: pick events regardless of their cooldowns.</summary>
        public bool IgnoreCooldowns { get; set; }

        /// <summary>The most recent events, oldest first.</summary>
        public IReadOnlyList<string> History => _history;

        public EventSpec Pick(float now, int tier, Abilities a, string forced = null, float rareScale = 1f, Func<EventSpec, float> bias = null)
        {
            if (!string.IsNullOrEmpty(forced))
            {
                var f = _catalog.FirstOrDefault(e => e.Name == forced);
                if (f != null) return f;
            }

            var eligible = _catalog.Where(e => e.Tier <= tier && NeedsMet(e.Needs, a) && e.MinSessions <= a.Sessions && !OnCooldown(e, now) && IsReady(e)).ToList();
            if (eligible.Count == 0) return null;

            var rares = eligible.Where(e => e.Rare).ToList();
            var normal = eligible.Where(e => !e.Rare).ToList();
            var pool = rares.Count > 0 && (normal.Count == 0 || _rng.NextDouble() < Math.Min(1.0, RareChance * rareScale)) ? rares : normal;

            var fresh = pool.Where(e => !_history.Contains(e.Name)).ToList();
            if (fresh.Count == 0) return pool.OrderBy(e => _lastRun.TryGetValue(e.Name, out var t) ? t : float.MinValue).First();
            return Weighted(fresh, bias);
        }

        public void Record(EventSpec e, float now)
        {
            _lastRun[e.Name] = now;
            _history.Add(e.Name);
            if (_history.Count > HistorySize) _history.RemoveAt(0);
        }

        /// <summary>Seconds until the next event: 20-90 s, faster with intensity and with control.</summary>
        public float NextGap(float control, float intensity)
        {
            float c = Math.Min(Math.Max(control, 0f), 100f);
            float baseGap = 20f + (float)_rng.NextDouble() * 70f;
            return baseGap / Math.Max(1f, intensity) * (1f - 0.5f * c / 100f);
        }

        /// <summary>The average of NextGap: what the cat's urge is paced against.</summary>
        public static float MeanGap(float control, float intensity)
        {
            float c = Math.Min(Math.Max(control, 0f), 100f);
            return 55f / Math.Max(1f, intensity) * (1f - 0.5f * c / 100f);
        }

        private bool OnCooldown(EventSpec e, float now) => !IgnoreCooldowns && CooldownLeft(e, now) > 0f;

        /// <summary>Seconds until e may run again (0 when ready).</summary>
        public float CooldownLeft(EventSpec e, float now) =>
            _lastRun.TryGetValue(e.Name, out var t) ? Math.Max(0f, t + e.Cooldown - now) : 0f;

        private static bool IsReady(EventSpec e)
        {
            try { return e.Ready == null || e.Ready(); } catch { return false; }
        }

        public static bool NeedsMet(Needs n, Abilities a) =>
            (!n.HasFlag(Needs.MultiMonitor) || a.Monitors >= 2)
            && (!n.HasFlag(Needs.Stretch) || a.StretchOk)
            && (!n.HasFlag(Needs.RealTricks) || a.RealTricks);

        private EventSpec Weighted(List<EventSpec> pool, Func<EventSpec, float> bias)
        {
            double W(EventSpec e) => Math.Max(0.0001, e.Weight * (bias == null ? 1f : Math.Max(0f, bias(e))));
            double total = pool.Sum(W);
            double r = _rng.NextDouble() * total;
            foreach (var e in pool)
            {
                r -= W(e);
                if (r <= 0) return e;
            }
            return pool[pool.Count - 1];
        }
    }

    /// <summary>How much control the cat has (0-100). Unlocks bigger events as it rises.</summary>
    public sealed class ControlMeter
    {
        private float _value;

        public ControlMeter(float start) { _value = Clamp(start); }

        public float Value => _value;

        public int Tier => _value >= 65f ? 3 : _value >= 30f ? 2 : 1;

        /// <summary>Control added each time the cat runs an event.</summary>
        public const float EventBump = 0.25f;

        public static float RatePerSecond(float intensity) => intensity / 120f;

        public void Add(float v) => _value = Clamp(_value + v);

        public void Set(float v) => _value = Clamp(v);

        public void Tick(float dt, float intensity, bool raging) => Add(RatePerSecond(intensity) * dt * (raging ? 2f : 1f));

        private static float Clamp(float v) => Math.Min(Math.Max(v, 0f), 100f);
    }
}
