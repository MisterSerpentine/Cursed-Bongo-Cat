using System;

namespace CursedBongo.Core
{
    /// <summary>Typing speed (exponentially decayed taps/second) plus time since the last tap.</summary>
    public class RageMeter
    {
        private readonly float _decayPerSecond;
        private float _energy;

        public RageMeter(float halfLifeSeconds) => _decayPerSecond = (float)(Math.Log(2) / halfLifeSeconds);

        /// <summary>Approximate taps per second, smoothed.</summary>
        public float TapsPerSecond => _energy * _decayPerSecond;

        public float SecondsSinceTap { get; private set; }

        public void AddTaps(int n)
        {
            _energy += n;
            SecondsSinceTap = 0f;
        }

        public void Tick(float dt)
        {
            _energy *= (float)Math.Exp(-_decayPerSecond * dt);
            SecondsSinceTap += dt;
        }
    }

    /// <summary>Random line picker that never says the same thing twice in a row.</summary>
    public class LinePool
    {
        private readonly string[] _lines;
        private readonly Random _rng;
        private int _last = -1;

        public LinePool(string[] lines, Random rng) { _lines = lines; _rng = rng; }

        public string Next()
        {
            if (_lines.Length == 1) return _lines[0];
            int i;
            do i = _rng.Next(_lines.Length); while (i == _last);
            _last = i;
            return _lines[i];
        }
    }

    public static class AppRoast
    {
        /// <summary>Maps a foreground process name to a roast category, or null if we have nothing to say.</summary>
        public static string Category(string processName)
        {
            if (string.IsNullOrEmpty(processName)) return null;
            switch (processName.ToLowerInvariant())
            {
                case "discord": case "discordptb": case "discordcanary": return "discord";
                case "chrome": case "firefox": case "msedge": case "opera": case "brave": case "vivaldi": return "browser";
                case "code": case "devenv": case "rider64": case "idea64": case "cursor": return "code";
                case "steam": case "steamwebhelper": return "steam";
                case "spotify": return "spotify";
                case "winword": case "excel": case "powerpnt": return "office";
                case "obs64": case "obs": return "obs";
                default: return null;
            }
        }
    }
}
