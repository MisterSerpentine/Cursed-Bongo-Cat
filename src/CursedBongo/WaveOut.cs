using System;
using System.Runtime.InteropServices;
using System.Threading;
using CursedBongo.Core;

namespace CursedBongo
{
    /// <summary>
    /// Streams a <see cref="Mixer"/> to the default Windows output through winmm's waveOut, on a background
    /// thread. Bongo Cat's Unity build has its audio engine disabled (AudioSettings.outputSampleRate is 0),
    /// so Unity's AudioSource can't make a sound. Shows up as Bongo Cat in the Windows volume mixer.
    /// </summary>
    public sealed class WaveOut : IDisposable
    {
        [StructLayout(LayoutKind.Sequential, Pack = 2)]
        private struct WaveFormatEx
        {
            public ushort wFormatTag, nChannels;
            public uint nSamplesPerSec, nAvgBytesPerSec;
            public ushort nBlockAlign, wBitsPerSample, cbSize;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct WaveHdr
        {
            public IntPtr lpData;
            public uint dwBufferLength, dwBytesRecorded;
            public IntPtr dwUser;
            public uint dwFlags, dwLoops;
            public IntPtr lpNext, reserved;
        }

        [DllImport("winmm.dll")] private static extern int waveOutOpen(out IntPtr hwo, uint device, ref WaveFormatEx fmt, IntPtr cb, IntPtr inst, uint flags);
        [DllImport("winmm.dll")] private static extern int waveOutPrepareHeader(IntPtr hwo, IntPtr hdr, int size);
        [DllImport("winmm.dll")] private static extern int waveOutUnprepareHeader(IntPtr hwo, IntPtr hdr, int size);
        [DllImport("winmm.dll")] private static extern int waveOutWrite(IntPtr hwo, IntPtr hdr, int size);
        [DllImport("winmm.dll")] private static extern int waveOutReset(IntPtr hwo);
        [DllImport("winmm.dll")] private static extern int waveOutClose(IntPtr hwo);

        private const uint WaveMapper = 0xFFFFFFFF;
        private const uint WhdrDone = 0x1;
        private const int Buffers = 4;
        private const int BufferSamples = 1024; // ~46 ms each at 22050 Hz: ~0.1-0.2 s latency, no dropouts

        private static readonly int HdrSize = Marshal.SizeOf(typeof(WaveHdr));
        private static readonly int FlagsOffset = (int)Marshal.OffsetOf(typeof(WaveHdr), "dwFlags");

        private readonly Mixer _mixer;
        private readonly IntPtr[] _hdrs = new IntPtr[Buffers];
        private readonly IntPtr[] _data = new IntPtr[Buffers];
        private readonly bool[] _queued = new bool[Buffers];
        private IntPtr _hwo;
        private Thread _thread;
        private volatile bool _running;

        public WaveOut(Mixer mixer) { _mixer = mixer; }

        /// <summary>Opens the device and starts streaming. Returns false (and logs) if Windows refuses.</summary>
        public bool Start()
        {
            var fmt = new WaveFormatEx
            {
                wFormatTag = 1, nChannels = 1, nSamplesPerSec = SoundSynth.Rate, nAvgBytesPerSec = SoundSynth.Rate * 2,
                nBlockAlign = 2, wBitsPerSample = 16, cbSize = 0,
            };
            int err = waveOutOpen(out _hwo, WaveMapper, ref fmt, IntPtr.Zero, IntPtr.Zero, 0);
            if (err != 0) { Plugin.Log.LogError($"sfx: waveOutOpen failed ({err}), the cat will be silent"); _hwo = IntPtr.Zero; return false; }

            for (int i = 0; i < Buffers; i++)
            {
                _data[i] = Marshal.AllocHGlobal(BufferSamples * 2);
                _hdrs[i] = Marshal.AllocHGlobal(HdrSize);
                var hdr = new WaveHdr { lpData = _data[i], dwBufferLength = BufferSamples * 2 };
                Marshal.StructureToPtr(hdr, _hdrs[i], false);
                waveOutPrepareHeader(_hwo, _hdrs[i], HdrSize);
            }
            _running = true;
            _thread = new Thread(Pump) { IsBackground = true, Name = "CursedBongo audio", Priority = ThreadPriority.AboveNormal };
            _thread.Start();
            return true;
        }

        private void Pump()
        {
            var pcm = new short[BufferSamples];
            try
            {
                while (_running)
                {
                    bool wrote = false;
                    for (int i = 0; i < Buffers && _running; i++)
                    {
                        if (_queued[i] && (Marshal.ReadInt32(_hdrs[i], FlagsOffset) & WhdrDone) == 0) continue; // still playing
                        _mixer.Render(pcm);
                        Marshal.Copy(pcm, 0, _data[i], BufferSamples);
                        Marshal.WriteInt32(_hdrs[i], FlagsOffset, Marshal.ReadInt32(_hdrs[i], FlagsOffset) & ~(int)WhdrDone);
                        int err = waveOutWrite(_hwo, _hdrs[i], HdrSize);
                        if (err != 0) { Plugin.Log.LogError($"sfx: waveOutWrite failed ({err}), stopping audio"); _running = false; return; }
                        _queued[i] = true;
                        wrote = true;
                    }
                    if (!wrote) Thread.Sleep(5);
                }
            }
            catch (Exception e) { Plugin.Log.LogError($"sfx: audio thread died: {e}"); }
        }

        public void Dispose()
        {
            _running = false;
            try { _thread?.Join(500); } catch { }
            if (_hwo == IntPtr.Zero) return;
            waveOutReset(_hwo);
            for (int i = 0; i < Buffers; i++)
            {
                if (_hdrs[i] != IntPtr.Zero) { waveOutUnprepareHeader(_hwo, _hdrs[i], HdrSize); Marshal.FreeHGlobal(_hdrs[i]); }
                if (_data[i] != IntPtr.Zero) Marshal.FreeHGlobal(_data[i]);
            }
            waveOutClose(_hwo);
            _hwo = IntPtr.Zero;
        }
    }
}
