using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace CursedBongo.Core
{
    /// <summary>What a modded cat tells other modded cats. Vanilla clients never see these.</summary>
    public enum ModCue { Possessed, Frenzy, Swarm, Climax, Boom, Calm, Rage, Haunt }

    /// <summary>
    /// Mod-to-mod messages ride the game's lobby chat as {"Channel":42,"Message":"cb1:&lt;cue&gt;"}.
    /// The game's own handler switches on the channel with no default case, so vanilla clients drop channel 42.
    /// </summary>
    public static class PartyProtocol
    {
        public const int Channel = 42;
        /// <summary>Lobby member data key a modded client sets, so others know it can receive cues.</summary>
        public const string MemberKey = "cursedbongo";
        public const string MemberValue = "1";
        private const string Prefix = "cb1:";

        private static readonly Regex ChannelField = new Regex("\"Channel\"\\s*:\\s*(\\d{1,6})");
        private static readonly Regex MessageField = new Regex("\"Message\"\\s*:\\s*\"([^\"\\\\]*)\"");

        public static string Encode(ModCue cue) => Prefix + cue;

        public static bool TryDecode(string message, out ModCue cue)
        {
            cue = default;
            if (message == null || !message.StartsWith(Prefix, StringComparison.Ordinal)) return false;
            string name = message.Substring(Prefix.Length);
            foreach (ModCue c in Enum.GetValues(typeof(ModCue)))
                if (c.ToString() == name) { cue = c; return true; }
            return false;
        }

        /// <summary>Only for messages this mod builds: cue names and digits, nothing that needs escaping.</summary>
        public static string ToJson(int channel, string message) => "{\"Channel\":" + channel + ",\"Message\":\"" + message + "\"}";

        public static bool TryReadLobbyMessage(string json, out int channel, out string message)
        {
            channel = 0; message = null;
            if (json == null) return false;
            var c = ChannelField.Match(json);
            var m = MessageField.Match(json);
            if (!c.Success || !m.Success || !int.TryParse(c.Groups[1].Value, out channel)) return false;
            message = m.Groups[1].Value;
            return true;
        }
    }

    /// <summary>At most N events per sender within a sliding window.</summary>
    public class CueLimiter
    {
        private readonly int _max;
        private readonly float _window;
        private readonly Dictionary<ulong, Queue<float>> _seen = new Dictionary<ulong, Queue<float>>();

        public CueLimiter(int max, float windowSeconds) { _max = max; _window = windowSeconds; }

        public bool Allow(ulong sender, float now)
        {
            if (!_seen.TryGetValue(sender, out var q)) _seen[sender] = q = new Queue<float>();
            while (q.Count > 0 && now - q.Peek() >= _window) q.Dequeue();
            if (q.Count >= _max) return false;
            q.Enqueue(now);
            return true;
        }
    }

    /// <summary>Decides when to auto-open a chest: ready for a grace period, and not right after the last attempt.</summary>
    public class ChestTimer
    {
        private readonly float _grace, _cooldown;
        private float _readySince = float.NaN;
        private float _nextAttempt = float.NegativeInfinity;

        public ChestTimer(float graceSeconds, float cooldownSeconds) { _grace = graceSeconds; _cooldown = cooldownSeconds; }

        public bool ShouldOpen(bool canOpen, float now)
        {
            if (!canOpen) { _readySince = float.NaN; return false; }
            if (float.IsNaN(_readySince)) _readySince = now;
            if (now - _readySince < _grace || now < _nextAttempt) return false;
            _nextAttempt = now + _cooldown;
            return true;
        }
    }
}
