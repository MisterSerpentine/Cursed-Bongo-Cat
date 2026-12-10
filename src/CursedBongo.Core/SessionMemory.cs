using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace CursedBongo.Core
{
    /// <summary>What the cat remembers between sessions.</summary>
    public sealed class SessionState
    {
        public int Sessions;
        public double TotalMinutes;
        public float LastPeak;
        public HashSet<string> Seen = new HashSet<string>();

        /// <summary>What it judges you on. Counts only, kept on this PC, never shared.</summary>
        public JudgeStats Judge = new JudgeStats();
    }

    /// <summary>Plain key=value file. Missing or corrupt files give a fresh state; loading never throws.</summary>
    public static class SessionMemory
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        public static SessionState Load(string path)
        {
            var s = new SessionState();
            try
            {
                if (!File.Exists(path)) return s;
                foreach (var line in File.ReadAllLines(path))
                {
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    string key = line.Substring(0, eq).Trim(), val = line.Substring(eq + 1).Trim();
                    switch (key)
                    {
                        case "sessions": if (int.TryParse(val, NumberStyles.Integer, Inv, out var n) && n >= 0) s.Sessions = n; break;
                        case "minutes": if (double.TryParse(val, NumberStyles.Float, Inv, out var m) && m >= 0) s.TotalMinutes = m; break;
                        case "peak": if (float.TryParse(val, NumberStyles.Float, Inv, out var p) && p >= 0 && p <= 100) s.LastPeak = p; break;
                        case "seen": foreach (var e in val.Split(',').Select(x => x.Trim()).Where(x => x.Length > 0)) s.Seen.Add(e); break;
                        default: s.Judge.Read(key, val); break;
                    }
                }
            }
            catch { return new SessionState(); }
            return s;
        }

        public static void Save(string path, SessionState s)
        {
            File.WriteAllLines(path, new[]
            {
                "sessions=" + s.Sessions.ToString(Inv),
                "minutes=" + s.TotalMinutes.ToString("0.##", Inv),
                "peak=" + s.LastPeak.ToString("0.##", Inv),
                "seen=" + string.Join(",", s.Seen),
            }.Concat(s.Judge.Write()));
        }

        public static float StartingControl(SessionState s) => 0.3f * s.LastPeak;
    }
}
