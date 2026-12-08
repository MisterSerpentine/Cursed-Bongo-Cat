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

        private float _t;
        private Act _act;
        private float _nextTap, _nextRocket, _nextMutate, _nextLine, _nextClone, _nextPat;
        private int _mutateIndex;
        private bool _imploded, _boomed, _saidWhat, _saidAnyway, _tappedInnocent;
        private Vector3 _velocity;
        private float _spin;
        private readonly List<Transform> _clones = new List<Transform>();

        public bool Running { get; private set; }

        public PossessionShow(GameRefs r, CatStateGuard g, CursedFx fx, MonoBehaviour host)
        {
            _r = r; _g = g; _fx = fx; _host = host;
        }

        public void Start()
        {
            _t = 0f; _act = (Act)(-1);
            _nextTap = _nextRocket = _nextMutate = _nextLine = _nextClone = _nextPat = 0f;
            _mutateIndex = 0; _spin = 0f;
            _imploded = _boomed = _saidWhat = _saidAnyway = _tappedInnocent = false;
            _clones.Clear();
            Running = true;
            OnDemandRenderHelper.Instance?.ResumeRendering();
            Plugin.Log.LogInfo("nuclear: start");
        }

        public void Abort()
        {
            if (!Running) return;
            Plugin.Log.LogInfo($"nuclear: aborted in {_act}");
            Finish();
        }

        private void Finish()
        {
            _host.StopAllCoroutines();
            foreach (var c in _clones) if (c) c.DOKill();
            _clones.Clear();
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
                    if (entered) { PartyShare.Say(_r, "uh oh"); _fx.Punch(0.8f); }
                    _fx.SetBobSpeed(1f + 5f * p);
                    _fx.Tint(Color.Lerp(Color.white, new Color(1f, 0.25f, 0.25f), 0.5f + 0.5f * (float)Math.Sin(_t * (4f + 10f * p))));
                    if (Every(ref _nextTap, 0.3f - 0.2f * p)) { _fx.SelfTap(); _fx.Shake(4f + 12f * p, 0.1f); }
                    if (Every(ref _nextRocket, 1f - 0.6f * p)) _fx.Rocket();
                    if (_t > 8f && Every(ref _nextLine, 3f)) PartyShare.Say(_r, Lines.Rage.Next());
                    break;

                case Act.Frenzy:
                    if (entered) { PartyShare.Say(_r, "I FEEL FUNNY"); _fx.Spin(1f, 3); }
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
                        root.DOMove(CursedFx.ScreenCenter, 2f).SetEase(Ease.InOutSine);
                        root.DOScale(home * 9f, 6f).SetEase(Ease.InOutSine);
                        PartyShare.Say(_r, "I AM BECOME BONGO");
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
                        var from = _clones.Count > 0 ? _clones[Random.Range(0, _clones.Count)] : null;
                        _fx.Rocket(from ? from.position : (Vector3?)null);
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
                        PartyShare.Say(_r, "...");
                    }
                    break;

                case Act.Boom:
                    if (!_boomed)
                    {
                        _boomed = true;
                        PartyShare.Say(_r, "KABOOM");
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
                        root.DOKill();
                        _fx.Tint(Color.white);
                        root.DOLocalMove(_g.HomeLocalPos, 1.5f).SetEase(Ease.InOutSine);
                        root.DOScale(home, 1.5f).SetEase(Ease.InOutSine);
                        _fx.SetBobSpeed(1f);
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

        private void DvdBounce(Transform t, float dt)
        {
            Vector3 p = t.position + _velocity * dt;
            if (p.x < 60f || p.x > Screen.width - 60f) { _velocity.x = -_velocity.x; _fx.Punch(0.5f); _fx.Rocket(p); }
            if (p.y < 60f || p.y > Screen.height - 60f) { _velocity.y = -_velocity.y; _fx.Punch(0.5f); _fx.Rocket(p); }
            t.position = CursedFx.ClampToScreen(p);
        }
    }
}
