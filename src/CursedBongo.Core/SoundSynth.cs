using System;
using System.Collections.Generic;

namespace CursedBongo.Core
{
    /// <summary>
    /// Every sound the cat makes, synthesized from scratch (mono, <see cref="Rate"/> Hz, samples in [-1, 1]).
    /// No audio files ship with the mod; a .wav with the same name in the sounds folder replaces one.
    /// </summary>
    public static class SoundSynth
    {
        public const int Rate = 22050;

        /// <summary>Loudness every sound is mastered to: -24 dBFS RMS, about a Windows notification sound.</summary>
        public const float TargetRms = 0.063f;

        public const string Fart = "fart", Scream = "scream", Boing = "boing", Boo = "boo", Heartbeat = "heartbeat",
            Drone = "drone", Glitch = "glitch", Rocket = "rocket", Pop = "pop", Boom = "boom", Laugh = "laugh",
            Meow = "meow", Ding = "ding", Static = "static", Splat = "splat", Creak = "creak", Whoosh = "whoosh",
            Riser = "riser", Whisper = "whisper", Squeak = "squeak", Flatline = "flatline", Tick = "tick",
            Sneeze = "sneeze", Hic = "hic", Squelch = "squelch", Crack = "crack";

        /// <summary>All fixed sounds (babble is generated per line of speech).</summary>
        public static readonly string[] All =
        {
            Fart, Scream, Boing, Boo, Heartbeat, Drone, Glitch, Rocket, Pop, Boom, Laugh, Meow, Ding, Static, Splat,
            Creak, Whoosh, Riser, Whisper, Squeak, Flatline, Tick, Sneeze, Hic, Squelch, Crack,
        };

        public static float[] Make(string name, int seed)
        {
            var rng = new Random(seed);
            switch (name)
            {
                case Fart: return MakeFart(rng);
                case Scream: return MakeScream(rng);
                case Boing: return MakeBoing(rng);
                case Boo: return MakeBoo(rng);
                case Heartbeat: return MakeHeartbeat(rng);
                case Drone: return MakeDrone(rng);
                case Glitch: return MakeGlitch(rng);
                case Rocket: return MakeRocket(rng);
                case Pop: return MakePop(rng);
                case Boom: return MakeBoom(rng);
                case Laugh: return MakeLaugh(rng);
                case Meow: return MakeMeow(rng);
                case Ding: return MakeDing(rng);
                case Static: return MakeStatic(rng);
                case Splat: return MakeSplat(rng);
                case Creak: return MakeCreak(rng);
                case Whoosh: return MakeWhoosh(rng);
                case Riser: return MakeRiser(rng);
                case Whisper: return MakeWhisper(rng);
                case Squeak: return MakeSqueak(rng);
                case Flatline: return MakeFlatline(rng);
                case Tick: return MakeTick(rng);
                case Sneeze: return MakeSneeze(rng);
                case Hic: return MakeHic(rng);
                case Squelch: return MakeSquelch(rng);
                case Crack: return MakeCrack(rng);
                default: throw new ArgumentException("unknown sound " + name, nameof(name));
            }
        }

        // ---------------- speech ----------------

        public enum Voice { Normal, Shout, Tiny, Demon }

        /// <summary>Picks how a line is "spoken": CAPS are shouted, "..." is a demon mutter.</summary>
        public static Voice VoiceFor(string text)
        {
            if (string.IsNullOrEmpty(text)) return Voice.Normal;
            if (text.Contains("...") || text.Contains("…")) return Voice.Demon;
            int letters = 0, upper = 0;
            foreach (char c in text)
            {
                if (!char.IsLetter(c)) continue;
                letters++;
                if (char.IsUpper(c)) upper++;
            }
            if (letters >= 2 && upper * 10 >= letters * 7) return Voice.Shout;
            return Voice.Normal;
        }

