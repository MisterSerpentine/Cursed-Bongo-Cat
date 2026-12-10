using System;
using System.Collections.Generic;

namespace CursedBongo.Core
{
    public enum Mood { Content, Sleepy, Curious, Playful, Mischievous, Needy, Grumpy }

    /// <summary>
    /// The cat's inner life: energy that follows the clock and gets spent, a mood that changes with what you do, and
    /// an urge to act that builds up at a mood-dependent speed. The takeover acts when the urge is full, instead of on
    /// a fixed timer, so the cat naps, gets hyper in bursts, pesters you when ignored and sulks after F10.
    /// It only ever sees counts and times, never what you type.
    /// </summary>
    public sealed class CatMind
    {
        public const float ReturnAfterSeconds = 90f;
        public const float NeedyAfterSeconds = 120f;

        private readonly Random _rng;
        private readonly RageMeter _typing = new RageMeter(4f);
        private readonly Queue<string> _lines = new Queue<string>();
        private float _now, _moodUntil, _threshold = 1f, _typingFor, _wokenFor;
        private string _lastApp;
        private float _appSince;

        public Mood Mood { get; private set; } = Mood.Content;
        public float Energy { get; private set; }
        public float Urge { get; private set; }
        public float Threshold => _threshold;
        /// <summary>Smoothed taps per second (slow: how busy you are, not how fast).</summary>
        public float Activity => _typing.TapsPerSecond;
        public float SecondsSinceTap => _typing.SecondsSinceTap;
        public float MoodLeft => Math.Max(0f, _moodUntil - _now);

        public CatMind(Random rng, float hour)
        {
            _rng = rng;
            Energy = TargetEnergy(hour);
            _threshold = NewThreshold();
            _moodUntil = 30f + Rand(0f, 60f);
            // Typing counts from the start; the first "you're back" needs real time away.
            _typing.AddTaps(0);
        }

        /// <summary>0.2 around 5 am up to 0.9 around 5 pm.</summary>
        public static float TargetEnergy(float hour) =>
            0.55f + 0.35f * (float)Math.Cos((hour - 17f) / 24f * 2.0 * Math.PI);

        /// <summary>How fast the urge fills, relative to the level's average gap.</summary>
        public static float UrgeRate(Mood m, float energy, float secondsSinceTap)
        {
            switch (m)
            {
                case Mood.Sleepy: return 0.2f;
                case Mood.Grumpy: return 0.35f; // sulking: quiet, then revenge
                case Mood.Curious: return 1.2f;
                case Mood.Playful: return 1.1f + energy;
                case Mood.Mischievous: return 1.4f;
                case Mood.Needy: return 1f + Math.Min(1.5f, Math.Max(0f, secondsSinceTap - NeedyAfterSeconds) / 300f);
                default: return 0.8f;
            }
        }

        // ---------------- inputs ----------------

        /// <summary>You pressed something (never the cat's own taps during a trick).</summary>
        public void Tap(int n)
        {
            bool away = _now > 10f && _typing.SecondsSinceTap > ReturnAfterSeconds;
            _typing.AddTaps(Math.Max(1, n));
            if (!away) return;
            if (Mood == Mood.Needy) { Say(Pick(MoodLines.Returned)); SetMood(Mood.Playful, 60f, 120f, false); Urge = Math.Max(Urge, 0.7f); }
            else if (Mood != Mood.Sleepy && Mood != Mood.Grumpy) { if (Chance(0.5f)) Say(Pick(MoodLines.Returned)); Urge = Math.Max(Urge, 0.5f); }
        }

        /// <summary>The foreground app changed (process name only).</summary>
        public void ForegroundApp(string app)
        {
            if (string.IsNullOrEmpty(app) || app == _lastApp) return;
            bool first = _lastApp == null;
            _lastApp = app;
            float since = _now - _appSince;
            _appSince = _now;
            if (first || since < 5f) return;
            if (Mood == Mood.Content && Chance(0.3f)) SetMood(Mood.Curious, 40f, 90f, true);
            if (Mood == Mood.Curious) Urge += 0.15f;
        }

