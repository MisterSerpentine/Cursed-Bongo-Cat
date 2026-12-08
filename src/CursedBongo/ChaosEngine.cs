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
    /// Always-on chaos: every keypress mutates the cat, fast typing enrages it, idling makes it stalk
    /// the cursor, and every 10-30 s a random mutation fires. ChaosLevel (0-3) scales everything.
    /// </summary>
    public class ChaosEngine
    {
        private readonly GameRefs _r;
        private readonly CatStateGuard _g;
        private readonly CursedFx _fx;
        private readonly MonoBehaviour _host;
        private readonly RageMeter _rage = new RageMeter(0.5f);

        private Coroutine _mutation;
        private float _nextMutation = 8f, _nextChatter = 15f, _nextScream, _nextStalk = 20f, _now;
        private bool _stalking;
        private int _tapCount;

        public bool Paused;

        public ChaosEngine(GameRefs r, CatStateGuard g, CursedFx fx, MonoBehaviour host)
        {
            _r = r; _g = g; _fx = fx; _host = host;
            _r.Cat.OnTap.AddListener(OnTap);
        }

        private static int Level => Mathf.Clamp(Plugin.ChaosLevel.Value, 0, 3);

        /// <summary>1 at level 1, 2 at level 2, 3.5 at level 3.</summary>
        private static float Intensity => Level == 3 ? 3.5f : Level;

        private bool Mutating => _mutation != null;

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
            }
        }

        // ---------------- per-frame ----------------

        public void Tick(float dt)
        {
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
            if (!Mutating && !_stalking && _now >= _nextStalk && _rage.SecondsSinceTap > 25f / Intensity) StartStalking();
            if (_stalking) Stalk(dt);

            if (!Mutating && !_stalking && _now >= _nextMutation)
            {
                _nextMutation = _now + Random.Range(10f, 30f) / Intensity;
                _mutation = _host.StartCoroutine(RunMutation());
            }

            if (_now >= _nextChatter)
            {
                _nextChatter = _now + Random.Range(20f, 45f) / Math.Max(1f, Intensity * 0.7f);
                string proc = Win32.ForegroundProcessName();
                string cat = AppRoast.Category(proc);
                string line = cat != null && Random.value < 0.5f ? Lines.Roast(cat) : Lines.Generic.Next();
                Plugin.Log.LogInfo($"chaos: says \"{line}\" (fg={proc})");
                PartyShare.Say(_r, line);
            }
        }

        /// <summary>Stops whatever is running and puts the cat home (used when the nuclear show starts).</summary>
        public void Cancel()
        {
            if (_mutation != null) { _host.StopCoroutine(_mutation); _mutation = null; }
            _stalking = false;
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
            BongoCat.OnDemandRenderHelper.Instance?.ResumeRendering();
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
                PartyShare.Say(_r, "BOO");
                _fx.Punch(0.6f);
                _fx.Hearts(3);
                StopStalking(caught: false);
                return;
            }
            root.position += d / dist * 35f * Intensity * dt;
            _fx.LookAtCursor(root, 35f, 0.2f);
        }

        private float _stalkUntil;

        private void StopStalking(bool caught)
        {
            _stalking = false;
            _nextStalk = _now + Random.Range(30f, 60f) / Intensity;
            _nextMutation = Math.Max(_nextMutation, _now + 1f); // let the cat get home first
            if (caught) PartyShare.Say(_r, Lines.Caught.Next());
            var root = _fx.Root;
            root.DOKill();
            root.DOLocalMove(_g.HomeLocalPos, 0.25f).SetEase(Ease.OutBack).OnComplete(() =>
            {
                _g.Restore(_r);
                _fx.ForgetTilts();
                BongoCat.OnDemandRenderHelper.Instance?.TryPauseRendering();
            });
        }

        // ---------------- random mutations ----------------

        private IEnumerator RunMutation()
        {
            BongoCat.OnDemandRenderHelper.Instance?.ResumeRendering();
            var root = _fx.Root;
            Vector3 home = _g.HomeScale;
            int pick = Random.Range(0, 13);
            Plugin.Log.LogInfo($"mutation: {pick}");

            switch (pick)
            {
                case 0: // long cat
                    root.DOScale(new Vector3(home.x * 0.8f, home.y * 3.2f, home.z), 0.4f).SetEase(Ease.OutElastic);
                    PartyShare.Say(_r, "looooong");
                    yield return new WaitForSeconds(5f);
                    break;
                case 1: // pancake
                    root.DOScale(new Vector3(home.x * 1.8f, home.y * 0.25f, home.z), 0.25f).SetEase(Ease.OutBounce);
                    PartyShare.Say(_r, "ow my everything");
                    yield return new WaitForSeconds(4f);
                    break;
                case 2: // fat cat
                    root.DOScale(new Vector3(home.x * 2.4f, home.y * 1.3f, home.z), 1.5f).SetEase(Ease.OutElastic);
                    PartyShare.Say(_r, "i ate the bongos");
                    yield return new WaitForSeconds(5f);
                    break;
                case 3: // tiny
                    root.DOScale(home * 0.25f, 0.3f);
                    PartyShare.Say(_r, "smol");
                    yield return new WaitForSeconds(5f);
                    break;
                case 4: // upside down
                    _fx.SetTilt(root, 180f);
                    PartyShare.Say(_r, "australia mode");
                    yield return new WaitForSeconds(6f);
                    break;
                case 5: // rainbow
                    for (float t = 0; t < 7f; t += Time.deltaTime) { _fx.Tint(CursedFx.Rainbow(t * 1.5f)); yield return null; }
                    break;
                case 6: // teleport
                {
                    PartyShare.Say(_r, "brb");
                    root.DOScale(Vector3.zero, 0.15f);
                    yield return new WaitForSeconds(0.2f);
                    root.position = CursedFx.RandomOnScreen();
                    root.DOScale(home, 0.2f).SetEase(Ease.OutBack);
                    yield return new WaitForSeconds(6f);
                    root.DOScale(Vector3.zero, 0.15f);
                    yield return new WaitForSeconds(0.2f);
                    break;
                }
                case 7: // clone burst that wanders off and pops
                {
                    PartyShare.Say(_r, "mitosis");
                    var clones = _fx.SpawnClones(Mathf.RoundToInt(3 * Intensity), root.position);
                    foreach (var c in clones) c.DOMove(CursedFx.RandomOnScreen(), 1.5f).SetEase(Ease.OutCubic);
                    yield return new WaitForSeconds(4f);
                    foreach (var c in clones)
                    {
                        if (!c) continue;
                        _fx.Hearts(2, c.position);
                        _fx.SelfTap(c.GetComponent<BongoCat.Cat>());
                        UnityEngine.Object.Destroy(c.gameObject);
                        yield return new WaitForSeconds(0.25f);
                    }
                    break;
                }
                case 8: // fart
                    PartyShare.Say(_r, Lines.Fart.Next());
                    _fx.Shake(15f, 0.6f);
                    for (int i = 0; i < 6 * Intensity; i++) { _fx.Rocket(); yield return new WaitForSeconds(0.05f); }
                    yield return new WaitForSeconds(2f);
                    break;
                case 9: // drum solo
                    PartyShare.Say(_r, "DRUM SOLO");
                    for (int i = 0; i < 50; i++) { _fx.SelfTap(); _fx.Punch(0.2f); yield return new WaitForSeconds(0.06f); }
                    break;
                case 10: // spin out
                    _fx.Spin(1.5f, 4);
                    PartyShare.Say(_r, "WHEEEEE");
                    yield return new WaitForSeconds(1.6f);
                    break;
                case 11: // seizure-free vibrate
                    _fx.Shake(20f, 2.5f);
                    PartyShare.Say(_r, "bzzzzzzzzzzz");
                    yield return new WaitForSeconds(2.6f);
                    break;
                default: // flicker + whisper
                    PartyShare.Say(_r, "i see you");
                    yield return _fx.Flicker(0.08f);
                    yield return new WaitForSeconds(1f);
                    yield return _fx.Flicker(0.05f);
                    yield return new WaitForSeconds(1f);
                    break;
            }

            _g.Restore(_r);
            _fx.ForgetTilts();
            BongoCat.OnDemandRenderHelper.Instance?.TryPauseRendering();
            _mutation = null;
        }
    }
}