        /// <summary>
        /// Gibberish "speech" for a line of text: one warbly syllable per ~2 letters, at most 2.5 s. Now and then a
        /// syllable drops two octaves into something that should not come out of a cat.
        /// </summary>
        public static float[] Babble(string text, int seed, Voice voice = Voice.Normal)
        {
            var rng = new Random(seed);
            int letters = 0;
            foreach (char c in text ?? "") if (char.IsLetterOrDigit(c)) letters++;
            int syllables = Clamp(letters / 2 + 1, 1, 22);
            float sylLen = voice == Voice.Tiny ? 0.055f : voice == Voice.Demon ? 0.16f : 0.085f;
            float basePitch = voice == Voice.Shout ? 620f : voice == Voice.Tiny ? 1100f : voice == Voice.Demon ? 70f : 380f;
            var buf = new Buf(Math.Min(2.5f, syllables * sylLen + 0.1f));
            double ph = 0;
            int sylSamples = (int)(sylLen * Rate);
            for (int s = 0; s < syllables; s++)
            {
                bool cursed = voice != Voice.Demon && rng.NextDouble() < 0.08;
                float p0 = basePitch * (float)(0.75 + rng.NextDouble() * 0.6) * (cursed ? 0.25f : 1f);
                float p1 = p0 * (float)(0.8 + rng.NextDouble() * 0.5);
                float wobble = (float)(rng.NextDouble() * 30 + 5);
                int start = s * sylSamples;
                for (int i = 0; i < sylSamples && start + i < buf.Length; i++)
                {
                    float t = i / (float)sylSamples;
                    float f = Lerp(p0, p1, t) * (1f + 0.04f * (float)Math.Sin(i / (float)Rate * wobble * 6.283f));
                    ph += f / Rate;
                    float tri = 4f * Math.Abs((float)(ph - Math.Floor(ph)) - 0.5f) - 1f;
                    float sq = ph - Math.Floor(ph) < 0.5 ? 1f : -1f;
                    float v = voice == Voice.Shout || cursed ? Dist(sq * 0.6f + tri * 0.4f, 3f) : tri * 0.7f + sq * 0.3f;
                    float env = (float)Math.Sin(Math.PI * t);
                    buf.Add(start + i, v * env * 0.55f);
                }
            }
            return buf.Done();
        }

        // ---------------- the sounds ----------------

        private static float[] MakeFart(Random rng)
        {
            float len = (float)(0.7 + rng.NextDouble() * 0.9);
            var b = new Buf(len);
            double ph = 0;
            float pitch = (float)(70 + rng.NextDouble() * 40), lp = 0, walk = 0;
            for (int i = 0; i < b.Length; i++)
            {
                float t = i / (float)b.Length;
                walk = Clamp(walk + (float)(rng.NextDouble() - 0.5) * 0.08f, -0.6f, 0.6f);
                float f = pitch * (1f + walk) * (1f - 0.35f * t);
                ph += f / Rate;
                float saw = (float)(2 * (ph - Math.Floor(ph)) - 1);
                float n = (float)(rng.NextDouble() * 2 - 1);
                float x = saw * 0.7f + n * 0.5f;
                lp += (x - lp) * 0.12f; // wet and muffled
                float flutter = 0.6f + 0.4f * (float)Math.Sin(i / (float)Rate * 6.283f * (25 + 15 * walk));
                float sputter = t > 0.75f && rng.NextDouble() < 0.0015 ? 0f : 1f; // trails off in bursts
                float env = Math.Min(1f, t * 30f) * (1f - t * t);
                b.Add(i, Dist(lp * 3f, 2f) * flutter * env * sputter);
            }
            return b.Done();
        }

