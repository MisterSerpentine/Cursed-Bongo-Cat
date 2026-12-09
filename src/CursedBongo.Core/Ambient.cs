using System;
using System.Collections.Generic;

namespace CursedBongo.Core
{
    /// <summary>A long, quiet effect that runs alongside the takeover (wave 3's gaslighting layer).</summary>
    public sealed class AmbientSpec
    {
        public string Name { get; }
        public int MinLevel { get; }
        /// <summary>Seconds after it stops before it may start again.</summary>
        public double Cooldown { get; }
        /// <summary>False: only started by something else (the ghost after a fake death, or the dev menu).</summary>
        public bool Auto { get; }

        public AmbientSpec(string name, int minLevel, double cooldown, bool auto = true)
        {
            Name = name; MinLevel = minLevel; Cooldown = cooldown; Auto = auto;
        }
    }

    /// <summary>Decides when an ambient effect starts: free slot, level, warm-up, a gap between starts, cooldowns.</summary>
    public sealed class AmbientScheduler
    {
        private readonly IReadOnlyList<AmbientSpec> _specs;
        private readonly double _gap, _warmup;
        private readonly Dictionary<string, double> _stoppedAt = new Dictionary<string, double>();
        private double _lastStart = double.NegativeInfinity;

        public AmbientScheduler(IReadOnlyList<AmbientSpec> specs, double startGapSeconds, double warmupSeconds)
        {
            _specs = specs; _gap = startGapSeconds; _warmup = warmupSeconds;
        }

        /// <summary>The effect to start now, or null. <paramref name="slots"/> comes from the chaos level.</summary>
        public string Pick(double now, int level, int slots, ICollection<string> running, Random rng, double gapScale = 1)
        {
            if (level <= 0 || now < _warmup || running.Count >= slots || now - _lastStart < _gap * gapScale) return null;
            var ok = new List<string>();
            foreach (var s in _specs)
            {
                if (!s.Auto || level < s.MinLevel || running.Contains(s.Name)) continue;
                if (_stoppedAt.TryGetValue(s.Name, out double at) && now - at < s.Cooldown) continue;
                ok.Add(s.Name);
            }
            return ok.Count == 0 ? null : ok[rng.Next(ok.Count)];
        }

        public void Started(string name, double now) => _lastStart = now;
        public void Stopped(string name, double now) => _stoppedAt[name] = now;
    }

    /// <summary>
    /// Imperceptible drift: over 20 to 40 minutes the cat turns about 90 degrees, shifts hue and grows or shrinks
    /// (to 85% or 120%). Linear, so scale and hue never change more than 1% a minute.
    /// </summary>
    public sealed class DriftPlan
    {
        public double Minutes { get; private set; }
        public float Rotation { get; private set; }
        public float Scale { get; private set; }
        public float Hue { get; private set; }
        /// <summary>Which hue the tint leans toward (0..1).</summary>
        public float HueTarget { get; private set; }

        public static DriftPlan Make(Random rng)
        {
            double minutes = 20 + rng.NextDouble() * 20;
            float maxStep = (float)(0.01 * minutes); // total change allowed at 1% a minute
            float scale = rng.Next(2) == 0 ? Math.Max(0.85f, 1f - maxStep) : Math.Min(1.2f, 1f + maxStep);
            return new DriftPlan
            {
                Minutes = minutes,
                Rotation = (rng.Next(2) == 0 ? -1f : 1f) * (85f + (float)rng.NextDouble() * 8f),
                Scale = scale,
                Hue = Math.Min(0.25f, maxStep),
                HueTarget = (float)rng.NextDouble(),
            };
        }

        /// <summary>(rotation degrees, scale, hue-tint strength) at progress t01.</summary>
        public (float rotation, float scale, float hue) Sample(double t01)
        {
            float t = (float)Math.Max(0, Math.Min(1, t01));
            return (Rotation * t, 1f + (Scale - 1f) * t, Hue * t);
        }
    }

    public static class SubliminalRules
    {
        public const double MinGapSeconds = 300;

        /// <summary>Levels 2+, at most once every 5 minutes.</summary>
        public static bool Due(double now, double lastShown, int level) => level >= 2 && now - lastShown >= MinGapSeconds;

        /// <summary>A variant index, never the same as the last one (when there's a choice).</summary>
        public static int NextVariant(Random rng, int last, int count)
        {
            if (count <= 1) return 0;
            int v = rng.Next(count - 1);
            return v >= last && last >= 0 ? v + 1 : v;
        }
    }

    public static class ColorMath
    {
        /// <summary>A multiply-tint: white blended toward a fully saturated <paramref name="hue"/> by <paramref name="strength"/>.</summary>
        public static (float r, float g, float b) HueTint(float hue, float strength)
        {
            float h = (hue % 1f + 1f) % 1f * 6f;
            float x = 1f - Math.Abs(h % 2f - 1f);
            float r, g, b;
            if (h < 1) { r = 1; g = x; b = 0; }
            else if (h < 2) { r = x; g = 1; b = 0; }
            else if (h < 3) { r = 0; g = 1; b = x; }
            else if (h < 4) { r = 0; g = x; b = 1; }
            else if (h < 5) { r = x; g = 0; b = 1; }
            else { r = 1; g = 0; b = x; }
            float s = Math.Max(0f, Math.Min(1f, strength));
            return (1f + (r - 1f) * s, 1f + (g - 1f) * s, 1f + (b - 1f) * s);
        }
    }
}
