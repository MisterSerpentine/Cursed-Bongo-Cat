using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using CursedBongo.Core;
using HarmonyLib;
using UnityEngine;

namespace CursedBongo
{
    [BepInPlugin("com.cursedbongo.mod", "Cursed Bongo", "3.0.0")]
    public class Plugin : BaseUnityPlugin
    {
        public static ManualLogSource Log;
        public static ConfigFile Cfg;
        public static ConfigEntry<KeyCode> Hotkey;
        public static ConfigEntry<int> ChaosLevel;

        /// <summary>Dev menu only: a chaos level for this session that ignores the config (-1 = use the config).</summary>
        public static int DevLevelOverride = -1;

        /// <summary>The chaos level in effect right now. Everything reads the level through this.</summary>
        public static ChaosProfile Chaos => ChaosProfile.For(DevLevelOverride >= 0 ? DevLevelOverride : ChaosLevel.Value);
        public static ConfigEntry<bool> ShareWithParty;
        public static ConfigEntry<bool> FriendEffects;
        public static ConfigEntry<bool> FriendTriggers;
        public static ConfigEntry<bool> AutoOpenChests;
        public static ConfigEntry<bool> Takeover;
        public static ConfigEntry<MultiMonitorMode> MultiMonitor;
        public static ConfigEntry<bool> RealWorldTricks;
        public static ConfigEntry<KeyCode> PanicKey;
        public static ConfigEntry<string> DebugEvent;
        public static ConfigEntry<bool> Sounds;
        public static ConfigEntry<float> Volume;
        public static ConfigEntry<bool> Babble;
        public static ConfigEntry<VoiceMode> Voice;

        private void Awake()
        {
            Log = Logger;
            Cfg = Config;
            Hotkey = Config.Bind("General", "Hotkey", KeyCode.F9, "Starts (or aborts) the nuclear Possession. F1-F12 or A-Z.");
            ChaosLevel = Config.Bind("General", "ChaosLevel", 3,
                new ConfigDescription("Always-on chaos. 0 = off (F9 still works), 1 = mild, 2 = spicy, 3 = unhinged, 4 = feral, 5 = possessed.",
                    new AcceptableValueRange<int>(0, ChaosProfile.MaxLevel)));
            ShareWithParty = Config.Bind("General", "ShareWithParty", true, "Send speech bubbles, pats, emotes and possession cues to your lobby.");
            FriendEffects = Config.Bind("General", "FriendEffects", true,
                "Show what friends who also have the mod are doing: their possessed cat shakes and spins on your screen, and their KABOOM can briefly haunt your cat. Never moves your mouse or windows.");
            FriendTriggers = Config.Bind("General", "FriendTriggers", true,
                "Let friends with the mod trigger events on your cat. Only cat and in-game tricks, never your mouse, windows or desktop.");
            AutoOpenChests = Config.Bind("General", "AutoOpenChests", false,
                "Open the cosmetic and emote chests as soon as they are ready, spending pets like a click would. Off by default: automating chests may break the game's rules.");

            Takeover = Config.Bind("Takeover", "Takeover", true, "The cat acts on its own: escapes, hops, fakes, real tricks. Off = v1 behaviour.");
            MultiMonitor = Config.Bind("Takeover", "MultiMonitor", MultiMonitorMode.Auto,
                "Auto = the cat lives across all monitors (falls back to hopping), EventsOnly = only leaves its monitor during events, HopOnly = only hop between monitors, Off = stay on one monitor.");
            RealWorldTricks = Config.Bind("Takeover", "RealWorldTricks", true, "Let the cat move your mouse, shove windows around (put back after) and open Notepad.");
            PanicKey = Config.Bind("Takeover", "PanicKey", KeyCode.F10, "Stops the current event and pauses the cat for 10 minutes. F1-F12 or A-Z.");
            Sounds = Config.Bind("Sound", "Sounds", true, "The cat makes (synthesized) noises. Local only, never sent to the party.");
            Volume = Config.Bind("Sound", "Volume", 0.6f, new ConfigDescription("Volume of the cat's noises.", new AcceptableValueRange<float>(0f, 1f)));
            Babble = Config.Bind("Sound", "Babble", true, "Old setting, replaced by Voice. Leave it on.");
            Voice = Config.Bind("Sound", "Voice", VoiceMode.Mixed,
                "How the cat sounds when it talks. Babble = gibberish, Speech = the Windows voice reads its lines, Mixed = about 1 in 4 lines spoken, Off = silent. Local only.");
            var (voiceMode, babble) = VoiceRules.Migrate(Babble.Value, Voice.Value);
            Voice.Value = voiceMode; Babble.Value = babble;
            DebugEvent = Config.Bind("Takeover", "DebugEvent", "", "Testing: force this event name every ~5 s. Leave empty.");

            // One at a time: a game update that renames one method must not take the others down with it.
            var harmony = new Harmony("com.cursedbongo.mod");
            var patched = new System.Collections.Generic.List<string>();
            foreach (var patch in new[]
            {
                typeof(OutOfBoundsPatch), typeof(RecordPositionPatch), typeof(QuitPatch), typeof(ResetPatch),
                typeof(DisplacedToMonitorPatch), typeof(LegacyDisplacedPatch), typeof(SetDisplayPatch), typeof(SwitchScreenPatch),
                typeof(TapFreezePatch),
            })
            {
                try { if (harmony.CreateClassProcessor(patch).Patch()?.Count > 0) patched.Add(patch.Name); }
                catch (System.Exception e) { Log.LogError($"harmony: {patch.Name} failed, the cat may get pulled back on-screen: {e}"); }
            }
            Log.LogInfo("harmony: patched " + string.Join(", ", patched));

            try
            {
                DiscordLobbyPatch.Apply(new Harmony("com.cursedbongo.mod"));
                Log.LogInfo("harmony: patched Discord lobby handlers");
            }
            catch (System.Exception e) { Log.LogError($"harmony: Discord lobby patch failed, creating/joining lobbies may not work: {e}"); }

            var go = new GameObject("CursedBongoRunner");
            DontDestroyOnLoad(go);
            go.hideFlags = HideFlags.HideAndDontSave;
            go.AddComponent<CursedRunner>();

            Log.LogInfo("Cursed Bongo loaded");
        }
    }
}
