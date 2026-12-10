using System;
using System.Collections.Generic;
using BongoCat;
using BongoCat.Multiplayer;
using CursedBongo.Core;
using DG.Tweening;
using Heathen.SteamworksIntegration;
using SteamTools;
using UnityEngine;

namespace CursedBongo
{
    /// <summary>
    /// The hidden CursedBongo channel between modded players in the same lobby (see PartyProtocol).
    /// Sending: marks this player as modded in the lobby member data, and sends possession cues.
    /// Receiving: shows a friend's possession on their cat on this screen, and lets a friend's KABOOM
    /// briefly haunt this cat. Received cues never move the mouse or windows or touch items. A friend's trigger can
    /// start one of this cat's events, but only a remote-safe one that TriggerGate approves (never a real-world trick).
    /// </summary>
    public class ModLink
    {
        private const float MarkEverySeconds = 5f;
        private const float HauntCooldownSeconds = 60f;

        private readonly GameRefs _r;
        private readonly CursedFx _fx;
        private readonly Func<bool> _busy;
        private readonly CueLimiter _inbound = new CueLimiter(8, 10f);
        private readonly CueLimiter _outbound = new CueLimiter(10, 10f);
        private readonly Dictionary<Transform, Tween> _tweens = new Dictionary<Transform, Tween>();
        private float _nextMark, _nextHaunt;
        private bool _subscribed;

        /// <summary>Party games (hot potato, hivemind, cat fight); null until the runner builds it.</summary>
        public PartyPlay Party;

        /// <summary>Runs a friend's trigger: (event name, target SteamID or 0, sender SteamID) to the gate's verdict.</summary>
        public Func<string, ulong, ulong, TriggerVerdict> Trigger;

        /// <param name="busy">True while this cat is doing its own show; haunts are skipped then.</param>
        public ModLink(GameRefs r, CursedFx fx, Func<bool> busy)
        {
            _r = r; _fx = fx; _busy = busy;
            try
            {
                Events.OnLobbyChatMsg += OnLobbyChatMsg;
                _subscribed = true;
            }
            catch (Exception e) { Plugin.Log.LogWarning($"modlink: could not listen to lobby chat, friend effects off: {e.Message}"); }
        }

        public void Dispose()
        {
            if (!_subscribed) return;
            try { Events.OnLobbyChatMsg -= OnLobbyChatMsg; } catch { }
            _subscribed = false;
        }

        /// <summary>Per frame: keeps the "I have the mod" flag in the lobby member data in sync with the settings.</summary>
        public void Tick()
        {
            float now = Time.unscaledTime;
            if (now < _nextMark) return;
            _nextMark = now + MarkEverySeconds;
            try
            {
                var lobby = LobbyData.Current;
                if (!lobby.IsValid) return;
                string want = PartyShare.Allowed(quiet: true) ? PartyProtocol.MemberValue : "";
                var me = lobby.Me;
                if (me[PartyProtocol.MemberKey] != want) me[PartyProtocol.MemberKey] = want;
                string triggers = Plugin.FriendTriggers.Value ? "1" : "0";
                if (me[PartyProtocol.TriggersMemberKey] != triggers) me[PartyProtocol.TriggersMemberKey] = triggers;
            }
            catch (Exception e) { Plugin.Log.LogWarning($"modlink: member flag failed: {e.Message}"); _nextMark = now + 60f; }
        }

        // ---------------- sending ----------------

        public void Send(ModCue cue)
        {
            try
            {
                var lobby = LobbyData.Current;
                if (!lobby.IsValid || lobby.MemberCount < 2 || !PartyShare.Allowed()) return;
                if (!_outbound.Allow(0, Time.unscaledTime)) return;
                lobby.SendChatMessage(PartyProtocol.ToJson(PartyProtocol.Channel, PartyProtocol.Encode(cue)));
            }
            catch (Exception e) { Plugin.Log.LogWarning($"modlink: send {cue} failed: {e.Message}"); }
        }

        /// <summary>Sends one of this mod's own messages (party games). Ships in every build.</summary>
        public bool SendRaw(string message)
        {
            try
            {
                var lobby = LobbyData.Current;
                if (!lobby.IsValid || lobby.MemberCount < 2 || !PartyShare.Allowed()) return false;
                if (!_outbound.Allow(0, Time.unscaledTime)) return false;
                lobby.SendChatMessage(PartyProtocol.ToJson(PartyProtocol.Channel, message));
                return true;
            }
            catch (Exception e) { Plugin.Log.LogWarning($"modlink: send failed: {e.Message}"); return false; }
        }

        // ---------------- receiving ----------------

        private void OnLobbyChatMsg(LobbyChatMsg msg)
        {
            try
            {
                if (!Plugin.FriendEffects.Value) return;
                var lobby = LobbyData.Current;
                if (!lobby.IsValid || msg.lobby != lobby || msg.data == null || msg.data.Length > 512) return;
                if (!PartyProtocol.TryReadLobbyMessage(msg.ToString(), out int channel, out string message) || channel != PartyProtocol.Channel) return;

                ulong sender = msg.sender.id.m_SteamID;
                if (sender == lobby.Me.user.id.m_SteamID || !lobby.IsAMember(msg.sender)) return;
                if (LobbyMemberData.Get(lobby, msg.sender)[PartyProtocol.MemberKey] != PartyProtocol.MemberValue) return;
                // Party games have their own limits (PartyPlay), not the trigger/cue ones.
                if (PartyGames.IsPartyGame(message)) { Party?.Receive(message, sender); return; }
                if (!_inbound.Allow(sender, Time.unscaledTime)) return;

                MultiplayerLobbyReferences.GameplayInstances.TryGetValue(msg.sender, out var inst);
                Dispatch(message, sender, inst && !inst.IsHidden && inst.cat ? inst.cat.transform : null);
            }
            catch (Exception e) { Plugin.Log.LogWarning($"modlink: bad cue: {e.Message}"); }
        }

