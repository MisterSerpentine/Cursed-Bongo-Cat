using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Text;
using System.Threading;
using CursedBongo.Core;

namespace CursedBongo
{
    /// <summary>
    /// The cat's Windows text-to-speech voice. Lines are rendered to a WAV in %TEMP%\CursedBongo on one background
    /// thread (SAPI by COM late binding, else a hidden PowerShell System.Speech process), read back, deleted, and
    /// played through Sfx's mixer so volume, mute and F10 apply. Local only. Any failure turns it off for the
    /// session and the cat babbles instead.
    /// </summary>
    public static class Speech
    {
        private const int MaxPending = 3;
        private const int CacheSize = 64;
        private const int LineTimeoutMs = 10000;

        private static readonly object Lock = new object();
        private static readonly Queue<(string text, int gen)> Pending = new Queue<(string, int)>();
        private static readonly Dictionary<string, float[]> Cache = new Dictionary<string, float[]>();
        private static Thread _worker;
        private static volatile bool _failed;
        private static volatile bool _stopping;
        private static volatile int _generation;
        private static long _busySinceTicks; // 0 = idle
        private static int _fileCounter;
        private static readonly FailStreak FailedRenders = new FailStreak(3);

        private static object _sapiVoice;      // SAPI.SpVoice, when COM works
        private static Process _ps;            // the PowerShell fallback
        private static string _dir;

        public static string Status { get; private set; } = "idle";

        /// <summary>False once the voice failed or none is installed: Sfx then babbles.</summary>
        public static bool Available
        {
            get
            {
                if (_failed) return false;
                long since = Interlocked.Read(ref _busySinceTicks);
                if (since != 0 && DateTime.UtcNow.Ticks - since > TimeSpan.FromMilliseconds(LineTimeoutMs * 2).Ticks)
                    Fail("a line took too long");
                return !_failed;
            }
        }

        /// <summary>Speaks the line when it's ready (usually within a second; instantly when cached).</summary>
        public static void Say(string text)
        {
            string clean = SpeechText.Clean(text);
            if (clean == null || !Available) return;
            int gen = _generation;
            lock (Lock)
            {
                if (Cache.TryGetValue(clean, out var cached)) { Sfx.PlayRaw(cached, 0.9f); return; }
                if (Pending.Count >= MaxPending) return;
                Pending.Enqueue((clean, gen));
                Monitor.Pulse(Lock);
                if (_worker == null)
                {
                    _worker = new Thread(Work) { IsBackground = true, Name = "CursedBongo speech" };
                    try { _worker.SetApartmentState(ApartmentState.STA); } catch { }
                    _worker.Start();
                }
            }
        }

        /// <summary>Drops queued lines and anything still rendering (F10, Sounds off).</summary>
        public static void Cancel()
        {
            Interlocked.Increment(ref _generation);
            lock (Lock) Pending.Clear();
        }

        public static void Shutdown()
        {
            _stopping = true;
            Cancel();
            lock (Lock) Monitor.PulseAll(Lock);
            KillPs();
        }

        // ---------------- worker ----------------

        private static void Work()
        {
            try
            {
                _dir = Path.Combine(Path.GetTempPath(), "CursedBongo");
                Directory.CreateDirectory(_dir);
                Status = "starting";
                if (!StartSapi() && !StartPowerShell()) return;
                while (!_stopping && !_failed)
                {
                    (string text, int gen) job;
                    lock (Lock)
                    {
                        while (Pending.Count == 0 && !_stopping) Monitor.Wait(Lock);
                        if (_stopping) return;
                        job = Pending.Dequeue();
                    }
                    if (job.gen != _generation) continue;
                    float[] samples = Render(job.text);
                    if (samples == null) continue;
                    lock (Lock)
                    {
                        if (Cache.Count >= CacheSize) Cache.Clear();
                        Cache[job.text] = samples;
                    }
                    if (job.gen == _generation) Sfx.PlayRaw(samples, 0.9f);
                }
            }
            catch (Exception e) { Fail(e.Message); }
            finally { KillPs(); }
        }

        private static float[] Render(string text)
        {
            string file = Path.Combine(_dir, $"speech_{Interlocked.Increment(ref _fileCounter)}.wav");
            Interlocked.Exchange(ref _busySinceTicks, DateTime.UtcNow.Ticks);
            try
            {
                bool ok = _sapiVoice != null ? SapiRender(text, file) : PsRender(text, file);
                if (ok && File.Exists(file) && WavReader.TryRead(File.ReadAllBytes(file), out var wav, out int rate) && wav.Length > 0)
                {
                    FailedRenders.Succeed();
                    return Mixer.Resample(wav, rate, SoundSynth.Rate);
                }
                if (FailedRenders.Fail()) Fail("lines keep failing to render");
                return null;
            }
            catch (Exception e) { Fail(e.Message); return null; }
            finally
            {
                Interlocked.Exchange(ref _busySinceTicks, 0);
                try { if (File.Exists(file)) File.Delete(file); } catch { }
            }
        }

        // ---------------- SAPI by COM late binding ----------------

        private static bool StartSapi()
        {
            try
            {
                var t = Type.GetTypeFromProgID("SAPI.SpVoice");
                if (t == null) return false;
                var voice = Activator.CreateInstance(t);
                var voices = Call(voice, "GetVoices", BindingFlags.InvokeMethod);
                int count = Convert.ToInt32(Call(voices, "Count", BindingFlags.GetProperty));
                if (count == 0) { Fail("no voice installed", "no voice"); return false; }
                _sapiVoice = voice;
                string probe = Path.Combine(_dir, "speech_probe.wav");
                bool ok = SapiRender("hi", probe);
                try { File.Delete(probe); } catch { }
                if (!ok) { _sapiVoice = null; return false; }
                Status = "sapi";
                Plugin.Log.LogInfo("speech: using SAPI");
                return true;
            }
            catch (Exception e)
            {
                _sapiVoice = null;
                Plugin.Log.LogInfo($"speech: SAPI unavailable ({e.GetType().Name}), trying PowerShell");
                return false;
            }
        }

