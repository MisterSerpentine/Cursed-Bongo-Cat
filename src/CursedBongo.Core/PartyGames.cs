using System;
using System.Text.RegularExpressions;

namespace CursedBongo.Core
{
    /// <summary>
    /// Wire formats for the three party games, on the same hidden channel as the cues:
    ///   hot potato  cb1:HP:&lt;round&gt;:&lt;holder&gt;:&lt;hop&gt;:&lt;msLeft&gt;
    ///   hivemind    cb1:HV:&lt;event&gt;:&lt;seed&gt;
    ///   cat fight   cb1:FT:&lt;a&gt;:&lt;b&gt;:&lt;seed&gt;
    /// Everything is digits or an event name, so nothing needs escaping in the JSON around it.
    /// </summary>
    public static class PartyGames
    {
        private static readonly Regex Potato = new Regex(@"^cb1:HP:(\d{1,10}):(\d{1,20}):(\d{1,4}):(\d{1,6})\z");
        private static readonly Regex Hive = new Regex(@"^cb1:HV:([A-Za-z0-9_]{1,40}):(\d{1,10})\z");
        private static readonly Regex Fight = new Regex(@"^cb1:FT:(\d{1,20}):(\d{1,20}):(\d{1,10})\z");

        /// <summary>Longest a hot-potato round may be told to last (a hostile sender can't keep one alive).</summary>
        public const int MaxPotatoMs = 60000;

        public static bool IsPartyGame(string m) => m != null && (m.StartsWith("cb1:HP:") || m.StartsWith("cb1:HV:") || m.StartsWith("cb1:FT:"));

        public static string EncodePotato(uint round, ulong holder, int hop, int msLeft) =>
            $"cb1:HP:{round}:{holder}:{Math.Max(0, Math.Min(hop, 9999))}:{Math.Max(0, Math.Min(msLeft, MaxPotatoMs))}";

        public static bool TryDecodePotato(string m, out uint round, out ulong holder, out int hop, out int msLeft)
        {
            round = 0; holder = 0; hop = 0; msLeft = 0;
            var x = m == null ? null : Potato.Match(m);
            if (x == null || !x.Success) return false;
            return uint.TryParse(x.Groups[1].Value, out round) && ulong.TryParse(x.Groups[2].Value, out holder) && holder != 0
                && int.TryParse(x.Groups[3].Value, out hop) && int.TryParse(x.Groups[4].Value, out msLeft) && msLeft <= MaxPotatoMs;
        }

        public static string EncodeHive(string eventName, uint seed) => $"cb1:HV:{eventName}:{seed}";

        public static bool TryDecodeHive(string m, out string eventName, out uint seed)
        {
            eventName = null; seed = 0;
            var x = m == null ? null : Hive.Match(m);
            if (x == null || !x.Success || !uint.TryParse(x.Groups[2].Value, out seed)) return false;
            eventName = x.Groups[1].Value;
            return true;
        }

        public static string EncodeFight(ulong a, ulong b, uint seed) => $"cb1:FT:{a}:{b}:{seed}";

        public static bool TryDecodeFight(string m, out ulong a, out ulong b, out uint seed)
        {
            a = 0; b = 0; seed = 0;
            var x = m == null ? null : Fight.Match(m);
            if (x == null || !x.Success) return false;
            return ulong.TryParse(x.Groups[1].Value, out a) && ulong.TryParse(x.Groups[2].Value, out b) && uint.TryParse(x.Groups[3].Value, out seed)
                && a != 0 && b != 0 && a != b;
        }

        /// <summary>The same on every screen: it only depends on the message.</summary>
        public static ulong FightWinner(ulong a, ulong b, uint seed) => (Mix(seed) & 1) == 0 ? a : b;

        /// <summary>Which line of a pool every cat in a hivemind says (the same one everywhere).</summary>
        public static int Pick(uint seed, int count) => count <= 0 ? 0 : (int)(Mix(seed ^ 0x9E3779B9u) % (uint)count);

        private static uint Mix(uint x)
        {
            x ^= x >> 16; x *= 0x7feb352d; x ^= x >> 15; x *= 0x846ca68b; x ^= x >> 16;
            return x;
        }
    }

    /// <summary>One client's view of the current hot-potato round. Pure bookkeeping; times in seconds.</summary>
    public sealed class PotatoTracker
    {
        /// <summary>Longest the holder may keep it before passing (3 to 6 s), plus the slack before a round is dropped.</summary>
        public const float MaxHold = 6f, Silence = 10f;

        public bool Active { get; private set; }
        public uint Round { get; private set; }
        public ulong Holder { get; private set; }
        public int Hop { get; private set; }
        public float Deadline { get; private set; }
        private float _lastPass;

        /// <summary>Takes a pass. False (and ignored) when it's an old hop of this round.</summary>
        public bool Accept(uint round, ulong holder, int hop, int msLeft, float now)
        {
            if (Active && round == Round && hop <= Hop) return false;
            Active = true; Round = round; Holder = holder; Hop = hop;
            Deadline = now + msLeft / 1000f;
            _lastPass = now;
            return true;
        }

        public bool Exploded(float now) => Active && now >= Deadline;

        /// <summary>No pass and no KABOOM for 10 s after one was due: the holder is gone, drop it silently.</summary>
        public bool Stale(float now) => Active && now > Math.Min(_lastPass + MaxHold, Deadline) + Silence;

        public void End() { Active = false; }
    }

    /// <summary>When a cat may start a party game by itself.</summary>
    public static class PartyStarter
    {
        /// <summary>At most one party game per lobby in this long (each client goes by the last one it saw).</summary>
        public const float LobbyGapSeconds = 600f;

        public static bool MayStart(int eligibleCats, float now, float lastGameSeen) =>
            eligibleCats >= 2 && now - lastGameSeen >= LobbyGapSeconds;
    }
}