        private static float[] MakeScream(Random rng)
        {
            var b = new Buf(1.4f);
            double ph = 0, ph2 = 0;
            float start = (float)(800 + rng.NextDouble() * 300);
            for (int i = 0; i < b.Length; i++)
            {
                float t = i / (float)b.Length;
                float vib = (float)Math.Sin(i / (float)Rate * 6.283f * (6 + 10 * t)) * (0.02f + 0.1f * t);
                // shrieks up, then the bottom falls out into a demon groan
                float f = t < 0.7f ? Lerp(start, start * 1.6f, t / 0.7f) : Lerp(start * 1.6f, 60f, (t - 0.7f) / 0.3f);
                f *= 1f + vib;
                ph += f / Rate;
                ph2 += f * 1.013f / Rate;
                float v = Saw(ph) * 0.5f + Saw(ph2) * 0.5f + (float)(rng.NextDouble() * 2 - 1) * 0.15f;
                float env = Math.Min(1f, t * 20f) * Math.Min(1f, (1f - t) * 8f);
                b.Add(i, Dist(v * 4f, 1f) * env * 0.7f);
            }
            return b.Done();
        }

        private static float[] MakeBoing(Random rng)
        {
            var b = new Buf(0.7f);
            double ph = 0;
            float basef = (float)(160 + rng.NextDouble() * 80);
            for (int i = 0; i < b.Length; i++)
            {
                float t = i / (float)b.Length;
                float f = basef * (1.5f + (float)Math.Sin(i / (float)Rate * 6.283f * 14f) * (1f - t) * 0.9f) * (1f + t);
                ph += f / Rate;
                b.Add(i, (float)Math.Sin(ph * 6.283) * (1f - t) * 0.8f);
            }
            return b.Done();
        }

        private static float[] MakeBoo(Random rng)
        {
            var b = new Buf(1.3f);
            int swell = (int)(0.45f * Rate);
            float lp = 0;
            for (int i = 0; i < swell; i++) // reversed-cymbal style breath in
            {
                float t = i / (float)swell;
                float n = (float)(rng.NextDouble() * 2 - 1);
                lp += (n - lp) * (0.05f + 0.4f * t);
                b.Add(i, lp * t * t * 0.8f);
            }
            double a = 0, c = 0, d = 0;
            for (int i = swell; i < b.Length; i++) // dissonant low stab
            {
                float t = (i - swell) / (float)(b.Length - swell);
                a += 55.0 / Rate; c += 58.3 / Rate; d += 82.4 / Rate;
                float v = Saw(a) + Saw(c) + Saw(d) * 0.6f;
                b.Add(i, Dist(v * 2f, 1f) * (1f - t) * (1f - t) * 0.9f);
            }
            return b.Done();
        }

        private static float[] MakeHeartbeat(Random rng)
        {
            var b = new Buf(1.0f);
            Thump(b, 0f, 1f);
            Thump(b, 0.22f, 0.7f);
            return b.Done();
        }

        private static void Thump(Buf b, float at, float amp)
        {
            int s = (int)(at * Rate), n = (int)(0.18f * Rate);
            double ph = 0;
            for (int i = 0; i < n && s + i < b.Length; i++)
            {
                float t = i / (float)n;
                ph += Lerp(70f, 35f, t) / Rate;
                b.Add(s + i, (float)Math.Sin(ph * 6.283) * (1f - t) * (1f - t) * amp);
            }
        }

        private static float[] MakeDrone(Random rng)
        {
            var b = new Buf(4f); // loops
            double p1 = 0, p2 = 0, p3 = 0;
            float lp = 0;
            for (int i = 0; i < b.Length; i++)
            {
                float t = i / (float)b.Length;
                p1 += 55.0 / Rate; p2 += 55.8 / Rate; p3 += 77.8 / Rate; // a tritone-ish smear
                float v = Saw(p1) + Saw(p2) + Saw(p3) * 0.7f + (float)(rng.NextDouble() * 2 - 1) * 0.3f;
                float cut = 0.02f + 0.03f * (float)(0.5 - 0.5 * Math.Cos(t * 6.283)); // whole cycles: seamless loop
                lp += (v - lp) * cut;
                b.Add(i, lp * 0.6f);
            }
            return b.Done(loop: true);
        }