        private static bool SapiRender(string text, string file)
        {
            var st = Type.GetTypeFromProgID("SAPI.SpFileStream");
            var stream = Activator.CreateInstance(st);
            try
            {
                Call(stream, "Open", BindingFlags.InvokeMethod, file, 3 /* SSFMCreateForWrite */, false);
                _sapiVoice.GetType().InvokeMember("AudioOutputStream", BindingFlags.SetProperty | BindingFlags.PutRefDispProperty, null, _sapiVoice, new[] { stream });
                Call(_sapiVoice, "Speak", BindingFlags.InvokeMethod, text, 0);
            }
            finally { try { Call(stream, "Close", BindingFlags.InvokeMethod); } catch { } }
            return new FileInfo(file).Length > 44;
        }

        private static object Call(object o, string name, BindingFlags kind, params object[] args) =>
            o.GetType().InvokeMember(name, kind, null, o, args);

        // ---------------- PowerShell fallback ----------------

        // A plain, readable one-line -Command (no -EncodedCommand, no hidden-window flag, no file written): it loads
        // System.Speech, then for each stdin line (base64 UTF-8 "path TAB text", see SpeechWire) writes one WAV.
        // Kept free of double quotes so it fits inside one quoted argument.
        private const string PsScript =
            "$ErrorActionPreference='Stop'; $ProgressPreference='SilentlyContinue'; " +
            "Add-Type -AssemblyName System.Speech; " +
            "$s = New-Object System.Speech.Synthesis.SpeechSynthesizer; " +
            "if ($s.GetInstalledVoices().Count -eq 0) { [Console]::Out.WriteLine('novoice'); [Console]::Out.Flush(); exit }; " +
            "[Console]::Out.WriteLine('ready'); [Console]::Out.Flush(); " +
            "while ($true) { " +
            "$l = [Console]::In.ReadLine(); if ($l -eq $null) { break }; " +
            "try { $p = [Text.Encoding]::UTF8.GetString([Convert]::FromBase64String($l)); $i = $p.IndexOf([char]9); " +
            "$s.SetOutputToWaveFile($p.Substring(0, $i)); $s.Speak($p.Substring($i + 1)); $s.SetOutputToNull(); [Console]::Out.WriteLine('ok') } " +
            "catch { try { $s.SetOutputToNull() } catch {}; [Console]::Out.WriteLine('err') }; " +
            "[Console]::Out.Flush() }";

        private static bool StartPowerShell()
        {
            try
            {
                var psi = new ProcessStartInfo("powershell.exe", "-NoProfile -NonInteractive -Command \"" + PsScript + "\"")
                {
                    UseShellExecute = false, CreateNoWindow = true,
                    RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
                };
                _ps = Process.Start(psi);
                if (_ps == null) { Fail("powershell did not start"); return false; }
                _ps.ErrorDataReceived += (_, __) => { };
                _ps.BeginErrorReadLine();
                // PowerShell may print noise (e.g. "#< CLIXML") before the script's first word.
                string first = null;
                var until = DateTime.UtcNow.AddMilliseconds(LineTimeoutMs * 2);
                while (DateTime.UtcNow < until)
                {
                    first = ReadLine((int)Math.Max(1, (until - DateTime.UtcNow).TotalMilliseconds));
                    if (first == null || first == "ready" || first == "novoice") break;
                }
                if (first == "novoice") { Fail("no voice installed", "no voice"); return false; }
                if (first != "ready") { Fail($"powershell said '{first ?? "nothing"}'"); return false; }
                Status = "powershell";
                Plugin.Log.LogInfo("speech: using PowerShell System.Speech");
                return true;
            }
            catch (Exception e) { Fail(e.Message); return false; }
        }

        private static bool PsRender(string text, string file)
        {
            if (_ps == null || _ps.HasExited) { Fail("powershell exited"); return false; }
            _ps.StandardInput.WriteLine(SpeechWire.Encode(file, text));
            _ps.StandardInput.Flush();
            string reply = ReadLine(LineTimeoutMs);
            while (reply != null && reply != "ok" && reply != "err") reply = ReadLine(LineTimeoutMs);
            if (reply == "ok") return true;
            if (reply == null) Fail("powershell timed out");
            return false;
        }

        /// <summary>One stdout line, or null on timeout/exit.</summary>
        private static string ReadLine(int timeoutMs)
        {
            var p = _ps;
            if (p == null) return null;
            var task = p.StandardOutput.ReadLineAsync();
            return task.Wait(timeoutMs) ? task.Result?.Trim() : null;
        }

        private static void KillPs()
        {
            var p = _ps;
            _ps = null;
            if (p == null) return;
            try { p.StandardInput.Close(); } catch { }
            try { if (!p.WaitForExit(500)) p.Kill(); } catch { }
            try { p.Dispose(); } catch { }
        }

        private static void Fail(string why, string status = "off")
        {
            if (_failed) return;
            _failed = true;
            Status = status;
            Plugin.Log.LogWarning($"speech: Windows voice off for this session, babbling instead ({why})");
            lock (Lock) Pending.Clear();
            KillPs();
        }
    }
}
