using System;
using System.Collections.Generic;
using BongoCat;
using CursedBongo.Core;
using DG.Tweening;
using UnityEngine;
using Random = UnityEngine.Random;

namespace CursedBongo
{
    /// <summary>The ~2 minute nuclear Possession, driven frame by frame from CursedRunner.</summary>
    public class PossessionShow
    {
        private readonly GameRefs _r;
        private readonly CatStateGuard _g;
        private readonly CursedFx _fx;
        private readonly MonoBehaviour _host;
        private readonly DesktopLayer _desk;
        private Coroutine _stretch;

        private float _t;
        private Act _act;
        private float _nextTap, _nextRocket, _nextMutate, _nextLine, _nextClone, _nextPat;
        private int _mutateIndex;
        private bool _imploded, _boomed, _saidWhat, _saidAnyway, _tappedInnocent;
        private Vector3 _velocity;
        private float _spin;
        private readonly List<Transform> _clones = new List<Transform>();

        public bool Running { get; private set; }

        public PossessionShow(GameRefs r, CatStateGuard g, CursedFx fx, MonoBehaviour host, DesktopLayer desk)
        {
            _r = r; _g = g; _fx = fx; _host = host; _desk = desk;
        }

        /// <summary>The monitors the window covers, in Unity coordinates (all of them while stretched).</summary>
        private List<Rect> Screens()
        {
            var list = new List<Rect>();
            if (_desk != null && _desk.Stretched) for (int i = 0; i < _desk.Layout.Monitors.Count; i++) list.Add(_desk.MonitorRectUnity(i));
            else if (_desk != null) list.Add(_desk.MonitorRectUnity(_desk.CurrentMonitor));
            else list.Add(new Rect(0, 0, Screen.width, Screen.height));
            return list;
        }

        private static bool OnAny(List<Rect> screens, Vector3 p, float margin)
        {
            foreach (var r in screens)
                if (p.x >= r.xMin + margin && p.x <= r.xMax - margin && p.y >= r.yMin + margin && p.y <= r.yMax - margin) return true;
            return false;
        }

        private float CatWidth
        {
            get
            {
                var root = _r.CatRoot;
                float w = root is RectTransform rt ? rt.rect.width * Mathf.Abs(root.lossyScale.x) : 0f;
                return w > 20f ? w : 200f;
            }
        }

        /// <param name="from">Dev: start partway through, at this act.</param>
        public void Start(Act from = Act.Ramp)
        {
            _t = ShowTimeline.ActStart(from); _act = (Act)(-1);
            _nextTap = _nextRocket = _nextMutate = _nextLine = _nextClone = _nextPat = 0f;
            _mutateIndex = 0; _spin = 0f;
            _imploded = _boomed = _saidWhat = _saidAnyway = _tappedInnocent = false;
            _clones.Clear();
            Running = true;
            OnDemandRenderHelper.Instance?.ResumeRendering();
            if (_desk != null)
            {
                _desk.Refresh();
                if (_desk.StretchAvailable && _desk.Layout.Monitors.Count > 1) _stretch = _host.StartCoroutine(_desk.Stretch());
            }
            Plugin.Log.LogInfo("nuclear: start");
        }

        public void Abort()
        {
            if (!Running) return;
            Plugin.Log.LogInfo($"nuclear: aborted in {_act}");
            Sfx.StopAll();
            Finish();
        }

        private void Finish()
        {
            // Only stop what the show started: the runner also hosts the takeover and the desktop layer.
            if (_stretch != null) { _host.StopCoroutine(_stretch); _stretch = null; }
            foreach (var c in _clones) if (c) c.DOKill();
            _clones.Clear();
            _desk?.Settle();
            _g.Restore(_r);
            _fx.ForgetTilts();
            Running = false;
            OnDemandRenderHelper.Instance?.TryPauseRendering();
        }