        private static float[] MakeGlitch(Random rng)
        {
            var b = new Buf((float)(0.35 + rng.NextDouble() * 0.3));
            int i = 0;
            while (i < b.Length)
            {
                int chunk = (int)(Rate * (0.01 + rng.NextDouble() * 0.05));
                int kind = rng.Next(4);
                double ph = 0, f = 100 + rng.NextDouble() * 2000;
                int hold = 1 + rng.Next(16);
                float held = 0;
                for (int k = 0; k < chunk && i < b.Length; k++, i++)
                {
                    ph += f / Rate;
                    float v = kind == 0 ? (ph % 1 < 0.5 ? 1 : -1) : kind == 1 ? (float)(rng.NextDouble() * 2 - 1) : kind == 2 ? Saw(ph) : 0f;
                    if (k % hold == 0) held = (float)Math.Round(v * 3) / 3f; // crunchy sample-and-hold
                    b.Add(i, held * 0.5f);
                }
            }
            return b.Done();
        }

        private static float[] MakeRocket(Random rng)
        {
            var b = new Buf(0.5f);
            double ph = 0;
            float lp = 0, f0 = (float)(400 + rng.NextDouble() * 300);
            for (int i = 0; i < b.Length; i++)
            {
                float t = i / (float)b.Length;
                ph += Lerp(f0, f0 * 5f, t * t) / Rate;
                float n = (float)(rng.NextDouble() * 2 - 1);
                lp += (n - lp) * (0.1f + 0.5f * t);
                b.Add(i, ((float)Math.Sin(ph * 6.283) * 0.4f + lp * 0.6f) * Math.Min(1f, t * 15f) * (1f - t));
            }
            return b.Done();
        }

        private static float[] MakePop(Random rng)
        {
            var b = new Buf(0.08f);
            double ph = 0;
            float f0 = (float)(700 + rng.NextDouble() * 500);
            for (int i = 0; i < b.Length; i++)
            {
                float t = i / (float)b.Length;
                ph += Lerp(f0, f0 * 0.25f, t) / Rate;
                b.Add(i, (float)Math.Sin(ph * 6.283) * (1f - t) + (i < 40 ? (float)(rng.NextDouble() - 0.5) : 0f));
            }
            return b.Done();
        }

        private static float[] MakeBoom(Random rng)
        {
            var b = new Buf(2.2f);
            double ph = 0;
            float lp = 0;
            for (int i = 0; i < b.Length; i++)
            {
                float t = i / (float)b.Length;
                float n = (float)(rng.NextDouble() * 2 - 1);
                lp += (n - lp) * Lerp(0.5f, 0.01f, (float)Math.Sqrt(t));
                ph += Lerp(90f, 25f, t) / Rate;
                float v = lp * 1.5f + (float)Math.Sin(ph * 6.283);
                float env = (float)Math.Exp(-t * 4);
                b.Add(i, Dist(v * 3f * env, 1f));
            }
            return b.Done();
        }

        private static float[] MakeLaugh(Random rng)
        {
            var b = new Buf(2.4f);
            float at = 0f, pitch = (float)(300 + rng.NextDouble() * 80), gap = 0.16f;
            for (int h = 0; h < 7; h++) // heh. heh. heh... getting slower and deeper
            {
                Syllable(b, at, 0.12f + h * 0.015f, pitch, pitch * 0.8f, h > 4);
                at += gap;
                gap *= 1.22f;
                pitch *= 0.8f;
            }
            return b.Done();
        }

        private static void Syllable(Buf b, float at, float len, float f0, float f1, bool rough)
        {
            int s = (int)(at * Rate), n = (int)(len * Rate);
            double ph = 0;
            float lp = 0;
            for (int i = 0; i < n && s + i < b.Length; i++)
            {
                float t = i / (float)n;
                ph += Lerp(f0, f1, t) / Rate;
                float v = (ph % 1 < 0.35 ? 1f : -0.5f);
                lp += (v - lp) * 0.25f;
                b.Add(s + i, (rough ? Dist(lp * 3f, 1f) : lp) * (float)Math.Sin(Math.PI * t) * 0.7f);
            }
        }

