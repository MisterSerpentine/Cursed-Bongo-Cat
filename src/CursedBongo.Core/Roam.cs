using System;

namespace CursedBongo.Core
{
    /// <summary>Everything that decides whether the cat may live stretched across every monitor right now.</summary>
    public struct RoamInputs
    {
        public bool ModeAuto, StretchHealthy, TakeoverOn, LevelOn, Panicked, Fullscreen, MenuOpen, RecentlyReset;
        public int Monitors;
    }

    /// <summary>When the cat roams all monitors between events, and how often it wanders.</summary>
    public static class RoamRules
    {
        public static bool ShouldRoam(RoamInputs i) =>
            i.ModeAuto && i.StretchHealthy && i.TakeoverOn && i.LevelOn && i.Monitors >= 2
            && !i.Panicked && !i.Fullscreen && !i.MenuOpen && !i.RecentlyReset;

        /// <summary>Seconds until the cat moves its resting spot again: 1 to 4 minutes.</summary>
        public static float NextWanderSeconds(Random rng) => 60f + (float)rng.NextDouble() * 180f;
    }
}
