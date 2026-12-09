using System;
using System.Linq;
using BongoCat;
using BongoCat.Multiplayer;
using CursedBongo.Core;
using Heathen.SteamworksIntegration;
using Steamworks;
using UnityEngine;

namespace CursedBongo
{
    /// <summary>Shows effects locally and, when sharing is on and there is a lobby, sends them to the party.</summary>
    public static class PartyShare
    {
        /// <summary>The mod-to-mod channel; null until the runner has built it.</summary>
        public static ModLink Link;

        private static readonly ShareGate Gate = new ShareGate(3f);
        private static LobbyKind _lastBlockedLogged = LobbyKind.None;

        public static void Say(GameRefs r, string text)
        {
            r.Say(text);
            Sfx.Speak(text);
            if (Allowed() && Gate.TryTakeSpeechSlot(Time.unscaledTime))
                Try(() => SteamMultiplayer.SendSpeech(text));
        }

        public static void PatEveryone()
        {
            if (!Allowed()) return;
            Try(() =>
            {
                var lobby = LobbyData.Current;
                ulong me = lobby.Me.user.id.m_SteamID;
                foreach (var member in lobby.Members)
                    if (member.user.id.m_SteamID != me) SteamMultiplayer.SendPat(member.user.id);
            });
        }

        /// <summary>Tells modded friends what this cat is doing (vanilla clients ignore it).</summary>
        public static void Cue(ModCue cue) => Link?.Send(cue);

        /// <summary>Fires one of the player's own emotes: here, and at the party. Never a consumable (snowballs).</summary>
        public static void ShowOffEmote(GameRefs r)
        {
            try
            {
                var inv = CatInventory.Instance;
                if (!inv || !r.Emotes) return;
                var owned = inv.Items.Where(i => i != null && i.IsEmote && !i.IsConsumable && i.IsOwned).ToList();
                if (owned.Count == 0) return;
                var emote = owned[UnityEngine.Random.Range(0, owned.Count)];
                r.Emotes.SpawnEmoteParticle(emote);
                if (Allowed()) SteamMultiplayer.SendEmote(emote);
            }
            catch (Exception e) { Plugin.Log.LogWarning($"CursedBongo: emote failed: {e.Message}"); }
        }

        public static bool Allowed(bool quiet = false)
        {
            LobbyKind kind = CurrentKind();
            if (kind == LobbyKind.None) return false; // no lobby: nothing to send to
            if (Gate.CanShare(Plugin.ShareWithParty.Value, kind)) return true;
            if (!quiet && kind != _lastBlockedLogged)
            {
                Plugin.Log.LogInfo($"party share blocked: {kind}");
                _lastBlockedLogged = kind;
            }
            return false;
        }

        private static LobbyKind CurrentKind()
        {
            try
            {
                if (!LobbyData.Current.IsValid) return LobbyKind.None;
                switch (LobbyData.Current.Type)
                {
                    case ELobbyType.k_ELobbyTypePrivate: return LobbyKind.Private;
                    case ELobbyType.k_ELobbyTypeFriendsOnly: return LobbyKind.FriendsOnly;
                    case ELobbyType.k_ELobbyTypePublic: return LobbyKind.Public;
                    case ELobbyType.k_ELobbyTypeInvisible: return LobbyKind.Invisible;
                    default: return LobbyKind.Public; // unknown types are treated as public: never share
                }
            }
            catch { return LobbyKind.None; }
        }

        private static void Try(Action a)
        {
            try { a(); }
            catch (Exception e) { Plugin.Log.LogWarning($"CursedBongo: party share failed: {e.Message}"); }
        }
    }
}
