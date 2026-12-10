using System.Collections.Generic;
using System.Linq;

namespace CursedBongo
{
    /// <summary>Every event the cat knows.</summary>
    public static class EventCatalog
    {
        public static IReadOnlyList<CatEvent> All { get; } =
            Tier1Events.All
                .Concat(Tier2Events.All)
                .Concat(Tier3Events.All)
                .Concat(ScreenEvents.All)
                .Concat(GaslightEvents.All)
                .Concat(WindowEvents.All)
                .Concat(MetaEvents.All)
                .Concat(RareEvents.All)
                .ToList();
    }
}
