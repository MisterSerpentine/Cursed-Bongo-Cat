using BongoCat;
using HarmonyLib;

namespace CursedBongo
{
    /// <summary>The game drags the cat back on-screen every second. While the cat is loose, it doesn't.</summary>
    [HarmonyPatch(typeof(Draggable), nameof(Draggable.OutOfBoundsFix))]
    public static class OutOfBoundsPatch
    {
        private static bool Prefix(ref bool __result)
        {
            if (!DesktopLayer.Active) return true;
            __result = false;
            return false;
        }
    }

    /// <summary>The game saves the cat's position relative to its window. Never save it while the window is stretched or hopped.</summary>
    [HarmonyPatch(typeof(MainCat), "RecordPosition")]
    public static class RecordPositionPatch
    {
        private static bool Prefix() => !DesktopLayer.Active;
    }

    /// <summary>F1 (the game's reset) centres the cat on its window: bring the window home first.</summary>
    [HarmonyPatch(typeof(MainCat), nameof(MainCat.Reset))]
    public static class ResetPatch
    {
        private static void Prefix() => RoamController.OnReset();
    }

    /// <summary>Quitting mid-event: put the window home first, so the game's quit-time save is correct.</summary>
    [HarmonyPatch(typeof(MainCat), nameof(MainCat.OnApplicationQuit))]
    public static class QuitPatch
    {
        private static void Prefix() => DesktopLayer.Instance?.ReturnHomeNow();
    }
}
