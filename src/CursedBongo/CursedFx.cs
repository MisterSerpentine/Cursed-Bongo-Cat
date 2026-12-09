using System;
using System.Collections;
using System.Collections.Generic;
using BongoCat;
using BongoCat.Emotes;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;
using Random = UnityEngine.Random;

namespace CursedBongo
{
    /// <summary>The individual cursed effects. Each one no-ops if the game object it needs is missing.</summary>
    public class CursedFx
    {
        private readonly GameRefs _r;
        private readonly CatStateGuard _g;

        // The game's UnityEngine is stripped (no Rad2Deg, LerpAngle, localEulerAngles, normalized,
        // HSVToRGB), so angles/colours are computed here.
        private const float Rad2Deg = 57.29578f;
        private readonly Dictionary<Transform, float> _tilt = new Dictionary<Transform, float>();

        public CursedFx(GameRefs r, CatStateGuard g) { _r = r; _g = g; }

        public Transform Root => _r.CatRoot;

        // ---------- small building blocks ----------

        public void SetBobSpeed(float timeScale)
        {
            var bob = _r.BobSequence;
            if (bob != null) bob.timeScale = timeScale;
        }

        public void LookAtCursor(Transform t, float maxDegrees, float lerp = 0.15f)
        {
            if (!t) return;
            Vector2 d = Win32.CursorUnityPos() - (Vector2)t.position;
            float angle = (float)Math.Atan2(d.y, d.x) * Rad2Deg - 90f;
            if (angle < -180f) angle += 360f;
            angle = Mathf.Clamp(angle, -maxDegrees, maxDegrees);
            SetTilt(t, Tilt(t) + (angle - Tilt(t)) * lerp);
        }

        public float Tilt(Transform t) => _tilt.TryGetValue(t, out float z) ? z : 0f;

        public void SetTilt(Transform t, float z)
        {
            _tilt[t] = z;
            t.localRotation = Quaternion.Euler(0f, 0f, z);
        }

        public void ForgetTilts() => _tilt.Clear();

        public IEnumerator Flicker(float seconds)
        {
            if (!_r.BodyImage || !_r.RightPawImage) yield break;
            var original = _r.BodyImage.sprite;
            _r.BodyImage.sprite = _r.RightPawImage.sprite;
            yield return new WaitForSeconds(seconds);
            _r.BodyImage.sprite = original;
        }

        public void SelfTap(Cat cat = null)
        {
            var c = cat ? cat : _r.Cat;
            if (c && c.gameObject.activeInHierarchy) c.Tap(1);
        }

        public void Rocket(Vector3? from = null)
        {
            Sfx.Play(Core.SoundSynth.Rocket, 0.45f, 0.12f);
            if (!_r.Emotes || !_r.HeartSprite) return;
            _r.Emotes.SpawnEmoteParticle(_r.HeartSprite, EmoteBehaviorOverride.Rocket, new EmoteSpawnOptions { StartPos = from });
        }

        public void Hearts(int n, Vector3? from = null)
        {
            if (!_r.Emotes || !_r.HeartSprite) return;
            for (int i = 0; i < n; i++)
                _r.Emotes.SpawnEmoteParticle(_r.HeartSprite, EmoteBehaviorOverride.PetHearts, new EmoteSpawnOptions { StartPos = from });
        }

        // Punch/shake tweens are relative; completing the previous one first stops scale/position drifting.
        private Tween _punch, _shake;

        public void Punch(float strength)
        {
            if (!Root) return;
            _punch?.Complete();
            _punch = Root.DOPunchScale(new Vector3(Random.Range(-strength, strength), Random.Range(-strength, strength), 0f), 0.2f, 8, 0.5f);
        }

        public void Shake(float strength, float seconds)
        {
            if (!Root) return;
            _shake?.Complete();
            _shake = Root.DOShakePosition(seconds, new Vector3(strength, strength, 0f), 30, 90f, false, true);
        }

        public Tween Spin(float seconds, int turns = 1) =>
            Root ? Root.DOLocalRotate(new Vector3(0, 0, 360f * turns), seconds, RotateMode.LocalAxisAdd).SetEase(Ease.InOutQuad) : null;

        public void Tint(Color c) => _g.TintAll(c);

        public static Color Rainbow(float t, float sat = 0.8f)
        {
            float h = t - (float)Math.Floor(t);
            float r = Hue(h + 1f / 3f), g = Hue(h), b = Hue(h - 1f / 3f);
            return new Color(1f - sat + sat * r, 1f - sat + sat * g, 1f - sat + sat * b, 1f);
        }

        private static float Hue(float h)
        {
            h -= (float)Math.Floor(h);
            if (h < 1f / 6f) return 6f * h;
            if (h < 0.5f) return 1f;
            if (h < 2f / 3f) return (2f / 3f - h) * 6f;
            return 0f;
        }

        public static void TintTree(Transform t, Color c)
        {
            if (!t) return;
            foreach (var img in t.GetComponentsInChildren<Image>(true)) img.color = c;
        }

        // ---------- clones ----------

        public List<Transform> SpawnClones(int count, Vector3? at = null)
        {
            var list = new List<Transform>();
            if (!Root) return list;
            for (int i = 0; i < count; i++)
            {
                try
                {
                    var clone = UnityEngine.Object.Instantiate(Root.gameObject, Root.parent);
                    clone.name = "CursedClone";
                    _g.Track(clone);
                    clone.transform.position = at ?? RandomOnScreen();
                    clone.transform.localScale = _g.HomeScale * Random.Range(0.5f, 1.1f);
                    list.Add(clone.transform);
                }
                catch (Exception e)
                {
                    Plugin.Log.LogWarning($"CursedBongo: clone failed: {e.Message}");
                    break;
                }
            }
            return list;
        }

        public void FleeCursor(IList<Transform> cats, float speedPxPerSec, float dt, float radius = 300f)
        {
            Vector2 cursor = Win32.CursorUnityPos();
            foreach (var t in cats)
            {
                if (!t) continue;
                Vector2 away = (Vector2)t.position - cursor;
                float dist = away.magnitude;
                if (dist > radius) continue;
                Vector2 dir = dist < 1f ? new Vector2(1f, 0f) : away / dist;
                t.position = ClampToScreen(t.position + (Vector3)(dir * speedPxPerSec * dt));
            }
        }

        // ---------- helpers ----------

        public static Vector3 RandomOnScreen() =>
            new Vector3(Random.Range(Screen.width * 0.1f, Screen.width * 0.9f), Random.Range(Screen.height * 0.1f, Screen.height * 0.9f), 0f);

        public static Vector3 ScreenCenter => new Vector3(Screen.width / 2f, Screen.height / 2f, 0f);

        public static Vector3 ClampToScreen(Vector3 p) =>
            new Vector3(Mathf.Clamp(p.x, 40f, Screen.width - 40f), Mathf.Clamp(p.y, 40f, Screen.height - 40f), p.z);
    }
}