        private static float[] MakeMeow(Random rng)
        {
            // A meow that goes on far too long and sinks into the floor.
            var b = new Buf((float)(1.4 + rng.NextDouble() * 0.6));
            double ph = 0, mod = 0;
            float f0 = (float)(500 + rng.NextDouble() * 200);
            for (int i = 0; i < b.Length; i++)
            {
                float t = i / (float)b.Length;
                float f = t < 0.25f ? Lerp(f0 * 0.7f, f0 * 1.2f, t / 0.25f) : Lerp(f0 * 1.2f, 45f, (float)Math.Pow((t - 0.25f) / 0.75f, 0.6));
                mod += f * 2 / Rate;
                ph += f / Rate + Math.Sin(mod * 6.283) * Lerp(0.002f, 0.02f, t);
                float v = (float)Math.Sin(ph * 6.283);
                b.Add(i, Dist(v * Lerp(1f, 4f, t), 1f) * Math.Min(1f, t * 10f) * Math.Min(1f, (1f - t) * 6f) * 0.7f);
            }
            return b.Done();
        }

        private static float[] MakeDing(Random rng)
        {
            var b = new Buf(1.2f);
            double a = 0, c = 0;
            for (int i = 0; i < b.Length; i++) // a "ding" a semitone out of tune with itself
            {
                float t = i / (float)b.Length;
                a += 880.0 / Rate; c += 932.3 / Rate;
                b.Add(i, ((float)Math.Sin(a * 6.283) + (float)Math.Sin(c * 6.283) * 0.8f) * (float)Math.Exp(-t * 5) * 0.5f);
            }
            return b.Done();
        }

        private static float[] MakeStatic(Random rng)
        {
            var b = new Buf(1.5f);
            double hum = 0;
            float held = 0;
            for (int i = 0; i < b.Length; i++)
            {
                hum += 50.0 / Rate;
                if (i % 6 == 0) held = (float)(rng.NextDouble() * 2 - 1);
                b.Add(i, held * 0.5f + Saw(hum) * 0.35f);
            }
            return b.Done();
        }

        private static float[] MakeSplat(Random rng)
        {
            var b = new Buf(0.35f);
            double ph = 0;
            float lp = 0;
            for (int i = 0; i < b.Length; i++)
            {
                float t = i / (float)b.Length;
                float n = (float)(rng.NextDouble() * 2 - 1);
                lp += (n - lp) * Lerp(0.6f, 0.05f, t);
                ph += Lerp(180f, 40f, t) / Rate;
                b.Add(i, (lp + (float)Math.Sin(ph * 6.283) * 0.8f) * (1f - t) * (1f - t));
            }
            return b.Done();
        }

        private static float[] MakeCreak(Random rng)
        {
            var b = new Buf((float)(0.8 + rng.NextDouble() * 0.5));
            double ph = 0;
            float lp = 0;
            for (int i = 0; i < b.Length; i++)
            {
                float t = i / (float)b.Length;
                float f = 25f + 40f * (float)Math.Sin(t * 3.1f) + (float)(rng.NextDouble() * 6);
                ph += f / Rate;
                float pulse = ph % 1 < 0.04 ? 1f : 0f; // a door, stretched over a cat
                lp += (pulse - lp) * 0.3f;
                b.Add(i, lp * Math.Min(1f, t * 8f) * Math.Min(1f, (1f - t) * 8f) * 2f);
            }
            return b.Done();
        }

        private static float[] MakeWhoosh(Random rng)
        {
            var b = new Buf(0.45f);
            float lp = 0, bp = 0;
            for (int i = 0; i < b.Length; i++)
            {
                float t = i / (float)b.Length;
                float n = (float)(rng.NextDouble() * 2 - 1);
                float cut = 0.03f + 0.4f * (float)Math.Sin(Math.PI * t);
                lp += (n - lp) * cut;
                bp += (lp - bp) * 0.05f;
                b.Add(i, (lp - bp) * (float)Math.Sin(Math.PI * t));
            }
            return b.Done();
        }