        public void Tick(float dt)
        {
            if (!Running) return;
            _t += dt;
            Act act = ShowTimeline.ActAt(_t);
            bool entered = act != _act;
            _act = act;
            if (entered) Plugin.Log.LogInfo($"nuclear: {act}");
            float p = ShowTimeline.Progress(act, _t);
            var root = _r.CatRoot;
            Vector3 home = _g.HomeScale;

            switch (act)
            {
                case Act.Ramp:
                    if (entered) { PartyShare.Say(_r, "uh oh"); PartyShare.Cue(ModCue.Possessed); _fx.Punch(0.8f); Sfx.Play(SoundSynth.Riser, 1f, 0f); }
                    _fx.SetBobSpeed(1f + 5f * p);
                    _fx.Tint(Color.Lerp(Color.white, new Color(1f, 0.25f, 0.25f), 0.5f + 0.5f * (float)Math.Sin(_t * (4f + 10f * p))));
                    if (Every(ref _nextTap, 0.3f - 0.2f * p)) { _fx.SelfTap(); _fx.Shake(4f + 12f * p, 0.1f); }
                    if (Every(ref _nextRocket, 1f - 0.6f * p)) _fx.Rocket();
                    if (_t > 8f && Every(ref _nextLine, 3f)) PartyShare.Say(_r, Lines.Rage.Next());
                    break;

                case Act.Frenzy:
                    if (entered) { PartyShare.Say(_r, "I FEEL FUNNY"); PartyShare.Cue(ModCue.Frenzy); _fx.Spin(1f, 3); Sfx.Play(SoundSynth.Boing, 1f, 0f); Sfx.Loop(SoundSynth.Drone); }
                    _fx.Tint(CursedFx.Rainbow(_t * 2f));
                    if (Every(ref _nextMutate, 2f)) Mutate(_mutateIndex++, home);
                    if (Every(ref _nextTap, 0.08f)) _fx.SelfTap();
                    if (Every(ref _nextRocket, 0.4f)) _fx.Rocket();
                    if (Every(ref _nextLine, 4f)) PartyShare.Say(_r, Random.value < 0.5f ? Lines.Generic.Next() : Lines.Scream.Next());
                    break;

                case Act.Swarm:
                    if (entered)
                    {
                        root.DOKill();
                        root.localScale = home;
                        _fx.SetTilt(root, 0f);
                        _velocity = new Vector3(Random.value < 0.5f ? -520f : 520f, 430f, 0f);
                        PartyShare.Say(_r, "WE ARE LEGION");
                        PartyShare.Cue(ModCue.Swarm);
                        Sfx.Play(SoundSynth.Laugh, 1f, 0f);
                    }
                    _fx.Tint(CursedFx.Rainbow(_t));
                    if (_clones.Count < 25 && Every(ref _nextClone, 1f)) _clones.AddRange(_fx.SpawnClones(1, root.position));
                    Orbit(radius: 260f, speed: 1.6f, jitter: 0f);
                    DvdBounce(root, dt);
                    if (Every(ref _nextTap, 0.1f)) { _fx.SelfTap(); foreach (var c in _clones) _fx.SelfTap(c ? c.GetComponent<Cat>() : null); }
                    if (Every(ref _nextRocket, 0.3f)) _fx.Rocket(root.position);
                    if (Every(ref _nextLine, 5f)) PartyShare.Say(_r, Lines.Scream.Next());
                    break;

                case Act.Climax:
                    if (entered)
                    {
                        root.DOKill();
                        Vector3 centre = CursedFx.ScreenCenter;
                        float grow = 9f;
                        if (_desk != null && _desk.Stretched)
                        {
                            var b = _desk.Layout.Bounds;
                            centre = _desk.Clamp(new Vector3(b.Width / 2f, b.Height / 2f, 0f));
                            grow = Mathf.Clamp(b.Width / CatWidth, 9f, 40f); // at least as wide as the whole desk
                        }
                        root.DOMove(centre, 2f).SetEase(Ease.InOutSine);
                        root.DOScale(home * grow, 6f).SetEase(Ease.InOutSine);
                        PartyShare.Say(_r, "I AM BECOME BONGO");
                        PartyShare.Cue(ModCue.Climax);
                        PartyShare.ShowOffEmote(_r);
                        Sfx.Play(SoundSynth.Riser, 1f, 0f);
                        PartyShare.PatEveryone();
                    }
                    _spin += dt * (200f + 900f * p);
                    _fx.SetTilt(root, _spin);
                    _fx.Tint(CursedFx.Rainbow(_t * 4f, 1f));
                    for (int i = 0; i < _clones.Count; i++)
                        if (_clones[i]) CursedFx.TintTree(_clones[i], CursedFx.Rainbow(_t * 4f + i * 0.07f, 1f));
                    Orbit(radius: 260f + 180f * (float)Math.Sin(_t * 5f), speed: 2.5f + 4f * p, jitter: 18f);
                    _fx.SetBobSpeed(8f);
                    if (Every(ref _nextRocket, 0.07f))
                    {
                        // Alternate: from a clone, then from a random spot on a random monitor.
                        var from = _clones.Count > 0 ? _clones[Random.Range(0, _clones.Count)] : null;
                        if (Random.value < 0.5f && _desk != null && _desk.Stretched)
                        {
                            var screens = Screens();
                            var r = screens[Random.Range(0, screens.Count)];
                            _fx.Rocket(new Vector3(Random.Range(r.xMin, r.xMax), Random.Range(r.yMin, r.yMax), 0f));
                        }
                        else _fx.Rocket(from ? from.position : (Vector3?)null);
                    }
                    if (Every(ref _nextTap, 0.06f)) { _fx.SelfTap(); foreach (var c in _clones) if (Random.value < 0.3f) _fx.SelfTap(c ? c.GetComponent<Cat>() : null); }
                    if (Every(ref _nextLine, 1.5f)) PartyShare.Say(_r, Lines.Scream.Next());
                    if (_t > 80f && Every(ref _nextPat, 10f)) PartyShare.PatEveryone();
                    break;

                case Act.Implode:
                    if (!_imploded)
                    {
                        _imploded = true;
                        root.DOKill();
                        _fx.SetBobSpeed(0f);
                        _fx.Tint(Color.white);
                        _fx.SetTilt(root, 0f);
                        root.DOScale(home * 0.12f, 1.6f).SetEase(Ease.InBack);
                        foreach (var c in _clones)
                        {
                            if (!c) continue;
                            c.DOKill();
                            c.DOMove(root.position, Random.Range(0.8f, 1.6f)).SetEase(Ease.InCubic);
                            c.DOScale(Vector3.zero, 1.6f).SetEase(Ease.InCubic);
                        }
                    }
                    if (_t >= 102f && _clones.Count > 0)
                    {
                        foreach (var c in _clones) if (c) UnityEngine.Object.Destroy(c.gameObject);
                        _clones.Clear();
                        Sfx.StopLoop();
                        PartyShare.Say(_r, "...");
                    }
                    break;

                case Act.Boom:
                    if (!_boomed)
                    {
                        _boomed = true;
                        Sfx.Play(SoundSynth.Boom, 1f, 0f);
                        PartyShare.Say(_r, "KABOOM");
                        PartyShare.Cue(ModCue.Boom);
                        PartyShare.ShowOffEmote(_r);
                        PartyShare.PatEveryone();
                        for (int i = 0; i < 60; i++) _fx.Rocket(root.position);
                        _fx.Hearts(20, root.position);
                        root.DOKill();
                        root.DOScale(home * 3f, 0.25f).SetEase(Ease.OutBack);
                        _fx.Tint(new Color(1f, 0.9f, 0.3f));
                    }
                    _fx.Shake(25f * (1f - p), 0.1f);
                    break;

                case Act.Aftermath:
                    if (entered)
                    {
                        // Wake up on the wrong monitor, confused.
                        if (_desk != null && _desk.Roaming && _desk.Stretched)
                        {
                            int n = _desk.Layout.Monitors.Count;
                            int m = (_desk.CurrentMonitor + Random.Range(1, n)) % n;
                            var r = _desk.MonitorRectUnity(m);
                            _desk.MoveFrameTo(new Vector3(Random.Range(r.xMin + r.width * 0.25f, r.xMax - r.width * 0.25f),
                                Random.Range(r.yMin + r.height * 0.25f, r.yMax - r.height * 0.25f), 0f));
                        }
                        else if (_desk != null)
                        {
                            _desk.ReturnHomeNow();
                            int n = _desk.Layout.Monitors.Count;
                            if (_desk.HopAvailable && _desk.HopTo((_desk.CurrentMonitor + Random.Range(1, n)) % n))
                                _desk.KeepOnCurrentMonitor(root, CatWidth * 0.5f);
                        }
                        root.DOKill();
                        _fx.Tint(Color.white);
                        root.DOLocalMove(_g.HomeLocalPos, 1.5f).SetEase(Ease.InOutSine);
                        root.DOScale(home, 1.5f).SetEase(Ease.InOutSine);
                        _fx.SetBobSpeed(1f);
                        PartyShare.Cue(ModCue.Calm);
                    }
                    if (!_saidWhat && _t >= 112f) { _saidWhat = true; PartyShare.Say(_r, "what?"); }
                    if (!_saidAnyway && _t >= 115.5f) { _saidAnyway = true; PartyShare.Say(_r, "anyway"); }
                    if (!_tappedInnocent && _t >= 117f) { _tappedInnocent = true; _fx.SelfTap(); _fx.Hearts(1); }
                    break;

                case Act.Done:
                    Plugin.Log.LogInfo("nuclear: done");
                    Finish();
                    break;
            }
        }