        /// <summary>F10: sulk through the pause and a while after, then get even.</summary>
        public void Panicked(float pauseSeconds)
        {
            SetMood(Mood.Grumpy, pauseSeconds + 120f, pauseSeconds + 240f, false);
            Urge = 0f;
        }

        /// <summary>The cat did a trick of its own.</summary>
        public void Acted()
        {
            Energy = Clamp01(Energy - 0.03f);
            _threshold = NewThreshold();
            switch (Mood)
            {
                case Mood.Playful: Urge = Chance(0.55f) ? Rand(0.5f, 0.8f) : 0f; break; // bursts
                case Mood.Mischievous: Urge = Chance(0.3f) ? 0.5f : 0f; break;
                case Mood.Sleepy: Urge = -0.5f; break;
                default: Urge = Rand(0f, 0.15f); break;
            }
        }

        // ---------------- time ----------------

        /// <param name="meanGap">The level's average seconds between tricks.</param>
        /// <param name="frozen">A trick is running or the cat is paused: no urge builds up.</param>
        public void Tick(float dt, float hour, float meanGap, bool frozen)
        {
            _now += dt;
            _typing.Tick(dt);
            float act = Activity;
            _typingFor = act > 1.5f ? _typingFor + dt : Math.Max(0f, _typingFor - 2f * dt);

            // Energy drifts toward the clock (a nap recharges it) and your typing keeps it up a little.
            float target = Mood == Mood.Sleepy ? 1f : TargetEnergy(hour);
            float rate = Mood == Mood.Sleepy ? 1f / 400f : 1f / 900f;
            Energy = Clamp01(Energy + (target - Energy) * Math.Min(1f, rate * dt) + Math.Min(act, 5f) * 0.0002f * dt);

            if (Mood == Mood.Sleepy)
            {
                // Lots of typing wakes it up, and it's not happy about it.
                _wokenFor = act > 3f ? _wokenFor + dt : 0f;
                if (_wokenFor > 8f) { Say(Pick(MoodLines.Woken)); SetMood(Mood.Grumpy, 60f, 120f, false); _wokenFor = 0f; }
                else if (Energy > 0.75f && _now >= _moodUntil) { Say(Pick(MoodLines.WakeUp)); SetMood(Mood.Playful, 60f, 150f, false); Urge = 0.6f; }
            }

            if (!frozen) Urge += dt / Math.Max(5f, meanGap) * UrgeRate(Mood, Energy, SecondsSinceTap);

            if (_now >= _moodUntil)
            {
                if (Mood == Mood.Grumpy)
                {
                    // Revenge.
                    Say(Pick(MoodLines.Revenge));
                    SetMood(Mood.Mischievous, 90f, 180f, false);
                    Urge = Math.Max(Urge, 0.85f);
                }
                else if (Mood != Mood.Sleepy || Energy > 0.6f) SetMood(ChooseMood(), 60f, 240f, true);
                else _moodUntil = _now + 60f;
            }
            else if (Mood != Mood.Needy && Mood != Mood.Sleepy && Mood != Mood.Grumpy && SecondsSinceTap > NeedyAfterSeconds + 60f && Chance(dt / 60f))
                SetMood(Energy < 0.3f ? Mood.Sleepy : Mood.Needy, 120f, 300f, true);
        }

        public bool WantsToAct => Urge >= _threshold;

        /// <summary>Seconds until the urge is full at this rate (for the dev menu).</summary>
        public float SecondsToAct(float meanGap)
        {
            float r = UrgeRate(Mood, Energy, SecondsSinceTap) / Math.Max(5f, meanGap);
            return r <= 0f ? float.PositiveInfinity : Math.Max(0f, (_threshold - Urge) / r);
        }

        /// <summary>Something the cat wants to say about its mood, or null.</summary>
        public string TakeLine() => _lines.Count > 0 ? _lines.Dequeue() : null;