        private static float[] MakeRiser(Random rng)
        {
            var b = new Buf(6f);
            double p1 = 0, p2 = 0;
            for (int i = 0; i < b.Length; i++)
            {
                float t = i / (float)b.Length;
                float f = 50f * (float)Math.Pow(16, t);
                p1 += f / Rate; p2 += f * 1.02 / Rate;
                b.Add(i, Dist((Saw(p1) + Saw(p2)) * Lerp(0.5f, 4f, t), 1f) * t * 0.6f);
            }
            return b.Done();
        }

        private static float[] MakeWhisper(Random rng)
        {
            var b = new Buf(1.6f);
            float lp = 0, hp = 0;
            for (int i = 0; i < b.Length; i++)
            {
                float t = i / (float)b.Length;
                float n = (float)(rng.NextDouble() * 2 - 1);
                lp += (n - lp) * 0.35f;
                hp += (lp - hp) * 0.08f;
                float syll = 0.5f + 0.5f * (float)Math.Sin(i / (float)Rate * 6.283f * 5.5f + Math.Sin(t * 20));
                b.Add(i, (lp - hp) * syll * (float)Math.Sin(Math.PI * t) * 0.8f);
            }
            return b.Done();
        }

        private static float[] MakeSqueak(Random rng)
        {
            var b = new Buf(0.15f);
            double ph = 0;
            float f0 = (float)(1400 + rng.NextDouble() * 900);
            for (int i = 0; i < b.Length; i++)
            {
                float t = i / (float)b.Length;
                ph += f0 * (1f + 0.5f * (float)Math.Sin(t * 3.14f)) / Rate;
                b.Add(i, (float)Math.Sin(ph * 6.283) * (float)Math.Sin(Math.PI * t) * 0.6f);
            }
            return b.Done();
        }

        // ---------------- helpers ----------------

        private static float Saw(double ph) => (float)(2 * (ph - Math.Floor(ph)) - 1);
        private static float Dist(float x, float drive) => (float)Math.Tanh(x * drive);
        private static float Lerp(float a, float b, float t) => a + (b - a) * t;
        private static float Clamp(float v, float lo, float hi) => v < lo ? lo : v > hi ? hi : v;
        private static int Clamp(int v, int lo, int hi) => v < lo ? lo : v > hi ? hi : v;

        /// <summary>A heart monitor: three beeps, then one long flat tone.</summary>
        private static float[] MakeFlatline(Random rng)
        {
            var b = new Buf(4.2f);
            double ph = 0;
            for (int i = 0; i < b.Length; i++)
            {
                float t = i / (float)Rate;
                bool on = t >= 1.6f || (t % 0.55f) < 0.12f;
                ph += 1000.0 / Rate;
                float tail = t > 3.6f ? (4.2f - t) / 0.6f : 1f;
                if (on) b.Add(i, (float)Math.Sin(ph * 6.283) * 0.5f * tail);
            }
            return b.Done();
        }

        /// <summary>One dry clock tick.</summary>
        private static float[] MakeTick(Random rng)
        {
            var b = new Buf(0.08f);
            for (int i = 0; i < b.Length; i++)
            {
                float t = i / (float)b.Length;
                b.Add(i, ((float)rng.NextDouble() * 2f - 1f) * (float)Math.Exp(-t * 40) + (float)Math.Sin(i * 6.283 * 3200.0 / Rate) * (float)Math.Exp(-t * 25) * 0.6f);
            }
            return b.Done();
        }