        private bool Every(ref float next, float interval)
        {
            if (_t < next) return false;
            next = _t + Math.Max(0.02f, interval);
            return true;
        }

        private void Mutate(int i, Vector3 home)
        {
            var root = _r.CatRoot;
            root.DOKill();
            switch (i % 6)
            {
                case 0: root.DOScale(new Vector3(home.x * 0.8f, home.y * 3.2f, home.z), 0.3f).SetEase(Ease.OutElastic); break;
                case 1: root.DOScale(new Vector3(home.x * 1.9f, home.y * 0.25f, home.z), 0.2f).SetEase(Ease.OutBounce); break;
                case 2: root.DOScale(new Vector3(home.x * 2.4f, home.y * 1.4f, home.z), 0.3f).SetEase(Ease.OutElastic); break;
                case 3: root.DOScale(home * 0.3f, 0.2f); break;
                case 4: root.DOScale(home, 0.2f); _fx.SetTilt(root, 180f); break;
                default: root.DOScale(home * 1.6f, 0.2f); _fx.Spin(0.5f, 2); break;
            }
            if (i % 6 != 4) _fx.SetTilt(root, Random.Range(-25f, 25f));
        }

        private void Orbit(float radius, float speed, float jitter)
        {
            Vector3 c = Win32.CursorUnityPos();
            int n = _clones.Count;
            for (int i = 0; i < n; i++)
            {
                var t = _clones[i];
                if (!t) continue;
                float a = _t * speed + i * (float)(Math.PI * 2 / Math.Max(1, n));
                var target = c + new Vector3((float)Math.Cos(a), (float)Math.Sin(a), 0f) * radius
                               + new Vector3(Random.Range(-jitter, jitter), Random.Range(-jitter, jitter), 0f);
                t.position = Vector3.Lerp(t.position, target, 0.15f);
                _fx.LookAtCursor(t, 60f, 0.3f);
            }
        }

        /// <summary>DVD-logo bounce through every covered monitor: passes from screen to screen, bounces off outer edges.</summary>
        private void DvdBounce(Transform t, float dt)
        {
            var screens = Screens();
            Vector3 p = t.position + _velocity * dt;
            if (!OnAny(screens, p, 60f))
            {
                bool flipX = OnAny(screens, new Vector3(t.position.x - _velocity.x * dt, p.y, 0f), 60f);
                bool flipY = OnAny(screens, new Vector3(p.x, t.position.y - _velocity.y * dt, 0f), 60f);
                if (flipX && !flipY) _velocity.x = -_velocity.x;
                else if (flipY && !flipX) _velocity.y = -_velocity.y;
                else _velocity = -_velocity;
                _fx.Punch(0.5f);
                _fx.Rocket(t.position);
                p = t.position + _velocity * dt;
                if (!OnAny(screens, p, 60f)) p = t.position; // wedged in a corner: hold this frame
            }
            t.position = p;
        }
    }
}
