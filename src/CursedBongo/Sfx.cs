using System;
using System.Collections.Generic;
using System.IO;
using CursedBongo.Core;
using UnityEngine;

namespace CursedBongo
{
    /// <summary>
    /// Plays the cat's synthesized sounds (local only, never sent to the party). A .wav named after a sound in
    /// BepInEx\plugins\CursedBongo\sounds replaces it. Respects the Sound settings live.
    /// </summary>
    public static class Sfx
    {
        private const int Voices = 10;
        private const int Variants = 3;

        private static readonly Dictionary<string, AudioClip[]> Clips = new Dictionary<string, AudioClip[]>();
        private static readonly Dictionary<string, float> LastPlayed = new Dictionary<string, float>();
        private static readonly System.Random Rng = new System.Random();
        private static AudioSource[] _voices;
        private static float[] _voiceGain;
        private static AudioSource _loop;
        private static string _loopName;
        private static int _next;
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
        };

        private static bool On => !_broken && _voices != null && Plugin.Sounds.Value && Plugin.Volume.Value > 0.001f;

        public static void Init(GameObject host)
        {
            try
            {
                _soundsDir = Path.Combine(Path.GetDirectoryName(typeof(Sfx).Assembly.Location) ?? "", "sounds");
                _voices = new AudioSource[Voices];
                _voiceGain = new float[Voices];
                for (int i = 0; i < Voices; i++) _voices[i] = host.AddComponent<AudioSource>();
                _loop = host.AddComponent<AudioSource>();
                _loop.loop = true;
                Plugin.Volume.SettingChanged += (_, __) => ApplyVolume();
                Plugin.Sounds.SettingChanged += (_, __) => { if (!Plugin.Sounds.Value) StopLoop(); ApplyVolume(); };
                int overrides = Directory.Exists(_soundsDir) ? Directory.GetFiles(_soundsDir, "*.wav").Length : 0;
                Plugin.Log.LogInfo($"sfx: ready ({overrides} override .wav files in {_soundsDir})");
            }
            catch (Exception e)
            {
                _broken = true;
                Plugin.Log.LogError($"sfx: audio unavailable, the cat will be silent: {e}");
            }
        }

        /// <summary>Plays a named sound; rate-limited per sound so a rocket storm doesn't become white noise.</summary>
        public static void Play(string name, float gain = 1f, float minInterval = 0.08f)
        {
            if (!On || name == null) return;
            float now = Time.unscaledTime;
            if (LastPlayed.TryGetValue(name, out float last) && now - last < minInterval) return;
            LastPlayed[name] = now;
            var clips = Get(name);
            if (clips == null) return;
            PlayClip(clips[Rng.Next(clips.Length)], gain);
        }

        /// <summary>Gibberish voice for a speech bubble.</summary>
        public static void Speak(string text)
        {
            if (!On || !Plugin.Babble.Value || string.IsNullOrEmpty(text)) return;
            var voice = SoundSynth.VoiceFor(text);
            if (voice == SoundSynth.Voice.Shout && Rng.NextDouble() < 0.35) { Play(SoundSynth.Scream, 0.8f, 1f); return; }
            if (Rng.NextDouble() < 0.05) voice = SoundSynth.Voice.Demon; // sometimes something else answers
            float now = Time.unscaledTime;
            if (LastPlayed.TryGetValue("babble", out float last) && now - last < 0.3f) return;
            LastPlayed["babble"] = now;
            try { PlayClip(MakeClip("babble", SoundSynth.Babble(text, Rng.Next(), voice), SoundSynth.Rate), 0.7f); }
            catch (Exception e) { Fail(e); }
        }

        public static void ForEvent(string eventName)
        {
            if (eventName != null && EventSounds.TryGetValue(eventName, out var s)) Play(s, 1f, 0.5f);
        }

        /// <summary>A looping bed (the stalker's heartbeat drone). One at a time; StopLoop ends it.</summary>
        public static void Loop(string name)
        {
            if (!On || _loopName == name) return;
            var clips = Get(name);
            if (clips == null) return;
            _loop.clip = clips[0];
            _loopName = name;
            ApplyVolume();
            _loop.Play();
        }

        public static void StopLoop()
        {
            if (_loop == null || _loopName == null) return;
            _loop.Stop();
            _loopName = null;
        }

        public static void StopAll()
        {
            StopLoop();
            if (_voices != null) foreach (var v in _voices) if (v) v.Stop();
        }

        public static void PlayRandom() => Play(SoundSynth.All[Rng.Next(SoundSynth.All.Length)], 1f, 0f);

        // ---------------- internals ----------------

        private static void PlayClip(AudioClip clip, float gain)
        {
            if (clip == null) return;
            int i = _next;
            _next = (_next + 1) % Voices;
            var src = _voices[i];
            src.Stop();
            if (src.clip && src.clip.name == "babble") UnityEngine.Object.Destroy(src.clip); // one-off speech clips
            src.clip = clip;
            _voiceGain[i] = gain;
            src.volume = Plugin.Volume.Value * gain;
            src.Play();
        }

        private static void ApplyVolume()
        {
            if (_voices == null) return;
            float v = Plugin.Sounds.Value ? Plugin.Volume.Value : 0f;
            for (int i = 0; i < Voices; i++) if (_voices[i]) _voices[i].volume = v * _voiceGain[i];
            if (_loop) _loop.volume = v * 0.6f;
        }

        private static AudioClip[] Get(string name)
        {
            if (Clips.TryGetValue(name, out var c)) return c;
            try
            {
                string file = Path.Combine(_soundsDir ?? "", name + ".wav");
                if (File.Exists(file) && WavReader.TryRead(File.ReadAllBytes(file), out var wav, out int rate))
                {
                    c = new[] { MakeClip(name, wav, rate) };
                    Plugin.Log.LogInfo($"sfx: {name} replaced by {file}");
                }
                else
                {
                    c = new AudioClip[Variants];
                    for (int v = 0; v < Variants; v++) c[v] = MakeClip(name, SoundSynth.Make(name, Rng.Next()), SoundSynth.Rate);
                }
            }
            catch (Exception e) { Fail(e); return null; }
            Clips[name] = c;
            return c;
        }

        private static AudioClip MakeClip(string name, float[] samples, int rate)
        {
            // This Unity build strips AudioClip.SetData; the PCM reader callback is the only way in.
            var feeder = new Feeder(samples);
            var clip = AudioClip.Create(name, samples.Length, 1, rate, false, feeder.Read, feeder.SetPosition);
            clip.hideFlags = HideFlags.DontUnloadUnusedAsset;
            return clip;
        }

        private static void Fail(Exception e)
        {
            if (_broken) return;
            _broken = true;
            Plugin.Log.LogError($"sfx: sound failed, going silent: {e}");
        }

        private sealed class Feeder
        {
            private readonly float[] _s;
            private int _pos;
            public Feeder(float[] s) { _s = s; }
            public void SetPosition(int p) => _pos = p;
            public void Read(float[] data)
            {
                for (int i = 0; i < data.Length; i++) data[i] = _pos < _s.Length ? _s[_pos++] : 0f;
            }
        }
    }
}
