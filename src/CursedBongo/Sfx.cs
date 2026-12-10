using System;
using System.Collections.Generic;
using System.IO;
using CursedBongo.Core;
using UnityEngine;

namespace CursedBongo
{
    /// <summary>
    /// Plays the cat's synthesized sounds (local only, never sent to the party) through the mod's own mixer and
    /// Windows' waveOut: Bongo Cat's Unity audio engine is disabled. A .wav named after a sound in
    /// BepInEx\plugins\CursedBongo\sounds replaces it. Respects the Sound settings live.
    /// </summary>
    public static class Sfx
    {
        private const int Variants = 3;

        private static readonly Dictionary<string, float[][]> Sounds = new Dictionary<string, float[][]>();
        private static readonly Dictionary<string, float> LastPlayed = new Dictionary<string, float>();
        private static readonly System.Random Rng = new System.Random();
        private static readonly Mixer Mix = new Mixer();
        private static WaveOut _out;
        private static string _loopName;
        private static bool _broken;
        private static string _soundsDir;

        /// <summary>What each takeover event sounds like when it starts.</summary>
        private static readonly Dictionary<string, string> EventSounds = new Dictionary<string, string>
        {
            { "LongCat", SoundSynth.Creak }, { "Pancake", SoundSynth.Splat }, { "FatCat", SoundSynth.Fart },
            { "Tiny", SoundSynth.Squeak }, { "UpsideDown", SoundSynth.Boing }, { "Rainbow", SoundSynth.Riser },
            { "Teleport", SoundSynth.Glitch }, { "CloneBurst", SoundSynth.Pop }, { "Fart", SoundSynth.Fart },
            { "SpinOut", SoundSynth.Boing }, { "Vibrate", SoundSynth.Static }, { "Flicker", SoundSynth.Glitch },
            { "Stare", SoundSynth.Heartbeat }, { "Mimic", SoundSynth.Laugh }, { "FakeCursor", SoundSynth.Squeak },
            { "Peek", SoundSynth.Whisper }, { "Whisper", SoundSynth.Whisper }, { "Escape", SoundSynth.Whoosh },
            { "Hopscotch", SoundSynth.Boing }, { "ErrorPopup", SoundSynth.Ding }, { "ProgressBar", SoundSynth.Ding },
            { "Peekaboo", SoundSynth.Laugh }, { "CloneEveryMonitor", SoundSynth.Pop }, { "Conga", SoundSynth.Laugh },
            { "Gravity", SoundSynth.Whoosh }, { "CatRain", SoundSynth.Meow }, { "CursorKidnap", SoundSynth.Laugh },
            { "WindowBully", SoundSynth.Splat }, { "BSOD", SoundSynth.Static }, { "Ransom", SoundSynth.Laugh },
            { "Giant", SoundSynth.Boom }, { "NotepadLetter", SoundSynth.Whisper }, { "CursorPossession", SoundSynth.Drone },
            { "WindowConga", SoundSynth.Laugh }, { "Melt", SoundSynth.Meow }, { "Shatter", SoundSynth.Glitch },
            { "Flip", SoundSynth.Whoosh }, { "Eaten", SoundSynth.Splat }, { "TheCatLeaves", SoundSynth.Meow },
            { "WrongCat", SoundSynth.Meow }, { "MemoryCallback", SoundSynth.Whisper },
            { "Toasts", SoundSynth.Ding }, { "NotResponding", SoundSynth.Glitch }, { "FakeUpdate", SoundSynth.Ding },
            { "Captcha", SoundSynth.Ding }, { "Hacker", SoundSynth.Static }, { "WrongClock", SoundSynth.Tick },
            { "FakeDeath", SoundSynth.Heartbeat }, { "Platformer", SoundSynth.Boing }, { "CaretSitter", SoundSynth.Squeak },
            { "Mitosis", SoundSynth.Squelch }, { "Sneeze", SoundSynth.Whisper }, { "Hiccup", SoundSynth.Hic }, { "Egg", SoundSynth.Creak },
        };

        /// <summary>The ghost's echoing voice: every line it says (babble or speech) gets repeats.</summary>
        public static volatile bool Echo;

        private static bool On => !_broken && _out != null && Plugin.Sounds.Value && Plugin.Volume.Value > 0.001f;

