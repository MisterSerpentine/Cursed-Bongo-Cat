using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using CursedBongo.Core;
using UnityEngine;

namespace CursedBongo
{
    /// <summary>
    /// The cat's brain. Decides on its own when the next event happens and which one, escalates over time and
    /// across sessions, pauses for fullscreen apps and the panic key, and always cleans up after an event.
    /// </summary>
    public sealed class Takeover
    {
        private const float PanicPauseSeconds = 600f;
        private const float MaxEventSeconds = 150f;
        private static readonly string[] ShellClasses = { "Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd" };

        private readonly EventContext _c;
        private readonly Dictionary<string, CatEvent> _byName;
        private readonly Director _director;
        private readonly ControlMeter _meter;
        private readonly string _memoryPath;
        private readonly uint _ownPid = (uint)System.Diagnostics.Process.GetCurrentProcess().Id;

        private Coroutine _running;
        private CatEvent _current;
        private float _now, _nextEvent = 20f, _pausedUntil, _nextFullscreenCheck, _eventStarted, _sessionPeak, _savedMinutesAt;
        private bool _fullscreen;
        private string _forceOnce;

        public bool Running => _running != null;
        public float Control => _meter.Value;

        /// <summary>Things outside the takeover that should hold it off (the stalker, the nuclear show).</summary>
        public Func<bool> Blocked = () => false;

        public Takeover(EventContext ctx, IReadOnlyList<CatEvent> catalog, string memoryPath)
        {
            _c = ctx;
            _byName = catalog.ToDictionary(e => e.Spec.Name);
            _director = new Director(catalog.Select(e => e.Spec).ToList(), new System.Random());
            _memoryPath = memoryPath;

            ctx.R.Cat.OnTap.AddListener(_ =>
            {
                ctx.RecentTaps.Add(Time.unscaledTime);
                if (ctx.RecentTaps.Count > 40) ctx.RecentTaps.RemoveAt(0);
            });

            var mem = SessionMemory.Load(memoryPath);
            float start = SessionMemory.StartingControl(mem);
            mem.Sessions++;
            ctx.Memory = mem;
            _meter = new ControlMeter(start);
            _sessionPeak = start;
            SaveMemory();
            Plugin.Log.LogInfo($"takeover: {catalog.Count} events, session {mem.Sessions}, control starts at {start:0}");
            if (catalog.Count < 30) Plugin.Log.LogWarning($"takeover: only {catalog.Count} events (want 30+)");
        }

        public void Tick(float dt, bool raging)
        {
            _now += dt;
            if (!Plugin.Takeover.Value || Plugin.ChaosLevel.Value <= 0) { if (Running) AbortCurrent(); return; }

            _meter.Tick(dt, _c.Intensity, raging);
            if (_meter.Value > _sessionPeak) _sessionPeak = _meter.Value;

            if (_now >= _nextFullscreenCheck)
            {
                _nextFullscreenCheck = _now + 1f;
                bool fs = ForegroundIsFullscreen();
                if (fs != _fullscreen) Plugin.Log.LogInfo(fs ? "takeover: fullscreen app, pausing" : "takeover: fullscreen gone, resuming");
                _fullscreen = fs;
                if (fs && Running) AbortCurrent();
            }

            if (Running)
            {
                FollowSpeech();
                if (_now - _eventStarted > MaxEventSeconds) { Plugin.Log.LogWarning($"takeover: {_current?.Spec.Name} ran too long, aborting"); AbortCurrent(); }
                return;
            }
            if (_fullscreen || _now < _pausedUntil || Blocked()) return;
            if (_now < _nextEvent && _forceOnce == null) return;

            StartNext();
        }

        /// <summary>Dev: run this event next, once.</summary>
        public void ForceNext(string name) { _forceOnce = name; _pausedUntil = 0f; }

