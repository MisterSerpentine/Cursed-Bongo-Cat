using System.Reflection;
using BongoCat;
using BongoCat.OSSpecific;
using HarmonyLib;
using WinWindow = global::OSSpecific.Transparency.WinTransparentWindow;

namespace CursedBongo
{
    /// <summary>
    /// The game watches its window once a second and, if it isn't exactly where the game placed it for two polls in a
    /// row, decides the user moved it: it saves the monitor under the window as the main monitor and moves it there.
    /// A stretched or hopped window is "displaced" on purpose, so while the mod has the window, it isn't.
    /// (Real display changes are still caught by the game's layout check.)
    /// </summary>
    [HarmonyPatch]
    public static class DisplacedToMonitorPatch
    {
        private static MethodBase Target => typeof(WinWindow).GetProperty("DisplacedToMonitor", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetGetMethod(true);
        private static bool Prepare() => Target != null;
        private static MethodBase TargetMethod() => Target;

        private static bool Prefix(ref int? __result)
        {
            if (!DesktopLayer.Active) return true;
            __result = null;
            return false;
        }
    }

    /// <summary>The same watch in older game builds (a bool property).</summary>
    [HarmonyPatch]
    public static class LegacyDisplacedPatch
    {
        private static MethodBase Target => typeof(WinWindow).GetProperty("IsDisplaced", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetGetMethod(true);
        private static bool Prepare() => Target != null;
        private static MethodBase TargetMethod() => Target;

        private static bool Prefix(ref bool __result)
        {
            if (!DesktopLayer.Active) return true;
            __result = false;
            return false;
        }
    }

    /// <summary>
    /// The user picked a monitor (settings dropdown, F8, the first-run picker). If the mod has the window stretched or
    /// hopped, bring it home first and replay the pick afterwards, so the game moves a normal window and saves the
    /// monitor the user actually chose.
    /// </summary>
    [HarmonyPatch(typeof(MainScreenSetting), nameof(MainScreenSetting.SetDisplay))]
    public static class SetDisplayPatch
    {
        private static bool Prefix(MainScreenSetting __instance, int index)
        {
            var desk = DesktopLayer.Instance;
            return desk == null || desk.BeforeGameSwitch(() => __instance.SetDisplay(index), true);
        }
    }

    /// <summary>Every window placement the game does (a pick above, startup, a display change) goes through here.</summary>
    [HarmonyPatch(typeof(MainScreenSetting), "SwitchScreen")]
    public static class SwitchScreenPatch
    {
        private static readonly MethodInfo SwitchScreen = AccessTools.Method(typeof(MainScreenSetting), "SwitchScreen");

        private static bool Prefix(MainScreenSetting __instance, out bool __state)
        {
            var desk = DesktopLayer.Instance;
            __state = desk == null || desk.BeforeGameSwitch(() => SwitchScreen.Invoke(__instance, null), false);
            return __state;
        }

        private static void Postfix(bool __state)
        {
            if (__state) DesktopLayer.Instance?.AfterGameSwitch();
        }
    }

    /// <summary>Keeps the game's idea of "where I placed my window" in step when the mod puts the window home.</summary>
    public static class GameWindowSync
    {
        private static readonly FieldInfo Placed = AccessTools.Field(typeof(WinWindow), "_placedBounds");
        private static bool _warned;

        public static void MarkPlaced()
        {
            try
            {
                if (!(TransparentWindow.OSInstance is WinWindow win) || Placed == null) return;
                Placed.SetValue(win, win.GetCurrentWindowBounds());
            }
            catch (System.Exception e)
            {
                if (!_warned) { _warned = true; Plugin.Log.LogWarning($"desktop: couldn't sync the game's window placement: {e.Message}"); }
            }
        }
    }
}
