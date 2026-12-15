using System;
using CursedBongo.Core;
using DG.Tweening;
using UnityEngine;

namespace CursedBongo
{
    /// <summary>
    /// Keeps the cat living across every monitor between events (MultiMonitor = Auto): switches roaming on and off
    /// about once a second, re-stretches when the monitors change, and now and then moves the cat's resting spot.
    /// </summary>
    public sealed class RoamController
    {
        private const float ResetHoldSeconds = 30f;

        private readonly DesktopLayer _desk;
        private readonly MonoBehaviour _host;
        private readonly Func<bool> _busy, _panicked, _fullscreen;
        private readonly System.Random _rng = new System.Random();
        private float _next, _nextWander;
        private string _layoutKey;
        private static float _resetAt = float.NegativeInfinity;

        /// <param name="busy">An event, the F9 show or stalking is running: don't start, stop or wander now.</param>
        public RoamController(DesktopLayer desk, MonoBehaviour host, Func<bool> busy, Func<bool> panicked, Func<bool> fullscreen)
        {
            _desk = desk; _host = host; _busy = busy; _panicked = panicked; _fullscreen = fullscreen;
            _nextWander = Time.unscaledTime + RoamRules.NextWanderSeconds(_rng);
        }

        /// <summary>The game's F1 reset centres the cat on its window: go home first, and stay home for a bit.</summary>
        public static void OnReset()
        {
            _resetAt = Time.unscaledTime;
            DesktopLayer.Instance?.ReturnHomeNow();
        }

        public void Tick()
        {
            float now = Time.unscaledTime;
            if (now < _next) return;
            _next = now + 1f;
            if (_desk.Holding) return; // the game is switching screens: let it finish before stretching again

            if (_desk.CheckStretchLost()) _layoutKey = null; // roaming starts again on a later tick
            bool busy = _busy();
            _desk.Refresh(); // while stretched this only re-reads the monitors
            string key = string.Join("|", _desk.Layout.Monitors);

            bool panicked = _panicked(), fullscreen = _fullscreen();
            var inputs = new RoamInputs
            {
                ModeAuto = Plugin.MultiMonitor.Value == MultiMonitorMode.Auto,
                StretchHealthy = _desk.StretchHealthy,
                TakeoverOn = Plugin.Takeover.Value,
                LevelOn = Plugin.Chaos.Level > 0,
                Panicked = panicked,
                Fullscreen = fullscreen,
                MenuOpen = GameRefs.MenuOpen,
                RecentlyReset = now - _resetAt < ResetHoldSeconds,
                Monitors = _desk.Layout.Monitors.Count,
            };
            bool want = RoamRules.ShouldRoam(inputs);

            if (_desk.Roaming)
            {
                // Panic and fullscreen apps can't wait for an event to finish (the takeover aborts those anyway).
                if (!want && (!busy || panicked || fullscreen)) { _desk.StopRoaming(Why(inputs)); return; }
                if (!busy && _layoutKey != null && key != _layoutKey)
                {
                    Plugin.Log.LogInfo("desktop: monitors changed, re-stretching");
                    _desk.StopRoaming(); // starts again on the next tick with the new layout
                    _layoutKey = null;
                    return;
                }
                _desk.TrackAnchor();
                if (!busy && _desk.Stretched && now >= _nextWander) Wander(now);
            }
            else if (want && !busy)
            {
                _layoutKey = key;
                _host.StartCoroutine(_desk.StartRoaming());
            }
        }

        private static string Why(RoamInputs i) =>
            i.Panicked ? "panic" : i.Fullscreen ? "fullscreen app" : i.MenuOpen ? "game menu open" : i.RecentlyReset ? "F1 reset"
            : !i.ModeAuto ? "multi-monitor setting" : !i.TakeoverOn ? "takeover off" : !i.LevelOn ? "chaos level 0"
            : !i.StretchHealthy ? "stretch failed" : i.Monitors < 2 ? "one monitor" : "?";

        /// <summary>The cat strolls its resting spot over to a random point on a random monitor.</summary>
        private void Wander(float now)
        {
            _nextWander = now + RoamRules.NextWanderSeconds(_rng);
            var frame = GameRefs.Frame;
            if (!frame) return;
            float seconds = 2f + (float)_rng.NextDouble() * 2f;
            var target = _desk.RandomPoint(200);
            frame.DOKill();
            frame.DOMove(new Vector3(target.x, target.y, frame.position.z), seconds).SetEase(Ease.InOutSine);
            BongoCat.OnDemandRenderHelper.Instance?.ResumeRenderingForDuration(seconds + 0.5f);
            Plugin.Log.LogInfo($"desktop: wandering to monitor {_desk.MonitorUnder(target)}");
        }
    }
}