        /// <summary>A breathy "ah..." swell, then a burst of filtered noise: "CHOO".</summary>
        private static float[] MakeSneeze(Random rng)
        {
            var b = new Buf(1.1f);
            float lp = 0;
            for (int i = 0; i < b.Length; i++)
            {
                float t = i / (float)Rate;
                float n = (float)(rng.NextDouble() * 2 - 1);
                if (t < 0.6f)
                {
                    lp += (n - lp) * 0.08f; // soft inhale
                    b.Add(i, lp * (t / 0.6f) * 0.4f);
                }
                else
                {
                    float u = (t - 0.6f) / 0.5f;
                    lp += (n - lp) * Lerp(0.9f, 0.2f, u);
                    b.Add(i, lp * (float)Math.Exp(-u * 4f) * 1.6f);
                }
            }
            return b.Done();
        }

        /// <summary>A short throaty "hic": a quick pitch jump with a click.</summary>
        private static float[] MakeHic(Random rng)
        {
            var b = new Buf(0.14f);
            double ph = 0;
            float f0 = (float)(380 + rng.NextDouble() * 120);
            for (int i = 0; i < b.Length; i++)
            {
                float t = i / (float)b.Length;
                ph += Lerp(f0, f0 * 1.9f, Math.Min(1f, t * 3f)) / Rate;
                float env = t < 0.1f ? t / 0.1f : (float)Math.Exp(-(t - 0.1f) * 9f);
                b.Add(i, ((float)Math.Sin(ph * 6.283) + 0.3f * (float)Math.Sin(ph * 12.566)) * env
                         + (i < 60 ? (float)(rng.NextDouble() - 0.5) : 0f));
            }
            return b.Done();
        }

        /// <summary>A wet, wobbly squelch: low warbling tone over gurgling noise.</summary>
        private static float[] MakeSquelch(Random rng)
        {
            var b = new Buf(0.5f);
            double ph = 0;
            float lp = 0;
            for (int i = 0; i < b.Length; i++)
            {
                float t = i / (float)b.Length;
                float n = (float)(rng.NextDouble() * 2 - 1);
                lp += (n - lp) * 0.12f;
                ph += (120f + 70f * (float)Math.Sin(t * 50f)) / Rate;
                b.Add(i, ((float)Math.Sin(ph * 6.283) * 0.8f + lp * 1.5f) * (float)Math.Sin(Math.PI * t));
            }
            return b.Done();
        }

        /// <summary>An eggshell crack: a few sharp clicks close together.</summary>
        private static float[] MakeCrack(Random rng)
        {
            var b = new Buf(0.3f);
            int at = 0;
            for (int k = 0; k < 4; k++)
            {
                at += (int)(Rate * (0.02 + rng.NextDouble() * 0.05));
                float g = 1f - k * 0.2f;
                for (int i = 0; i < 300; i++)
                    b.Add(at + i, (float)(rng.NextDouble() * 2 - 1) * (float)Math.Exp(-i / 40.0) * g);
            }
            return b.Done();
        }

        /// <summary>The ghost's voice: the sound plus three fading repeats, 0.18 s apart.</summary>
        public static float[] Echo(float[] s, float delaySeconds = 0.18f, float decay = 0.45f, int taps = 3)
        {
            if (s == null || s.Length == 0) return s;
            int d = Math.Max(1, (int)(Rate * delaySeconds));
            var o = new float[s.Length + d * taps];
            float g = 1f;
            for (int k = 0; k <= taps; k++, g *= decay)
                for (int i = 0; i < s.Length; i++) o[i + k * d] += s[i] * g;
            float peak = 0f;
            foreach (var x in o) peak = Math.Max(peak, Math.Abs(x));
            if (peak > 0.95f) for (int i = 0; i < o.Length; i++) o[i] *= 0.95f / peak;
            return o;
        }

        private sealed class Buf
        {
            private readonly float[] _s;
            public int Length => _s.Length;
            public Buf(float seconds) { _s = new float[Math.Max(1, (int)(seconds * Rate))]; }
            public void Add(int i, float v) { if (i >= 0 && i < _s.Length) _s[i] += v; }

