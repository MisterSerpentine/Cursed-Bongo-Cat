using System;
using System.Collections;
using CursedBongo.Core;

namespace CursedBongo
{
    /// <summary>One chaos event: the director's metadata plus the coroutine that performs it.</summary>
    public sealed class CatEvent
    {
        public EventSpec Spec { get; }
        public Func<EventContext, IEnumerator> Run { get; }

        public CatEvent(EventSpec spec, Func<EventContext, IEnumerator> run) { Spec = spec; Run = run; }

        public static CatEvent Of(string name, int tier, Func<EventContext, IEnumerator> run, float weight = 1f, float cooldown = 60f,
            Needs needs = Needs.None, bool rare = false, int minSessions = 0, bool remoteSafe = false, Func<bool> ready = null) =>
            new CatEvent(new EventSpec(name, tier, weight, cooldown, needs, rare, minSessions, remoteSafe) { Ready = ready }, run);
    }
}
