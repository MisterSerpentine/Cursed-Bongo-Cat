using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace CursedBongo.Core
{
    /// <summary>
    /// Everything the cat judges you on, over all sessions. Counts only: which letter was pressed is added to a
    /// tally and forgotten, never the order or any text. Kept in the state file, never sent anywhere.
    /// </summary>
    public sealed class JudgeStats
    {
        public long Panics, Nukes, Keys, Backspaces, Survived;
        public readonly long[] Letters = new long[26];
        /// <summary>Longest stretch you left the cat alone, in minutes.</summary>
        public double LongestIdle;
        public HashSet<string> Achievements = new HashSet<string>();

        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        public char TopLetter()
        {
            int best = 4; // 'e' when nothing is counted yet
            for (int i = 0; i < 26; i++) if (Letters[i] > Letters[best]) best = i;
            return (char)('a' + best);
        }

        public void Read(string key, string val)
        {
            long L() => long.TryParse(val, NumberStyles.Integer, Inv, out var n) && n >= 0 ? n : 0;
            switch (key)
            {
                case "j_panics": Panics = L(); break;
                case "j_nukes": Nukes = L(); break;
                case "j_keys": Keys = L(); break;
                case "j_backspaces": Backspaces = L(); break;
                case "j_survived": Survived = L(); break;
                case "j_idle": if (double.TryParse(val, NumberStyles.Float, Inv, out var d) && d >= 0) LongestIdle = d; break;
                case "j_letters":
                    var parts = val.Split(',');
                    for (int i = 0; i < 26 && i < parts.Length; i++)
                        Letters[i] = long.TryParse(parts[i], NumberStyles.Integer, Inv, out var n) && n >= 0 ? n : 0;
                    break;
                case "j_achievements":
                    foreach (var a in val.Split(',').Select(x => x.Trim()).Where(x => x.Length > 0)) Achievements.Add(a);
                    break;
            }
        }

        public IEnumerable<string> Write() => new[]
        {
            "j_panics=" + Panics.ToString(Inv),
            "j_nukes=" + Nukes.ToString(Inv),
            "j_keys=" + Keys.ToString(Inv),
            "j_backspaces=" + Backspaces.ToString(Inv),
            "j_survived=" + Survived.ToString(Inv),
            "j_idle=" + LongestIdle.ToString("0.#", Inv),
            "j_letters=" + string.Join(",", Letters.Select(n => n.ToString(Inv))),
            "j_achievements=" + string.Join(",", Achievements),
        };
    }

    public sealed class Achievement
    {
        public string Id { get; }
        public string Title { get; }
        public string Text { get; }
        public Func<SessionState, bool> Earned { get; }
        public Achievement(string id, string title, string text, Func<SessionState, bool> earned) { Id = id; Title = title; Text = text; Earned = earned; }
    }

    public static class Achievements
    {
        public static readonly IReadOnlyList<Achievement> All = new[]
        {
            new Achievement("coward", "Coward", "Pressed F10 10 times.", s => s.Judge.Panics >= 10),
            new Achievement("grass", "Touched Grass", "Left the cat alone for an hour.", s => s.Judge.LongestIdle >= 60),
            new Achievement("melt", "Survived the Melt", "Your desktop melted. You stayed.", s => s.Seen.Contains("Melt")),
            new Achievement("nuke", "Button Masher", "Pressed F9 5 times.", s => s.Judge.Nukes >= 5),
            new Achievement("typist", "Carpal Tunnel", "10,000 keypresses.", s => s.Judge.Keys >= 10000),
            new Achievement("typo", "Typo Royalty", "1,000 backspaces.", s => s.Judge.Backspaces >= 1000),
            new Achievement("veteran", "Seen Things", "Lived through 100 tricks.", s => s.Judge.Survived >= 100),
            new Achievement("regular", "Stockholm Syndrome", "Came back 10 times.", s => s.Sessions >= 10),
            new Achievement("ghost", "Who You Gonna Call", "The cat died and came back.", s => s.Seen.Contains("FakeDeath")),
        };

        /// <summary>Achievements earned but not unlocked yet. Unlock adds them, so each one shows exactly once.</summary>
        public static List<Achievement> NewlyEarned(SessionState s) =>
            All.Where(a => !s.Judge.Achievements.Contains(a.Id) && a.Earned(s)).ToList();

        public static void Unlock(SessionState s, Achievement a) => s.Judge.Achievements.Add(a.Id);
    }

    public static class JudgeLines
    {
        /// <summary>A rude line about your numbers, or null when there's nothing worth judging yet.</summary>
        public static string Pick(JudgeStats j, Random rng)
        {
            var options = new List<string>();
            if (j.Panics >= 3) options.Add($"that's {j.Panics:N0} panics. coward.");
            if (j.Backspaces >= 50) options.Add($"{j.Backspaces:N0} backspaces. maybe just type it right");
            if (j.Keys >= 500) options.Add($"{j.Keys:N0} keypresses and not one of them was for me");
            if (j.Nukes >= 2) options.Add($"you've nuked me {j.Nukes:N0} times. i remember every one");
            if (j.Survived >= 10) options.Add($"you survived {j.Survived:N0} of my tricks. so far");
            char top = j.TopLetter();
            long topN = j.Letters[top - 'a'];
            if (topN >= 200) options.Add($"you pressed '{top}' {topN:N0} times. obsessed much");
            if (j.LongestIdle >= 20) options.Add($"you left me alone for {Math.Floor(j.LongestIdle):0} minutes once. i counted");
            return options.Count == 0 ? null : options[rng.Next(options.Count)];
        }

        /// <summary>The performance review's grade: backspaces per 100 keys and panics drag it down.</summary>
        public static string Grade(JudgeStats j)
        {
            double typo = j.Keys > 0 ? 100.0 * j.Backspaces / j.Keys : 0;
            double score = 100 - typo * 4 - Math.Min(30, j.Panics * 2) + Math.Min(10, j.Survived / 10.0);
            if (score >= 90) return "B-"; // it never gives an A
            if (score >= 75) return "C";
            if (score >= 60) return "D+";
            if (score >= 45) return "D-";
            return "F";
        }

        public static string Report(JudgeStats j)
        {
            char top = j.TopLetter();
            string verdict = j.Keys > 0 && 100.0 * j.Backspaces / j.Keys > 8 ? "Concerning." : "Suspicious.";
            return $"You typed '{top}' {j.Letters[top - 'a']:N0} times.\n" +
                   $"Backspace: {j.Backspaces:N0}. {verdict}\n" +
                   $"Panics (F10): {j.Panics:N0}\n" +
                   $"Tricks survived: {j.Survived:N0}\n" +
                   $"Longest you ignored me: {Math.Floor(j.LongestIdle):0} min\n\n" +
                   $"<b>Grade: {Grade(j)}</b>";
        }
    }
}
