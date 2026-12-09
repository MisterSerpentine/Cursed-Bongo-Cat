using System;
using BongoCat.DiscordHelper;
using HarmonyLib;

namespace CursedBongo
{
    /// <summary>
    /// The unstripped corlib that BepInEx needs (see README) breaks the game's Newtonsoft.Json.Linq.JObject
    /// ("VTable setup failed"). The game's Discord presence builds a JObject inside Steam's lobby callbacks, and
    /// that throws out of the shared OnLobbyEnterSuccess / OnLobbyChatUpdate / OnLobbyLeave delegate before the
    /// game's own handlers run: the Steam lobby is created, but the game never enters it.
    /// A finalizer swallows only that TypeLoadException, so the rest of the callback chain still runs.
    /// Cost: no Discord "in a lobby" status while the mod is installed.
    /// </summary>
    public static class DiscordLobbyPatch
    {
        private static readonly string[] Handlers = { "OnLobbyEntered", "OnLobbyChatUpdate", "OnLobbyLeave" };
        private static bool _logged;

        public static void Apply(Harmony h)
        {
            var finalizer = new HarmonyMethod(AccessTools.Method(typeof(DiscordLobbyPatch), nameof(Finalizer)));
            foreach (var name in Handlers)
            {
                var target = AccessTools.Method(typeof(DiscordMultiplayerActivity), name);
                if (target == null) { Plugin.Log.LogWarning($"discord: {name} not found, lobby fix not applied to it"); continue; }
                h.Patch(target, finalizer: finalizer);
            }
        }

        private static Exception Finalizer(Exception __exception)
        {
            if (!(__exception is TypeLoadException)) return __exception;
            if (!_logged)
            {
                _logged = true;
                Plugin.Log.LogInfo($"discord: lobby presence skipped (JSON broken by unstripped corlib): {__exception.Message}");
            }
            return null;
        }
    }
}