            /// <summary>
            /// Loudness-normalizes to <see cref="TargetRms"/> (desktop-sound level, not full scale: these play over
            /// whatever you're doing), never letting a peak pass 0.9. Adds tiny fades so nothing clicks, except on
            /// loops, which must join seamlessly.
            /// </summary>
            public float[] Done(bool loop = false)
            {
                double sumSq = 0;
                float peak = 0f;
                for (int i = 0; i < _s.Length; i++)
                {
                    if (float.IsNaN(_s[i]) || float.IsInfinity(_s[i])) _s[i] = 0f;
                    peak = Math.Max(peak, Math.Abs(_s[i]));
                    sumSq += (double)_s[i] * _s[i];
                }
                float rms = (float)Math.Sqrt(sumSq / _s.Length);
                float g = rms > 1e-5f ? Math.Min(TargetRms / rms, 0.9f / peak) : 1f;
                int fade = loop ? 0 : Math.Min(64, _s.Length / 2);
                for (int i = 0; i < _s.Length; i++)
                {
                    float e = 1f;
                    if (i < fade) e = i / (float)fade;
                    if (i >= _s.Length - fade) e = (_s.Length - 1 - i) / (float)fade;
                    _s[i] *= g * e;
                }
                return _s;
            }
        }
    }

    /// <summary>Minimal .wav reader (PCM 8/16/24/32-bit, float 32-bit), mixed down to mono floats.</summary>
    public static class WavReader
    {
        public static bool TryRead(byte[] data, out float[] samples, out int rate)
        {
            samples = null; rate = 0;
            try
            {
                if (data == null || data.Length < 44 || Ascii(data, 0) != "RIFF" || Ascii(data, 8) != "WAVE") return false;
                int pos = 12, channels = 0, bits = 0, format = 0;
                while (pos + 8 <= data.Length)
                {
                    string id = Ascii(data, pos);
                    int size = BitConverter.ToInt32(data, pos + 4);
                    int body = pos + 8;
                    if (size < 0 || body + size > data.Length) size = data.Length - body;
                    if (id == "fmt ")
                    {
                        format = BitConverter.ToUInt16(data, body);
                        channels = BitConverter.ToUInt16(data, body + 2);
                        rate = BitConverter.ToInt32(data, body + 4);
                        bits = BitConverter.ToUInt16(data, body + 14);
                        if (format == 0xFFFE && size >= 26) format = BitConverter.ToUInt16(data, body + 24); // extensible
                    }
                    else if (id == "data")
                    {
                        if (channels <= 0 || rate <= 0 || bits <= 0) return false;
                        int bytesPer = bits / 8;
                        int frames = size / (bytesPer * channels);
                        var outS = new float[frames];
                        for (int f = 0; f < frames; f++)
                        {
                            float sum = 0;
                            for (int c = 0; c < channels; c++)
                            {
                                int o = body + (f * channels + c) * bytesPer;
                                sum += Sample(data, o, bits, format);
                            }
                            outS[f] = sum / channels;
                        }
                        samples = outS;
                        return frames > 0;
                    }
                    pos = body + size + (size & 1);
                }
                return false;
            }
            catch { samples = null; return false; }
        }

        private static float Sample(byte[] d, int o, int bits, int format)
        {
            if (format == 3 && bits == 32) return BitConverter.ToSingle(d, o);
            switch (bits)
            {
                case 8: return (d[o] - 128) / 128f;
                case 16: return BitConverter.ToInt16(d, o) / 32768f;
                case 24: return ((d[o] << 8 | d[o + 1] << 16 | d[o + 2] << 24) >> 8) / 8388608f;
                case 32: return BitConverter.ToInt32(d, o) / 2147483648f;
                default: return 0f;
            }
        }

        private static string Ascii(byte[] d, int o) => o + 4 <= d.Length ? System.Text.Encoding.ASCII.GetString(d, o, 4) : "";
    }
}