        private void StartNext()
        {
            _c.Desk.Refresh();
            var a = new Abilities
            {
                Monitors = Plugin.MultiMonitor.Value == MultiMonitorMode.Off ? 1 : _c.Desk.Layout.Monitors.Count,
                StretchOk = _c.Desk.StretchAvailable,
                RealTricks = Plugin.RealWorldTricks.Value,
                Sessions = _c.Memory.Sessions,
            };
            string forced = _forceOnce ?? (string.IsNullOrEmpty(Plugin.DebugEvent.Value) ? null : Plugin.DebugEvent.Value.Trim());
            _forceOnce = null;

            var spec = _director.Pick(_now, _meter.Tier, a, forced);
            bool debugging = !string.IsNullOrEmpty(Plugin.DebugEvent.Value);
            _nextEvent = _now + (debugging ? 5f : _director.NextGap(_meter.Value, _c.Intensity));
            if (spec == null || !_byName.TryGetValue(spec.Name, out var ev)) return;

            _director.Record(spec, _now);
            _meter.Add(2f);
            _c.Memory.Seen.Add(spec.Name);
            Plugin.Log.LogInfo($"takeover: {spec.Name} (control {_meter.Value:0}, tier {_meter.Tier})");
            _current = ev;
            _eventStarted = _now;
            BongoCat.OnDemandRenderHelper.Instance?.ResumeRendering();
            CaptureSpeech();
            _running = _c.Host.StartCoroutine(Wrap(ev));
        }

        // The speech bubble belongs to the cat's frame, not the cat: while an event moves the cat around,
        // keep the bubble at the same offset from it, and put it back afterwards.
        private Transform _speech;
        private Vector3 _speechStartWorld, _rootStartWorld, _speechLocal;

        private void CaptureSpeech()
        {
            _speech = _c.R.Speech ? _c.R.Speech.transform : null;
            if (!_speech || !_c.Root) return;
            _speechStartWorld = _speech.position;
            _rootStartWorld = _c.Root.position;
            _speechLocal = _speech.localPosition;
            var s = _speech; var local = _speechLocal;
            _c.OnCleanUp.Add(() => { if (s) s.localPosition = local; });
        }

        private void FollowSpeech()
        {
            if (!_speech || !_c.Root) return;
            _speech.position = _speechStartWorld + (_c.Root.position - _rootStartWorld);
        }

        private IEnumerator Wrap(CatEvent ev)
        {
            IEnumerator it;
            try { it = ev.Run(_c); }
            catch (Exception e) { Plugin.Log.LogError($"takeover: {ev.Spec.Name} failed to start: {e}"); Finish(); yield break; }

            while (true)
            {
                object cur;
                try
                {
                    if (!it.MoveNext()) break;
                    cur = it.Current;
                }
                catch (Exception e) { Plugin.Log.LogError($"takeover: {ev.Spec.Name} crashed: {e}"); break; }
                yield return cur;
            }
            Finish();
        }

        private void Finish()
        {
            _c.CleanUp();
            _running = null;
            _current = null;
        }

        /// <summary>Stops the running event (if any) and puts everything back.</summary>
        public void AbortCurrent()
        {
            if (_running != null) { _c.Host.StopCoroutine(_running); Plugin.Log.LogInfo($"takeover: aborted {_current?.Spec.Name}"); }
            _running = null;
            _current = null;
            _c.CleanUp();
        }

        public void Panic()
        {
            AbortCurrent();
            _pausedUntil = _now + PanicPauseSeconds;
            _c.Say(Lines.Panic.Next());
            Plugin.Log.LogInfo("takeover: panic, pausing 10 minutes");
        }

        public void SaveMemory()
        {
            try
            {
                var m = _c.Memory;
                m.TotalMinutes += (_now - _savedMinutesAt) / 60.0;
                _savedMinutesAt = _now;
                m.LastPeak = _sessionPeak;
                SessionMemory.Save(_memoryPath, m);
            }
            catch (Exception e) { Plugin.Log.LogWarning($"takeover: could not save memory: {e.Message}"); }
        }

        private bool ForegroundIsFullscreen()
        {
            try
            {
                var fg = Native.Foreground();
                if (fg == IntPtr.Zero || Native.Pid(fg) == _ownPid) return false;
                if (ShellClasses.Contains(Native.ClassName(fg))) return false;
                var w = Native.WindowRect(fg);
                int i = _c.Desk.Layout.IndexAt((w.Left + w.Right) / 2, (w.Top + w.Bottom) / 2);
                return i >= 0 && RealTrickRules.IsFullscreen(w, _c.Desk.Layout.Monitors[i]);
            }
            catch { return false; }
        }
    }
}
