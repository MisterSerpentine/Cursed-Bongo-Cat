using System;
using System.Text;
using System.Text.RegularExpressions;

namespace CursedBongo.Core
{
    /// <summary>How the cat sounds when it talks (the Voice setting).</summary>
    public enum VoiceMode { Babble, Speech, Mixed, Off }

    /// <summary>What one line actually gets.</summary>
    public enum VoiceKind { None, Babble, Speech }

    public static class VoiceRules
    {
        /// <summary>In Mixed mode, the share of lines spoken by the Windows voice.</summary>
        public const double MixedSpeechChance = 0.25;

        public static VoiceKind Choose(VoiceMode mode, double roll01, bool speechAvailable)
        {
            switch (mode)
            {
                case VoiceMode.Off: return VoiceKind.None;
                case VoiceMode.Babble: return VoiceKind.Babble;
                case VoiceMode.Speech: return speechAvailable ? VoiceKind.Speech : VoiceKind.Babble;
                default: return speechAvailable && roll01 < MixedSpeechChance ? VoiceKind.Speech : VoiceKind.Babble;
            }
        }

        /// <summary>
        /// The old Babble=false meant "no talking noises": it becomes Voice=Off, and the old key is reset to true
        /// so this runs once and a later Voice choice sticks.
        /// </summary>
        public static (VoiceMode mode, bool babble) Migrate(bool babble, VoiceMode mode) =>
            babble ? (mode, true) : (VoiceMode.Off, true);
    }

    public static class SpeechText
    {
        public const int MaxLength = 140;
        private static readonly Regex Tags = new Regex(@"<[^>]*>");
        private static readonly Regex Space = new Regex(@"\s+");

        /// <summary>What the speech voice reads aloud, or null when nothing in it is speakable.</summary>
        public static string Clean(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;
            string s = Space.Replace(Tags.Replace(text, ""), " ").Trim();
            bool speakable = false;
            foreach (char ch in s) if (char.IsLetterOrDigit(ch)) { speakable = true; break; }
            if (!speakable) return null;
            return s.Length > MaxLength ? s.Substring(0, MaxLength) : s;
        }
    }

    /// <summary>The fake update's percentage: 0 to 97, back down, crawls up again, then 404.</summary>
    public static class UpdateCurve
    {
        public static float Percent(float t, float duration)
        {
            float u = duration <= 0f ? 1f : Math.Max(0f, Math.Min(1f, t / duration));
            if (u >= 0.95f) return 404f;
            if (u <= 0.4f) { float k = 1f - u / 0.4f; return 97f * (1f - k * k); }
            if (u <= 0.5f) return 97f;
            if (u <= 0.65f) return Lerp(97f, 30f, (u - 0.5f) / 0.15f);
            if (u <= 0.85f) return Lerp(30f, 80f, (u - 0.65f) / 0.2f);
            return Lerp(80f, 88f, (u - 0.85f) / 0.1f);
        }

        private static float Lerp(float a, float b, float k) => a + (b - a) * k;
    }
}
