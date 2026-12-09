using System.Collections.Generic;

namespace CursedBongo
{
    /// <summary>
    /// Who needs the window to take clicks on our UI. The game only stops click-through over UI while its cursor
    /// is "visible" and Gaming Mode is off; ForceInteractive overrides that. Clicks off our UI still pass through.
    /// Several owners (the dev menu, a clickable fake) can hold it at once.
    /// </summary>
    public static class Interactive
    {
        private static readonly HashSet<object> Owners = new HashSet<object>();

        public static void Hold(object owner) { if (owner != null && Owners.Add(owner)) Apply(); }
        public static void Release(object owner) { if (owner != null && Owners.Remove(owner)) Apply(); }

        private static void Apply()
        {
            try { BongoCat.OSSpecific.TransparentWindow.ForceInteractive = Owners.Count > 0; }
            catch (System.Exception e) { Plugin.Log.LogWarning($"interactive: couldn't set ForceInteractive: {e.Message}"); }
        }
    }
}
