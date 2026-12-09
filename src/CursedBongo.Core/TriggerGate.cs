namespace CursedBongo.Core
{
    public enum TriggerVerdict { Run, Off, NotForMe, Unknown, NotRemoteSafe, MissingAbility, Paused, Busy, Limited }

    /// <summary>Everything the receiving cat knows when a friend asks it to do a trick.</summary>
    public struct TriggerCheck
    {
        public bool FriendEffects, FriendTriggers;
        /// <summary>The SteamID the trigger is for (0 = everyone) and this player's own.</summary>
        public ulong Target, Me;
        /// <summary>The event, or null when this cat doesn't know the name.</summary>
        public EventSpec Spec;
        public Abilities Abilities;
        /// <summary>F10 pause or a fullscreen app.</summary>
        public bool Paused;
        /// <summary>This cat's own event or the F9 show is running.</summary>
        public bool Busy;
    }

    /// <summary>
    /// The receiving side of a friend's trigger: the only safety boundary, since anyone can build a sender. It never
    /// looks at the receiver's chaos level or takeover setting (the user decided that); FriendTriggers is the opt-out.
    /// </summary>
    public static class TriggerGate
    {
        /// <summary>At most one trigger per friend in this many seconds (applied by the caller after Run).</summary>
        public const float PerSenderSeconds = 15f;

        public static TriggerVerdict Decide(TriggerCheck c)
        {
            if (!c.FriendEffects || !c.FriendTriggers) return TriggerVerdict.Off;
            if (c.Target != 0 && c.Target != c.Me) return TriggerVerdict.NotForMe;
            if (c.Spec == null) return TriggerVerdict.Unknown;
            if (!c.Spec.RemoteSafe) return TriggerVerdict.NotRemoteSafe;
            if (!Director.NeedsMet(c.Spec.Needs, c.Abilities)) return TriggerVerdict.MissingAbility;
            if (c.Paused) return TriggerVerdict.Paused;
            if (c.Busy) return TriggerVerdict.Busy;
            return TriggerVerdict.Run;
        }
    }
}
