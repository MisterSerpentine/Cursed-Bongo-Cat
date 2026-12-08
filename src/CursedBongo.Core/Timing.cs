using System;

namespace CursedBongo.Core
{
    public enum Act { Ramp, Frenzy, Swarm, Climax, Implode, Boom, Aftermath, Done }

    /// <summary>The ~2 minute nuclear Possession.</summary>
    public static class ShowTimeline
    {
        public const float TotalSeconds = 120f;

        // Start time of each act, indexed by (int)Act.
        private static readonly float[] Starts = { 0f, 15f, 45f, 70f, 100f, 106f, 110f, 120f };

        public static Act ActAt(float seconds)
        {
            for (int i = Starts.Length - 1; i > 0; i--)
                if (seconds >= Starts[i]) return (Act)i;
            return Act.Ramp;
        }

        public static float ActStart(Act act) => Starts[(int)act];

        public static float Progress(Act act, float seconds)
        {
            if (act == Act.Done) return seconds >= TotalSeconds ? 1f : 0f;
            float start = Starts[(int)act], end = Starts[(int)act + 1];
            float p = (seconds - start) / (end - start);
            return p < 0f ? 0f : p > 1f ? 1f : p;
        }
    }

    public class AmbushScheduler
    {
        private readonly float _min, _max;
        private readonly Random _rng;

        public float SecondsUntilNext { get; private set; }

        public AmbushScheduler(float minSeconds, float maxSeconds, Random rng)
        {
            float lo = Math.Min(minSeconds, maxSeconds), hi = Math.Max(minSeconds, maxSeconds);
            _min = Math.Max(10f, lo);
            _max = Math.Max(_min, hi);
            _rng = rng;
            Arm();
        }

        private void Arm() => SecondsUntilNext = _min + (float)_rng.NextDouble() * (_max - _min);

        public bool Tick(float deltaSeconds, bool busy)
        {
            SecondsUntilNext -= deltaSeconds;
            if (SecondsUntilNext > 0f) return false;
            Arm();
            return !busy;
        }
    }

    public class HotkeyEdge
    {
        private bool _wasDown;

        public bool Update(bool isDown)
        {
            bool fired = isDown && !_wasDown;
            _wasDown = isDown;
            return fired;
        }
    }

    public enum LobbyKind { None, Private, FriendsOnly, Public, Invisible }

    public class ShareGate
    {
        private readonly float _cooldown;
        private float _nextAllowed = float.NegativeInfinity;

        public ShareGate(float speechCooldownSeconds) => _cooldown = speechCooldownSeconds;

        public bool CanShare(bool enabled, LobbyKind kind) =>
            enabled && (kind == LobbyKind.Private || kind == LobbyKind.FriendsOnly);

        public bool TryTakeSpeechSlot(float nowSeconds)
        {
            if (nowSeconds < _nextAllowed) return false;
            _nextAllowed = nowSeconds + _cooldown;
            return true;
        }
    }
}
