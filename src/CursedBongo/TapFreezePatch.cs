using BongoCat;
using HarmonyLib;

namespace CursedBongo
{
    /// <summary>
    /// "Bongo Cat (Not Responding)": while <see cref="Frozen"/> is set, that cat's paws ignore taps. Only the drawing
    /// and our tap listeners are skipped: the game still counts the keypresses.
    /// </summary>
    [HarmonyPatch(typeof(Cat), nameof(Cat.Tap))]
    public static class TapFreezePatch
    {
        public static Cat Frozen;

        private static bool Prefix(Cat __instance) => !Frozen || __instance != Frozen;
    }
}
