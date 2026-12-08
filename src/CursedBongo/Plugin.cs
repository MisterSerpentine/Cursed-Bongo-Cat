using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using UnityEngine;

namespace CursedBongo
{
    [BepInPlugin("com.cursedbongo.mod", "Cursed Bongo", "1.0.0")]
    public class Plugin : BaseUnityPlugin
    {
        public static ManualLogSource Log;
        public static ConfigEntry<KeyCode> Hotkey;
        public static ConfigEntry<int> ChaosLevel;
        public static ConfigEntry<bool> ShareWithParty;

        private void Awake()
        {
            Log = Logger;
            Hotkey = Config.Bind("General", "Hotkey", KeyCode.F9, "Starts (or aborts) the nuclear Possession. F1-F12 or A-Z.");
            ChaosLevel = Config.Bind("General", "ChaosLevel", 3,
                new ConfigDescription("Always-on chaos. 0 = off (F9 still works), 1 = mild, 2 = spicy, 3 = unhinged.", new AcceptableValueRange<int>(0, 3)));
            ShareWithParty = Config.Bind("General", "ShareWithParty", true, "Send speech bubbles and pats to your party. Only in Private or FriendsOnly lobbies.");

            var go = new GameObject("CursedBongoRunner");
            DontDestroyOnLoad(go);
            go.hideFlags = HideFlags.HideAndDontSave;
            go.AddComponent<CursedRunner>();

            Log.LogInfo("Cursed Bongo loaded");
        }
    }
}