        /// <summary>A mood-flavoured idle remark, or null to say something generic.</summary>
        public string Chatter() => Chance(0.5f) ? Pick(MoodLines.Chatter(Mood)) : null;

        /// <summary>Said just before a trick, sometimes: the cat announces it's up to something.</summary>
        public string Intent() => Chance(0.35f) ? Pick(MoodLines.Intent(Mood)) : null;

        /// <summary>Multiplier on the gap between idle remarks.</summary>
        public float ChatterScale => Mood == Mood.Sleepy ? 2.5f : Mood == Mood.Grumpy ? 1.8f : Mood == Mood.Needy ? 0.6f : 1f;

        /// <summary>How much this mood fancies an event (1 = no opinion).</summary>
        public float Bias(string eventName) => MoodTastes.Likes(Mood, eventName) ? 5f : 1f;

        // ---------------- dev ----------------

        public void DevSetMood(Mood m) => SetMood(m, 120f, 120f, true);
        public void DevSetEnergy(float e) => Energy = Clamp01(e);
        public void DevFillUrge() => Urge = _threshold;

        // ---------------- internals ----------------

        private Mood ChooseMood()
        {
            float idle = SecondsSinceTap, act = Activity;
            var w = new Dictionary<Mood, float>
            {
                [Mood.Content] = 1.5f,
                [Mood.Curious] = 1f,
                [Mood.Playful] = Energy > 0.5f ? 2.5f * Energy : 0.3f,
                [Mood.Sleepy] = Energy < 0.35f ? 4f * (0.35f - Energy) / 0.35f + (idle > 60f ? 1f : 0f) : 0f,
                [Mood.Needy] = idle > NeedyAfterSeconds ? 2f : 0f,
                [Mood.Mischievous] = act > 1.5f && _typingFor > 45f ? 2f : 0.4f,
            };
            w.Remove(Mood); // a change of mood, not more of the same
            float total = 0f;
            foreach (var v in w.Values) total += v;
            float r = (float)_rng.NextDouble() * total;
            foreach (var kv in w) { r -= kv.Value; if (r <= 0f && kv.Value > 0f) return kv.Key; }
            return Mood.Content;
        }

        private void SetMood(Mood m, float min, float max, bool announce)
        {
            bool changed = m != Mood;
            Mood = m;
            _moodUntil = _now + Rand(min, max);
            if (changed && announce && Chance(0.6f)) Say(Pick(MoodLines.Enter(m)));
        }

        private void Say(string line)
        {
            if (string.IsNullOrEmpty(line)) return;
            if (_lines.Count >= 2) _lines.Dequeue();
            _lines.Enqueue(line);
        }

        private float NewThreshold() => Rand(0.7f, 1.3f);
        private float Rand(float a, float b) => a + (float)_rng.NextDouble() * (b - a);
        private bool Chance(float p) => _rng.NextDouble() < p;
        private string Pick(string[] a) => a == null || a.Length == 0 ? null : a[_rng.Next(a.Length)];
        private static float Clamp01(float v) => Math.Min(1f, Math.Max(0f, v));
    }

