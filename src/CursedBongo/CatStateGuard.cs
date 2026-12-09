using System.Collections.Generic;
using BongoCat;
using DG.Tweening;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace CursedBongo
{
    /// <summary>
    /// The cat's "home" state, captured once. Every effect returns here via Restore().
    /// Rotation and flip are re-derived from the game's own settings, so the user's R/F choices survive.
    /// </summary>
    public class CatStateGuard
    {
        private struct Tf { public Vector3 Pos, Scale; public Quaternion Rot; }

        private Tf _root, _rot;
        private readonly List<(Image img, Color color)> _colors = new List<(Image, Color)>();
        private readonly List<GameObject> _tracked = new List<GameObject>();
        private Transform _flipTransform;

        public bool Captured { get; private set; }
        public Vector3 HomeLocalPos => _root.Pos;
        public Vector3 HomeScale => _root.Scale;

        public void CaptureHome(GameRefs r)
        {
            if (Captured) return;
            _root = Snap(r.CatRoot);
            _rot = Snap(r.RotTransform);
            if (r.CatRoot)
                foreach (var img in r.CatRoot.GetComponentsInChildren<Image>(true)) _colors.Add((img, img.color));
            if (r.Cat && r.Cat.flipVisuals)
                _flipTransform = AccessTools.Field(typeof(FlipVisuals), "_catTransform")?.GetValue(r.Cat.flipVisuals) as Transform;
            Captured = true;
        }

        public void Track(GameObject go) => _tracked.Add(go);

        public void DestroyTracked()
        {
            foreach (var go in _tracked) if (go) Object.Destroy(go);
            _tracked.Clear();
        }

        public void Restore(GameRefs r)
        {
            DestroyTracked();
            if (!Captured) return;

            Apply(r.CatRoot, _root);
            Apply(r.RotTransform, _rot);
            if (r.RotTransform && r.Cat && r.Cat.catRotator)
                r.RotTransform.localRotation = Quaternion.Euler(0f, 0f, r.Cat.catRotator.RotationState * 90f);
            if (_flipTransform && r.Cat && r.Cat.flipVisuals)
            {
                var s = _flipTransform.localScale;
                float x = s.x < 0 ? -s.x : s.x;
                _flipTransform.localScale = new Vector3(r.Cat.flipVisuals.IsFlipped ? -x : x, s.y, s.z);
            }
            foreach (var (img, color) in _colors) if (img) img.color = color;
            var bob = r.BobSequence;
            if (bob != null) bob.timeScale = 1f;
        }

        /// <summary>Every part of the cat in its photo-negative colour.</summary>
        public void TintInverted()
        {
            foreach (var (img, color) in _colors) if (img) img.color = new Color(1f - color.r, 1f - color.g, 1f - color.b, color.a);
        }

        /// <summary>Every part of the cat in its home colour multiplied by <paramref name="mul"/> (white = home).</summary>
        public void TintHome(Color mul)
        {
            foreach (var (img, color) in _colors) if (img) img.color = color * mul;
        }

        public void TintAll(Color c)
        {
            foreach (var (img, _) in _colors) if (img) img.color = c;
        }

        private static Tf Snap(Transform t) =>
            t ? new Tf { Pos = t.localPosition, Rot = t.localRotation, Scale = t.localScale } : default;

        private static void Apply(Transform t, Tf s)
        {
            if (!t) return;
            t.DOKill(complete: false);
            t.localPosition = s.Pos;
            t.localRotation = s.Rot;
            t.localScale = s.Scale;
        }
    }
}
