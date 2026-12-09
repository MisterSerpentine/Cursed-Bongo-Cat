using System;
using BongoCat.Multiplayer;
using CursedBongo.Core;
using Heathen.SteamworksIntegration;
using Steamworks;
using UnityEngine;

namespace CursedBongo
{
    /// <summary>Shows effects locally and, in Private/FriendsOnly lobbies only, sends the vanilla-visible parts to the party.</summary>
    public static class PartyShare
    {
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

        private static bool Allowed()
        {
            LobbyKind kind = CurrentKind();
            if (Gate.CanShare(Plugin.ShareWithParty.Value, kind)) return true;
            if (kind != LobbyKind.None && kind != _lastBlockedLogged)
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