    /// <summary>Which tricks each mood reaches for. Events not listed are fine in any mood, just not preferred.</summary>
    public static class MoodTastes
    {
        private static readonly Dictionary<Mood, HashSet<string>> Tastes = new Dictionary<Mood, HashSet<string>>
        {
            [Mood.Sleepy] = Set("Stare", "Pancake", "LongCat", "Melt", "Whisper", "FatCat", "TheCatLeaves", "Peek"),
            [Mood.Curious] = Set("Peek", "Stare", "Peekaboo", "WindowBully", "Platformer", "CaretSitter", "Mimic", "Teleport", "MemoryCallback", "Escape"),
            [Mood.Playful] = Set("Hopscotch", "Platformer", "Conga", "DrumSolo", "Rainbow", "CatRain", "Mitosis", "Egg", "SpinOut", "CloneBurst",
                "Gravity", "PartyGame", "Hiccup", "Tiny", "Giant", "CloneEveryMonitor"),
            [Mood.Mischievous] = Set("CursorKidnap", "FakeCursor", "CaretSitter", "Captcha", "NotResponding", "ErrorPopup", "FakeUpdate", "WrongClock",
                "WindowBully", "WrongCat", "CursorPossession", "Toasts", "ProgressBar", "Hacker", "Fart", "Sneeze"),
            [Mood.Needy] = Set("Peek", "Stare", "Whisper", "Toasts", "Diary", "NotepadLetter", "TheCatLeaves", "Peekaboo", "FakeDeath", "CursorKidnap",
                "MemoryCallback"),
            [Mood.Grumpy] = Set("Ransom", "BSOD", "Shatter", "Eaten", "WindowConga", "Flicker", "ErrorPopup", "Vibrate", "UpsideDown", "Flip"),
        };

        public static bool Likes(Mood m, string eventName) => Tastes.TryGetValue(m, out var s) && s.Contains(eventName);

        private static HashSet<string> Set(params string[] names) => new HashSet<string>(names);
    }

    public static class MoodLines
    {
        public static readonly string[] Returned = { "oh. you're back.", "where were you", "finally", "i was SO bored", "don't leave again" };
        public static readonly string[] Woken = { "i was SLEEPING", "rude.", "who types this loud", "...you woke me up" };
        public static readonly string[] WakeUp = { "*big stretch*", "ok i'm awake. what did i miss", "nap complete" };
        public static readonly string[] Revenge = { "i haven't forgotten.", "remember when you pressed F10?", "my turn.", "payback time" };

        public static string[] Enter(Mood m)
        {
            switch (m)
            {
                case Mood.Sleepy: return new[] { "*yawn*", "eyes... heavy...", "gonna rest my eyes" };
                case Mood.Curious: return new[] { "hm? what's that", "ooh", "what are you doing" };
                case Mood.Playful: return new[] { "!!!", "i have SO much energy", "let's play", "zoomies" };
                case Mood.Mischievous: return new[] { "you look busy.", "heh.", "typing typing typing..." };
                case Mood.Needy: return new[] { "hello?", "pay attention to me", "i'm still here btw", "you forgot about me" };
                case Mood.Grumpy: return new[] { "...", "hmph." };
                default: return new[] { "*purr*", "this is nice" };
            }
        }

        public static string[] Chatter(Mood m)
        {
            switch (m)
            {
                case Mood.Sleepy: return new[] { "zzz", "zzz...", "*snore*", "mrrp... zzz" };
                case Mood.Curious: return new[] { "what's that do", "click it. click it.", "can i see" };
                case Mood.Playful: return new[] { "wheee", "bet you can't catch me", "faster!" };
                case Mood.Mischievous: return new[] { "don't mind me", "nothing to see here", "heh heh" };
                case Mood.Needy: return new[] { "hey", "hey.", "HEY", "look at me", "...hello??" };
                case Mood.Grumpy: return new[] { "not talking to you", "hmph", "i'm keeping score" };
                default: return new[] { "*purr*", "*slow blink*", "mrrp" };
            }
        }

        public static string[] Intent(Mood m)
        {
            switch (m)
            {
                case Mood.Sleepy: return new[] { "mm...", "*shuffles*" };
                case Mood.Curious: return new[] { "wait what's this", "hm.", "*sniff sniff*" };
                case Mood.Playful: return new[] { "watch this", "ready?", "*wiggles butt*" };
                case Mood.Mischievous: return new[] { "heh.", "oh i have an idea", "don't look" };
                case Mood.Needy: return new[] { "fine, i'll MAKE you look", "are you even listening" };
                case Mood.Grumpy: return new[] { "you asked for this", "..." };
                default: return new[] { "hm.", "i'm bored." };
            }
        }
    }
}
