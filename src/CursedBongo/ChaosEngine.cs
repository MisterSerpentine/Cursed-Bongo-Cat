using System;
using System.Collections;
using System.Collections.Generic;
using CursedBongo.Core;
using DG.Tweening;
using UnityEngine;
using Random = UnityEngine.Random;

namespace CursedBongo
{
    /// <summary>
    /// Always-on reactions: every keypress mutates the cat, fast typing enrages it, idling makes it stalk
    /// the cursor, and it chatters. The bigger events are the Takeover's job. The chaos level (Plugin.Chaos) scales everything.
    /// </summary>
    public class ChaosEngine
    {
        private readonly GameRefs _r;
        private readonly CatStateGuard _g;
        private readonly CursedFx _fx;
        private readonly MonoBehaviour _host;
        private readonly RageMeter _rage = new RageMeter(0.5f);

        private float _nextChatter = 15f, _nextScream, _nextStalk = 20f, _now;
        private bool _stalking;
        private int _tapCount;

        public bool Paused;

        /// <summary>True while a takeover event owns the cat.</summary>
        public Func<bool> Busy = () => false;

        /// <summary>The cat's mind: how chatty it is, what it says, and whether it's napping (no stalking then).</summary>
        public Func<float> ChatterScale = () => 1f;
        public Func<string> MoodChatter = () => null;
        public Func<bool> Napping = () => false;

        public bool Raging => _rage.TapsPerSecond > 5f;
        /// <summary>Stalking, or still sliding home afterwards: the takeover waits for both.</summary>
        public bool Stalking => _stalking || _returning;

        private bool _returning, _holdingRender;
        private float _returnUntil;

        // The game's renderer counts requests; hold at most one and release it exactly once, whatever kills the tween.
        private void HoldRender()
        {
            if (_holdingRender) return;
            _holdingRender = true;
            BongoCat.OnDemandRenderHelper.Instance?.ResumeRendering();
        }

        private void ReleaseRender()
        {
            _returning = false;
            if (!_holdingRender) return;
            _holdingRender = false;
            BongoCat.OnDemandRenderHelper.Instance?.TryPauseRendering();
        }

        public ChaosEngine(GameRefs r, CatStateGuard g, CursedFx fx, MonoBehaviour host)
        {
            _r = r; _g = g; _fx = fx; _host = host;
            _r.Cat.OnTap.AddListener(OnTap);
        }

        private static int Level => Plugin.Chaos.Level;

        /// <summary>0, 1, 2, 3.5, 5, 7 for levels 0 to 5.</summary>
        private static float Intensity => Plugin.Chaos.Intensity;

        private bool Mutating => Busy();

        // ---------------- per-keypress ----------------

        private void OnTap(int amount)
        {
            if (Paused || Level == 0) return;
            _rage.AddTaps(amount);
            _tapCount += amount;

            if (_stalking) { StopStalking(caught: true); return; }
            if (Mutating) return;

            float tps = _rage.TapsPerSecond;
            _fx.Punch(0.12f * Intensity);
            if (Random.value < 0.002f * Intensity) Sfx.Play(SoundSynth.Fart, 0.8f, 5f); // the keyboard made it do that
            if (Random.value < 0.15f * Intensity) _fx.SetTilt(_fx.Root, Random.Range(-12f, 12f) * Intensity);

            if (tps > 5f)
            {
                float heat = Mathf.Clamp01((tps - 5f) / 5f);
                _fx.Tint(new Color(1f, 1f - 0.8f * heat, 1f - 0.8f * heat));
                _fx.Shake(6f * heat * Intensity, 0.15f);
                if (_tapCount % 2 == 0) _fx.Rocket();
            }
            if (tps > 9f && _now >= _nextScream)
            {
                _nextScream = _now + 3f;
                PartyShare.Say(_r, Lines.Rage.Next());
                PartyShare.Cue(ModCue.Rage);
            }
        }

        // ---------------- per-frame ----------------

