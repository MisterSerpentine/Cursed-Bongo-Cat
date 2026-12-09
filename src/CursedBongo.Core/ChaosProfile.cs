using System;

namespace CursedBongo.Core
{
    /// <summary>Everything a chaos level (0-5) changes. Level 3 is the 2.x "unhinged" behaviour, unchanged.</summary>
    public sealed class ChaosProfile
    {
        public const int MaxLevel = 5;

        private static readonly ChaosProfile[] Levels =
        {
            new ChaosProfile(0, "Off", 0f, 0, 0, 1f, 1f, 0, false, false),
            new ChaosProfile(1, "Mild", 1f, 1, 0, 1f, 1f, 1, false, false),
            new ChaosProfile(2, "Spicy", 2f, 2, 0, 1f, 1f, 1, true, true),
            new ChaosProfile(3, "Unhinged", 3.5f, 3, 0, 1f, 1f, 1, true, true),
            new ChaosProfile(4, "Feral", 5f, 3, 2, 0.6f, 1f, 2, true, true),
            new ChaosProfile(5, "Possessed", 7f, 3, 3, 0.4f, 5f, 3, true, true),
        };

        public static ChaosProfile For(int level) => Levels[Math.Min(Math.Max(level, 0), MaxLevel)];

        public int Level { get; }
        public string Name { get; }
        public float Intensity { get; }
        /// <summary>Highest event tier this level allows.</summary>
        public int TierCap { get; }
        /// <summary>Lowest tier the director works with, whatever the control meter says. Never written to the meter.</summary>
        public int TierFloor { get; }
        /// <summary>Multiplier on the gap between events.</summary>
        public float GapScale { get; }
        /// <summary>Multiplier on the chance of a rare event.</summary>
        public float RareScale { get; }
        /// <summary>How many ambient effects may run at once.</summary>
        public int AmbientSlots { get; }
        public bool RealTricksAllowed { get; }
        /// <summary>Subliminal frames, fake death and friends.</summary>
        public bool Disturbing { get; }

        private ChaosProfile(int level, string name, float intensity, int tierCap, int tierFloor, float gapScale, float rareScale,
            int ambientSlots, bool realTricks, bool disturbing)
        {
            Level = level; Name = name; Intensity = intensity; TierCap = tierCap; TierFloor = tierFloor; GapScale = gapScale;
            RareScale = rareScale; AmbientSlots = ambientSlots; RealTricksAllowed = realTricks; Disturbing = disturbing;
        }

        public int EffectiveTier(int meterTier) => Level == 0 ? 0 : Math.Min(TierCap, Math.Max(meterTier, TierFloor));
    }
}
