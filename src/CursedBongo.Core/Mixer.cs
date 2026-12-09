using System;
using System.Collections.Generic;

namespace CursedBongo.Core
{
    /// <summary>
    /// Software mixer for the cat's sounds (mono, <see cref="SoundSynth.Rate"/> Hz). Bongo Cat ships with Unity's
    /// audio engine disabled, so the mod mixes its own voices and hands 16-bit PCM to Windows. Thread-safe:
    /// the game thread adds voices, the audio thread calls <see cref="Render"/>.
    /// </summary>
    public sealed class Mixer
    {
        public const int MaxVoices = 12;

        private sealed class Voice
        {
            public float[] Samples;
            public float Gain;
            public int Pos;
        }

        private readonly object _lock = new object();
        private readonly List<Voice> _voices = new List<Voice>();
        private Voice _loop;

        /// <summary>Master volume 0..1, applied at render time (so changes are heard immediately).</summary>
        public float Master { get; set; } = 1f;

        public int ActiveVoices { get { lock (_lock) return _voices.Count + (_loop != null ? 1 : 0); } }

        public void Play(float[] samples, float gain)
        {
            if (samples == null || samples.Length == 0) return;
            lock (_lock)
            {
                if (_voices.Count >= MaxVoices) _voices.RemoveAt(0); // the oldest gives way
                _voices.Add(new Voice { Samples = samples, Gain = gain });
            }
        }

        /// <summary>One looping bed at a time; replaces any current one.</summary>
        public void SetLoop(float[] samples, float gain)
        {
            lock (_lock) _loop = samples == null || samples.Length == 0 ? null : new Voice { Samples = samples, Gain = gain };
        }

        public void StopLoop() { lock (_lock) _loop = null; }

        public void StopAll()
        {
            lock (_lock) { _voices.Clear(); _loop = null; }
        }

        /// <summary>Mixes the next out.Length samples into out (overwrites it), soft-clipping the sum.</summary>
        public void Render(short[] output)
        {
            float master = Master < 0f ? 0f : Master > 1f ? 1f : Master;
            lock (_lock)
            {
                for (int i = 0; i < output.Length; i++)
                {
                    float sum = 0f;
                    for (int v = _voices.Count - 1; v >= 0; v--)
                    {
                        var voice = _voices[v];
                        sum += voice.Samples[voice.Pos++] * voice.Gain;
                        if (voice.Pos >= voice.Samples.Length) _voices.RemoveAt(v);
                    }
                    if (_loop != null)
                    {
                        sum += _loop.Samples[_loop.Pos] * _loop.Gain;
                        _loop.Pos = (_loop.Pos + 1) % _loop.Samples.Length;
                    }
                    sum *= master;
                    if (sum > 0.8f || sum < -0.8f) sum = (float)Math.Tanh(sum); // gentle limiter, only when loud
                    output[i] = (short)(Clamp(sum, -1f, 1f) * 32767f);
                }
            }
        }

        private static float Clamp(float v, float lo, float hi) => v < lo ? lo : v > hi ? hi : v;

        /// <summary>Linear resample (for .wav overrides at other rates).</summary>
        public static float[] Resample(float[] input, int fromRate, int toRate)
        {
            if (input == null || input.Length == 0 || fromRate <= 0 || toRate <= 0 || fromRate == toRate) return input;
            int n = Math.Max(1, (int)((long)input.Length * toRate / fromRate));
            var output = new float[n];
            double step = (double)fromRate / toRate;
            for (int i = 0; i < n; i++)
            {
                double src = i * step;
                int a = (int)src;
                int b = Math.Min(a + 1, input.Length - 1);
                float t = (float)(src - a);
                output[i] = input[Math.Min(a, input.Length - 1)] * (1f - t) + input[b] * t;
            }
            return output;
        }
    }
}
