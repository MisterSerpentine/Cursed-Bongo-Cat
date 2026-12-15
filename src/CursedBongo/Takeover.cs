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

        private readonly EventContext _c;
        private readonly Dictionary<string, CatEvent> _byName;
        private readonly Director _director;
        private readonly ControlMeter _meter;
        private readonly string _memoryPath;

        private Coroutine _running;
        private CatEvent _current;
        private float _now, _nextEvent = 20f, _pausedUntil, _nextFullscreenCheck, _eventStarted, _sessionPeak, _savedMinutesAt;
        private bool _fullscreen, _greeted, _announced;
        private float _meanGap = 55f, _nextAppCheck, _nextMoodLine;

        /// <summary>The cat's mood, energy and urge to act: decides WHEN it does its own tricks, and leans WHICH.</summary>
        public CatMind Mind { get; }
        private string _forceOnce;

        public bool Running => _running != null;

        /// <summary>True while the running event came from a friend's trigger.</summary>
        public bool CurrentIsRemote { get; private set; }

        /// <summary>F10 pause or a fullscreen app (friends' triggers wait for neither).</summary>
        public bool PausedNow => Panicked || _fullscreen;

        /// <summary>Dev: don't start new events of the cat's own.</summary>
        public bool DevPaused;

        /// <summary>True during the 10-minute pause after F10.</summary>
        public bool Panicked => _now < _pausedUntil;
        public float Control => _meter.Value;

        /// <summary>Things outside the takeover that should hold it off (the stalker, the nuclear show).</summary>
        public Func<bool> Blocked = () => false;

        public Takeover(EventContext ctx, IReadOnlyList<CatEvent> catalog, string memoryPath)
        {
            _c = ctx;
            _byName = catalog.ToDictionary(e => e.Spec.Name);
            Catalog = catalog;
            _director = new Director(catalog.Select(e => e.Spec).ToList(), new System.Random());
            _memoryPath = memoryPath;

            Mind = new CatMind(new System.Random(), Hour);
            ctx.R.Cat.OnTap.AddListener(n =>
            {
                // The cat's own taps during a trick (drum solo, caret sitter) aren't you.
                if (!Running) Mind.Tap(n);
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
            // A friend's trigger runs even with the takeover off or at level 0 (the user decided that), so a running
            // event is supervised whatever the settings say; only the cat's own events stop when it's switched off.
            bool on = Plugin.Takeover.Value && Plugin.Chaos.Level > 0;
            if (!on && Running && !_exempt) AbortCurrent();
            if (!on && !Running) return;

            if (on)
            {
                _meter.Tick(dt, _c.Intensity, raging);
                if (_meter.Value > _sessionPeak) _sessionPeak = _meter.Value;
            }

            if (_now >= _nextFullscreenCheck)
            {
                _nextFullscreenCheck = _now + 1f;
                bool fs = _c.Real != null && _c.Real.IsForegroundFullscreen();
                if (fs != _fullscreen) Plugin.Log.LogInfo(fs ? "takeover: fullscreen app, pausing" : "takeover: fullscreen gone, resuming");
                _fullscreen = fs;
                if (fs && Running) AbortCurrent();
            }

            if (on)
            {
                _meanGap = Director.MeanGap(_meter.Value, _c.Intensity) * Plugin.Chaos.GapScale * DevGapScale;
                bool quiet = DevPaused || _fullscreen || Panicked || Blocked();
                Mind.Tick(dt, Hour, _meanGap, frozen: Running || quiet);
                if (!quiet && _now >= _nextAppCheck)
                {
                    _nextAppCheck = _now + 3f;
                    Mind.ForegroundApp(Win32.ForegroundProcessName());
                }
                if (!quiet && !Running && _now >= _nextMoodLine)
                {
                    string line = Mind.TakeLine();
                    if (line != null) { _c.Say(line); _nextMoodLine = _now + 8f; Plugin.Log.LogInfo($"mind: {Mind.Mood} says \"{line}\""); }
                }
            }

            if (Running)
            {
                FollowSpeech();
                if (_now - _eventStarted > MaxEventSeconds) { Plugin.Log.LogWarning($"takeover: {_current?.Spec.Name} ran too long, aborting"); AbortCurrent(); }
                return;
            }
            if (!on || DevPaused || _fullscreen || _now < _pausedUntil || Blocked()) return;
            if (_forceOnce == null)
            {
                if (_now < _nextEvent) return;
                if (!Debugging && !Mind.WantsToAct) return;
                // Sometimes the cat announces it's up to something, and acts a moment later.
                if (!Debugging && !_announced)
                {
                    _announced = true;
                    string intent = Mind.Intent();
                    if (intent != null) { _c.Say(intent); _nextEvent = _now + UnityEngine.Random.Range(2f, 4f); return; }
                }
            }

            StartNext();
        }

        /// <summary>What this PC and session can do right now (real-world tricks also need a level that allows them).</summary>
        public Abilities CurrentAbilities() => new Abilities
        {
            Monitors = Plugin.MultiMonitor.Value == MultiMonitorMode.Off ? 1 : _c.Desk.Layout.Monitors.Count,
            StretchOk = _c.Desk.StretchAvailable,
            RealTricks = Plugin.RealWorldTricks.Value && Plugin.Chaos.RealTricksAllowed,
            Sessions = _c.Memory.Sessions,
        };

        /// <summary>Dev: run this event next, once.</summary>
        public void ForceNext(string name) { _forceOnce = name; _pausedUntil = 0f; }

        private void StartNext()
        {
            if (!_greeted)
            {
                // First thing in a session: if the cat remembers you, it says so, then gets to work.
                _greeted = true;
                if (_c.Memory.Sessions > 1)
                {
                    string hi = Lines.Greeting(_c.Memory);
                    _c.Say(hi);
                    Plugin.Log.LogInfo($"takeover: greeting \"{hi}\"");
                    _nextEvent = _now + 4f;
                    return;
                }
            }

            _c.Desk.Refresh();
            var p = Plugin.Chaos;
            var a = CurrentAbilities();
            string forced = _forceOnce ?? (string.IsNullOrEmpty(Plugin.DebugEvent.Value) ? null : Plugin.DebugEvent.Value.Trim());
            _forceOnce = null;

            // The level's tier floor only changes what the director may pick: the meter (and the peak the cat
            // remembers for next session) stays its own value.
            var spec = _director.Pick(_now, EffectiveTier, a, forced, p.RareScale, s => Mind.Bias(s.Name));
            _announced = false;
            // The mind paces the cat; this is only a breather (or the fixed debug cadence).
            _nextEvent = _now + (Debugging ? 5f : 4f);
            if (spec == null || !_byName.TryGetValue(spec.Name, out var ev)) { _nextEvent = _now + 10f; return; }
            Mind.Acted();

            _director.Record(spec, _now);
            _meter.Add(ControlMeter.EventBump);
            _c.Memory.Seen.Add(spec.Name);
            Plugin.Log.LogInfo($"takeover: {spec.Name} (control {_meter.Value:0}, tier {_meter.Tier}, mood {Mind.Mood}, energy {Mind.Energy:0.00})");
            Launch(ev, false, false);
        }

        /// <param name="exempt">Keeps running with the takeover off (friends' triggers and dev runs).</param>
        private void Launch(CatEvent ev, bool remote, bool exempt)
        {
            _current = ev;
            CurrentIsRemote = remote;
            _exempt = exempt;
            _eventStarted = _now;
            Sfx.ForEvent(ev.Spec.Name);
            _c.HoldRendering();
            CaptureSpeech();
            var co = _c.Host.StartCoroutine(Wrap(ev));
            // An event can finish inside StartCoroutine (e.g. "no windows to bully" never yields). Finish() has then
            // already cleared _current; don't mark a finished event as running.
            if (_current == ev) _running = co;
        }

        /// <summary>
        /// Runs a friend's trigger (already approved by TriggerGate). It doesn't count as the cat's own idea: no control
        /// bump and no memory, but the cooldown is set. Never says who sent it.
        /// </summary>
        public void RunRemote(CatEvent ev)
        {
            _c.Desk.Refresh();
            _director.Record(ev.Spec, _now);
            Plugin.Log.LogInfo($"takeover: remote {ev.Spec.Name}");
            Launch(ev, true, true);
        }

        // ---------------- dev hooks (plain members; only the dev menu sets them) ----------------

        private bool _exempt;

        /// <summary>Dev: replaces the level's effective tier when 1-3 (0 = off).</summary>
        public int DevTierOverride;

        /// <summary>Dev: multiplier on the gap between the cat's own events.</summary>
        public float DevGapScale = 1f;

        public bool IgnoreCooldowns { get => _director.IgnoreCooldowns; set => _director.IgnoreCooldowns = value; }
        public CatEvent Current => _current;
        public float CurrentSeconds => _current != null ? _now - _eventStarted : 0f;
        public float NextEventIn => Debugging ? Math.Max(0f, _nextEvent - _now) : Math.Max(_nextEvent - _now, Mind.SecondsToAct(_meanGap));
        public float MeanGap => _meanGap;

        private static bool Debugging => !string.IsNullOrEmpty(Plugin.DebugEvent.Value);
        private static float Hour { get { var t = DateTime.Now; return t.Hour + t.Minute / 60f; } }
        public IReadOnlyList<string> History => _director.History;
        public int MeterTier => _meter.Tier;
        public int EffectiveTier => DevTierOverride > 0 ? DevTierOverride : Plugin.Chaos.EffectiveTier(_meter.Tier);
        public IReadOnlyList<CatEvent> Catalog { get; private set; }
        public SessionState Memory => _c.Memory;
        public float CooldownLeft(CatEvent ev) => _director.CooldownLeft(ev.Spec, _now);
        public void SetControl(float v) => _meter.Set(v);

        /// <summary>Dev: sets the peak the cat remembers for next session (SaveMemory writes the session peak).</summary>
        public void SetPeak(float v) { _sessionPeak = v; _c.Memory.LastPeak = v; }

        /// <summary>
        /// Dev: runs an event right now as the cat's own idea, ignoring tier, cooldown and the gap (but not what this
        /// PC can do). Returns null, or why it can't.
        /// </summary>
        public string RunNow(string name)
        {
            var ev = Find(name);
            if (ev == null) return "unknown event";
            AbortCurrent();
            _c.Desk.Refresh();
            var a = CurrentAbilities();
            if (!Director.NeedsMet(ev.Spec.Needs, a)) return "needs " + ev.Spec.Needs;
            _director.Record(ev.Spec, _now);
            _meter.Add(ControlMeter.EventBump);
            _c.Memory.Seen.Add(ev.Spec.Name);
            Plugin.Log.LogInfo($"takeover: dev {ev.Spec.Name}");
            Launch(ev, false, true);
            return null;
        }

        public CatEvent Find(string name) => name != null && _byName.TryGetValue(name, out var ev) ? ev : null;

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

        /// <summary>
        /// Runs the event, and every IEnumerator it yields, on ONE Unity coroutine. Unity would otherwise run yielded
        /// IEnumerators (Kidnap, Stretch, FadeOut, ...) as separate child coroutines that StopCoroutine doesn't stop,
        /// so an aborted event could keep moving the cursor or re-pinning the window.
        /// </summary>
        private IEnumerator Wrap(CatEvent ev)
        {
            var stack = new Stack<IEnumerator>();
            try { stack.Push(ev.Run(_c)); }
            catch (Exception e) { Plugin.Log.LogError($"takeover: {ev.Spec.Name} failed to start: {e}"); Finish(ev); yield break; }

            while (stack.Count > 0)
            {
                object cur;
                try
                {
                    var top = stack.Peek();
                    if (!top.MoveNext()) { stack.Pop(); continue; }
                    cur = top.Current;
                }
                catch (Exception e) { Plugin.Log.LogError($"takeover: {ev.Spec.Name} crashed: {e}"); break; }
                if (cur is IEnumerator nested) { stack.Push(nested); continue; }
                yield return cur;
            }
            Finish(ev);
        }

        /// <summary>An event ran to its end (not aborted).</summary>
        public Action<CatEvent> Completed;

        private void Finish(CatEvent ev)
        {
            if (_current != ev) return; // already aborted and cleaned up
            try { Completed?.Invoke(ev); } catch (Exception e) { Plugin.Log.LogWarning($"takeover: completed hook failed: {e.Message}"); }
            _c.CleanUp();
            _running = null;
            _current = null;
            CurrentIsRemote = false;
            _exempt = false;
        }

        /// <summary>Stops the running event (if any) and puts everything back.</summary>
        public void AbortCurrent()
        {
            if (_running != null) { _c.Host.StopCoroutine(_running); Plugin.Log.LogInfo($"takeover: aborted {_current?.Spec.Name}"); }
            _running = null;
            _current = null;
            CurrentIsRemote = false;
            _exempt = false;
            _c.CleanUp();
        }

        public void Panic()
        {
            Sfx.StopAll(); // also drops speech still rendering, so nothing plays after F10 (the panic line below still does)
            AbortCurrent();
            _pausedUntil = _now + PanicPauseSeconds;
            Mind.Panicked(PanicPauseSeconds);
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
    }
}