        public static void Init()
        {
            try
            {
                _soundsDir = Path.Combine(Path.GetDirectoryName(typeof(Sfx).Assembly.Location) ?? "", "sounds");
                ApplyVolume();
                Plugin.Volume.SettingChanged += (_, __) => ApplyVolume();
                Plugin.Sounds.SettingChanged += (_, __) => { if (!Plugin.Sounds.Value) { Speech.Cancel(); Mix.StopAll(); } _loopName = null; ApplyVolume(); };
                var wave = new WaveOut(Mix);
                if (!wave.Start()) { _broken = true; return; }
                _out = wave;
                int overrides = Directory.Exists(_soundsDir) ? Directory.GetFiles(_soundsDir, "*.wav").Length : 0;
                Plugin.Log.LogInfo($"sfx: ready via waveOut ({overrides} override .wav files in {_soundsDir})");
            }
            catch (Exception e) { Fail(e); }
        }

        public static void Shutdown()
        {
            try { Speech.Shutdown(); } catch { }
            try { _out?.Dispose(); } catch { }
            _out = null;
        }

        /// <summary>Plays a named sound; rate-limited per sound so a rocket storm doesn't become white noise.</summary>
        public static void Play(string name, float gain = 1f, float minInterval = 0.08f)
        {
            if (!On || name == null) return;
            float now = Time.unscaledTime;
            if (LastPlayed.TryGetValue(name, out float last) && now - last < minInterval) return;
            LastPlayed[name] = now;
            var variants = Get(name);
            if (variants != null) Mix.Play(variants[Rng.Next(variants.Length)], gain);
        }

        /// <summary>Gibberish voice for a speech bubble.</summary>
        public static void Speak(string text)
        {
            if (!On || string.IsNullOrEmpty(text)) return;
            var kind = VoiceRules.Choose(Plugin.Voice.Value, Rng.NextDouble(), Speech.Available);
            if (kind == VoiceKind.None) return;
            if (kind == VoiceKind.Speech && SpeechText.Clean(text) != null) { Speech.Say(text); return; }
            var voice = SoundSynth.VoiceFor(text);
            if (voice == SoundSynth.Voice.Shout && Rng.NextDouble() < 0.35) { Play(SoundSynth.Scream, 0.8f, 1f); return; }
            if (Rng.NextDouble() < 0.05) voice = SoundSynth.Voice.Demon; // sometimes something else answers
            float now = Time.unscaledTime;
            if (LastPlayed.TryGetValue("babble", out float last) && now - last < 0.3f) return;
            LastPlayed["babble"] = now;
            try
            {
                var s = SoundSynth.Babble(text, Rng.Next(), voice);
                Mix.Play(Echo ? SoundSynth.Echo(s) : s, 0.7f);
            }
            catch (Exception e) { Fail(e); }
        }

        public static void ForEvent(string eventName)
        {
            if (eventName != null && EventSounds.TryGetValue(eventName, out var s)) Play(s, 1f, 0.5f);
        }

        /// <summary>A looping bed (the stalker's drone). One at a time; StopLoop ends it.</summary>
        public static void Loop(string name)
        {
            if (!On || _loopName == name) return;
            var variants = Get(name);
            if (variants == null) return;
            Mix.SetLoop(variants[0], 0.6f);
            _loopName = name;
        }

        public static void StopLoop()
        {
            Mix.StopLoop();
            _loopName = null;
        }

        /// <summary>Plays already-made samples (the speech voice). Safe from any thread.</summary>
        internal static void PlayRaw(float[] samples, float gain)
        {
            if (!On || samples == null) return;
            Mix.Play(Echo ? SoundSynth.Echo(samples) : samples, gain);
        }

        public static void StopAll()
        {
            Speech.Cancel();
            Mix.StopAll();
            _loopName = null;
        }

        public static void PlayRandom() => Play(SoundSynth.All[Rng.Next(SoundSynth.All.Length)], 1f, 0f);

        // ---------------- internals ----------------

        private static void ApplyVolume() => Mix.Master = Plugin.Sounds.Value ? Plugin.Volume.Value : 0f;

        private static float[][] Get(string name)
        {
            if (Sounds.TryGetValue(name, out var s)) return s;
            try
            {
                string file = Path.Combine(_soundsDir ?? "", name + ".wav");
                if (File.Exists(file) && WavReader.TryRead(File.ReadAllBytes(file), out var wav, out int rate))
                {
                    s = new[] { Mixer.Resample(wav, rate, SoundSynth.Rate) };
                    Plugin.Log.LogInfo($"sfx: {name} replaced by {file}");
                }
                else
                {
                    s = new float[Variants][];
                    for (int v = 0; v < Variants; v++) s[v] = SoundSynth.Make(name, Rng.Next());
                }
            }
            catch (Exception e) { Fail(e); return null; }
            Sounds[name] = s;
            return s;
        }

        private static void Fail(Exception e)
        {
            if (_broken) return;
            _broken = true;
            Plugin.Log.LogError($"sfx: sound failed, going silent: {e}");
        }
    }
}