        public void Tick(float dt)
        {
            if (_returning && _now >= _returnUntil) ReleaseRender();
            if (Paused || Level == 0) return;
            _now += dt;
            _rage.Tick(dt);

            // Cool down from rage: fade tint back and straighten up.
            if (!Mutating && !_stalking && _rage.TapsPerSecond < 3f)
            {
                _fx.SetTilt(_fx.Root, _fx.Tilt(_fx.Root) * 0.9f);
                if (_rage.SecondsSinceTap > 0.5f && _rage.SecondsSinceTap < 0.6f) _g.Restore(_r);
            }

            // Idle stalker, with a cooldown so idle time also gets mutations.
            if (!Mutating && !_stalking && _now >= _nextStalk && _rage.SecondsSinceTap > 25f / Intensity && !Napping()) StartStalking();
            if (_stalking) Stalk(dt);

            if (_now >= _nextChatter)
            {
                _nextChatter = _now + Random.Range(20f, 45f) / Math.Max(1f, Intensity * 0.7f) * ChatterScale();
                string proc = Win32.ForegroundProcessName();
                string cat = AppRoast.Category(proc);
                string line = MoodChatter() ?? (cat != null && Random.value < 0.5f ? Lines.Roast(cat) : Lines.Generic.Next());
                Plugin.Log.LogInfo($"chaos: says \"{line}\" (fg={proc})");
                PartyShare.Say(_r, line);
            }
        }

        /// <summary>Stops whatever is running and puts the cat home (used when the nuclear show starts).</summary>
        public void Cancel()
        {
            if (_stalking) Sfx.StopLoop();
            _stalking = false;
            _fx.Root.DOKill();
            ReleaseRender();
            _g.Restore(_r);
            _fx.ForgetTilts();
        }

        // ---------------- idle stalker ----------------

        private void StartStalking()
        {
            Plugin.Log.LogInfo("chaos: stalking");
            _stalking = true;
            _stalkUntil = _now + 15f;
            PartyShare.Say(_r, Lines.Idle.Next());
            Sfx.Loop(SoundSynth.Drone);
            HoldRender();
        }

        private void Stalk(float dt)
        {
            var root = _fx.Root;
            Vector3 cursor = Win32.CursorUnityPos();
            Vector3 d = cursor - root.position;
            float dist = d.magnitude;
            if (_now >= _stalkUntil) { PartyShare.Say(_r, "ugh fine"); StopStalking(caught: false); return; }
            if (dist < 70f)
            {
                // Reached the cursor: BOO.
                Sfx.Play(SoundSynth.Boo, 1f, 0f);
                PartyShare.Say(_r, "BOO");
                _fx.Punch(0.6f);
                _fx.Hearts(3);
                StopStalking(caught: false);
                return;
            }
            // The heartbeat speeds up as it closes in on the cursor.
            Sfx.Play(SoundSynth.Heartbeat, 0.9f, Mathf.Lerp(0.45f, 1.4f, Mathf.Clamp01(dist / 1200f)));
            root.position += d / dist * 35f * Intensity * dt;
            _fx.LookAtCursor(root, 35f, 0.2f);
        }

        private float _stalkUntil;

        private void StopStalking(bool caught)
        {
            _stalking = false;
            Sfx.StopLoop();
            _nextStalk = _now + Random.Range(30f, 60f) / Intensity;
            if (caught) PartyShare.Say(_r, Lines.Caught.Next());
            var root = _fx.Root;
            root.DOKill();
            // Roaming: the cat stays where the chase ended instead of zipping back across the monitors.
            if (DesktopLayer.Instance != null && DesktopLayer.Instance.AdoptCatSpot(root, _g.HomeLocalPos))
            {
                _g.Restore(_r);
                _fx.ForgetTilts();
                ReleaseRender();
                return;
            }
            _returning = true;
            root.DOLocalMove(_g.HomeLocalPos, 0.25f).SetEase(Ease.OutBack)
                .OnComplete(() => { _g.Restore(_r); _fx.ForgetTilts(); });
            _returnUntil = _now + 0.35f; // Tick releases the render hold then, even if something kills the tween
        }
    }
}