        /// <summary>A validated message from a modded friend: a trigger or a possession cue.</summary>
        private void Dispatch(string message, ulong sender, Transform friendCat)
        {
            if (PartyProtocol.TryDecodeTrigger(message, out string name, out ulong target))
            {
                var verdict = Trigger?.Invoke(name, target, sender) ?? TriggerVerdict.Off;
                LastTrigger = $"{name}: {verdict}";
                Plugin.Log.LogInfo($"modlink: trigger {name} -> {verdict}"); // never who sent it
                return;
            }
            if (PartyProtocol.TryDecode(message, out ModCue cue)) Apply(cue, friendCat);
        }

#if DEVMENU
        /// <summary>Dev: asks modded friends' cats (one, or 0 = everyone) to run an event. Their copy decides.</summary>
        public void SendTrigger(string eventName, ulong target)
        {
            try
            {
                var lobby = LobbyData.Current;
                if (!lobby.IsValid || lobby.MemberCount < 2 || !PartyShare.Allowed()) { LastSend = "not in a lobby you can share to"; return; }
                if (!_outbound.Allow(0, Time.unscaledTime)) { LastSend = "slow down (send limit)"; return; }
                lobby.SendChatMessage(PartyProtocol.ToJson(PartyProtocol.Channel, PartyProtocol.EncodeTrigger(eventName, target)));
                LastSend = $"sent {eventName} to {(target == 0 ? "everyone" : target.ToString())}";
            }
            catch (Exception e) { LastSend = "failed: " + e.Message; Plugin.Log.LogWarning($"modlink: send trigger failed: {e.Message}"); }
        }

        public string LastSend { get; private set; } = "";

        /// <summary>Dev: pretends a modded friend (fake id) sent this message, through the real dispatch.</summary>
        public void SimulateReceive(string message, ulong fakeSender = 1)
        {
            Plugin.Log.LogInfo($"dev: simulated {message}");
            Dispatch(message, fakeSender, null);
        }
#endif

        /// <summary>The last trigger received and what happened to it (shown in the dev menu).</summary>
        public string LastTrigger { get; private set; } = "none yet";

        /// <param name="friendCat">The sender's cat on this screen, or null when it's hidden or gone.</param>
        private void Apply(ModCue cue, Transform friendCat)
        {
            switch (cue)
            {
                case ModCue.Possessed:
                    Punch(friendCat, 0.6f); Shake(friendCat, 14f, 1.5f); Sfx.Play(SoundSynth.Riser, 0.5f, 2f);
                    break;
                case ModCue.Frenzy:
                    Spin(friendCat, 1f, 3); Sfx.Play(SoundSynth.Boing, 0.6f, 2f);
                    break;
                case ModCue.Swarm:
                    Shake(friendCat, 20f, 2f); Sfx.Play(SoundSynth.Laugh, 0.5f, 2f);
                    break;
                case ModCue.Climax:
                    Punch(friendCat, 1.2f); Spin(friendCat, 2f, 4); Sfx.Play(SoundSynth.Riser, 0.6f, 2f);
                    break;
                case ModCue.Boom:
                    Punch(friendCat, 1.5f); Shake(friendCat, 30f, 1f); Sfx.Play(SoundSynth.Boom, 0.6f, 2f);
                    Haunt();
                    break;
                case ModCue.Rage:
                    Punch(friendCat, 0.4f); Shake(friendCat, 10f, 0.6f);
                    break;
                case ModCue.Haunt:
                    Haunt();
                    break;
                case ModCue.Calm:
                    break;
            }
        }

        /// <summary>The friend's curse spills over onto this cat for a moment. Local only, never re-shared.</summary>
        private void Haunt()
        {
            float now = Time.unscaledTime;
            if (!Plugin.FriendEffects.Value || now < _nextHaunt || (_busy != null && _busy())) return;
            _nextHaunt = now + HauntCooldownSeconds;
            _fx.Punch(0.6f);
            _fx.Shake(12f, 0.8f);
            _r.Say(Lines.Haunted.Next());
            Sfx.Play(SoundSynth.Boo, 0.8f, 0f);
        }

        // Tweens on a friend's cat complete the previous one first, so position/scale/rotation never drift.
        private void Punch(Transform t, float strength)
        {
            if (!t) return;
            Run(t, () => t.DOPunchScale(new Vector3(strength, strength, 0f), 0.35f, 8, 0.5f));
        }

        private void Shake(Transform t, float strength, float seconds)
        {
            if (!t) return;
            Run(t, () => t.DOShakePosition(seconds, new Vector3(strength, strength, 0f), 30, 90f, false, true));
        }

        private void Spin(Transform t, float seconds, int turns)
        {
            if (!t) return;
            Run(t, () => t.DOLocalRotate(new Vector3(0, 0, 360f * turns), seconds, RotateMode.LocalAxisAdd).SetEase(Ease.InOutQuad));
        }

        private void Run(Transform t, Func<Tween> start)
        {
            if (_tweens.TryGetValue(t, out var old) && old != null && old.IsActive()) old.Complete();
            if (_tweens.Count > 32) _tweens.Clear(); // cats come and go with the lobby; don't keep dead ones
            _tweens[t] = start();
            OnDemandRenderHelper.Instance?.ResumeRenderingForDuration(3f);
        }
    }
}
