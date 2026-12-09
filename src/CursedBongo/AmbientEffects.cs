using CursedBongo.Core;
using UnityEngine;
using Random = UnityEngine.Random;

namespace CursedBongo
{
    /// <summary>
    /// Imperceptible drift: over 20 to 40 minutes the cat turns about 90 degrees, shifts hue and grows or shrinks,
    /// never more than 1% a minute. It holds there for a few minutes, then eases back over 3 s.
    /// </summary>
    public sealed class DriftAmbient : IAmbient
    {
        private const float EaseBack = 3f;
        private DriftPlan _plan;
        private float _t, _hold, _stopT = -1f;
        private bool _remarked;

        public string Name => "Drift";

        public void Start(AmbientLayer l)
        {
            _plan = DriftPlan.Make(l.Rng);
            _hold = Random.Range(180f, 420f);
        }

        public bool Tick(AmbientLayer l, float dt, ref AmbientPose pose)
        {
            float total = (float)_plan.Minutes * 60f;
            float k = 1f;
            if (_stopT >= 0f)
            {
                _stopT += dt;
                k = 1f - Mathf.Clamp01(_stopT / EaseBack);
                k = k * k * (3f - 2f * k); // smoothstep
                if (_stopT >= EaseBack) return false;
            }
            else
            {
                _t += dt * AmbientLayer.DevSpeed;
                if (_t >= total + _hold) BeginStop(l);
                if (!_remarked && _t >= total * 0.7f && Random.value < 0.5f * dt / 60f)
                {
                    _remarked = true;
                    PartyShare.Say(l.R, Random.value < 0.5f ? "do i look different to u" : "why is everything tilted");
                }
            }
            var (rot, scale, hue) = _plan.Sample(_t / total);
            pose.Rotation += rot * k;
            pose.Scale *= 1f + (scale - 1f) * k;
            var (r, g, b) = ColorMath.HueTint(_plan.HueTarget, hue * k);
            pose.Tint = new Color(pose.Tint.r * r, pose.Tint.g * g, pose.Tint.b * b, 1f);
            return true;
        }

        public void BeginStop(AmbientLayer l) { if (_stopT < 0f) _stopT = 0f; }
        public void Kill(AmbientLayer l) { }
    }

    /// <summary>
    /// "There were always two cats": a plain copy sits near the real one. When the cursor comes close (or hovers
    /// nearby for 2 s) it's instantly gone, and it comes back minutes later somewhere else. Never during an event.
    /// </summary>
    public sealed class TwinAmbient : IAmbient
    {
        private Transform _twin;
        private float _life, _nextAppear, _hover;
        private bool _stopping;

        public string Name => "Twin";

        public void Start(AmbientLayer l)
        {
            _life = Random.Range(600f, 900f);
            _nextAppear = 0f;
        }

        public bool Tick(AmbientLayer l, float dt, ref AmbientPose pose)
        {
            if (_stopping) { Vanish(); return false; }
            float step = dt * AmbientLayer.DevSpeed;
            _life -= step;
            if (_life <= 0f) { Vanish(); return false; }

            if (!_twin)
            {
                _nextAppear -= step;
                if (_nextAppear <= 0f && !l.Busy()) Appear(l);
                return true;
            }
            if (l.Busy()) { Vanish(); _nextAppear = Random.Range(60f, 180f); return true; }

            float d = Vector2.Distance(Win32.CursorUnityPos(), _twin.position);
            _hover = d < 300f ? _hover + dt : 0f;
            if (d < 150f || _hover >= 2f) { Vanish(); _nextAppear = Random.Range(120f, 300f); }
            return true;
        }

        private void Appear(AmbientLayer l)
        {
            var root = l.R.CatRoot;
            if (!root) return;
            var r = l.Desk.MonitorRectUnity(l.Desk.MonitorUnder(root.position));
            float w = l.CatWidth;
            float side = Random.value < 0.5f ? -1f : 1f;
            var p = root.position + new Vector3(side * w * Random.Range(1.1f, 1.8f), Random.Range(-0.2f, 0.2f) * w, 0f);
            if (p.x < r.xMin + w * 0.6f || p.x > r.xMax - w * 0.6f) p.x = root.position.x - side * w * Random.Range(1.1f, 1.8f);
            p.x = Mathf.Clamp(p.x, r.xMin + w * 0.6f, r.xMax - w * 0.6f);
            p.y = Mathf.Clamp(p.y, r.yMin + w * 0.5f, r.yMax - w * 0.5f);
            if (Vector2.Distance(Win32.CursorUnityPos(), p) < 300f) { _nextAppear = 20f; return; }
            var go = Object.Instantiate(root.gameObject, root.parent);
            go.name = "CursedTwin";
            go.transform.position = p;
            go.transform.localScale = l.G.HomeScale;
            foreach (var t in go.GetComponentsInChildren<Transform>(true))
                if (t.name == "CursedAmbient") // a plain copy: none of the drift or ghost pose
                {
                    t.localRotation = Quaternion.identity; t.localScale = Vector3.one;
                    var cg = t.GetComponent<CanvasGroup>();
                    if (cg) Object.Destroy(cg);
                }
            _twin = go.transform;
            _hover = 0f;
        }

        private void Vanish()
        {
            if (_twin) Object.Destroy(_twin.gameObject);
            _twin = null;
        }

        public void BeginStop(AmbientLayer l) => _stopping = true;
        public void Kill(AmbientLayer l) => Vanish();
    }

    /// <summary>After a fake death: translucent, floaty, with an echoing voice, for 3 to 5 minutes.</summary>
    public sealed class GhostAmbient : IAmbient
    {
        private float _t, _life;
        private bool _stopping;

        public string Name => "Ghost";

        public void Start(AmbientLayer l)
        {
            _life = Random.Range(180f, 300f);
            Sfx.Echo = true;
        }

        public bool Tick(AmbientLayer l, float dt, ref AmbientPose pose)
        {
            _t += dt;
            if (_stopping || _t >= _life)
            {
                Sfx.Echo = false;
                if (!_stopping) PartyShare.Say(l.R, "ok i'm alive again. don't ask");
                return false;
            }
            float fadeIn = Mathf.Clamp01(_t / 1.5f);
            pose.Alpha *= Mathf.Lerp(1f, 0.4f + 0.08f * Mathf.Sin(_t * 2.1f), fadeIn);
            pose.Offset += new Vector3(Mathf.Sin(_t * 0.6f) * 10f, Mathf.Sin(_t * 1.3f) * 14f, 0f) * fadeIn;
            pose.Rotation += Mathf.Sin(_t * 0.7f) * 6f * fadeIn;
            pose.Tint = new Color(pose.Tint.r * 0.85f, pose.Tint.g * 0.92f, pose.Tint.b, 1f);
            return true;
        }

        public void BeginStop(AmbientLayer l) => _stopping = true;
        public void Kill(AmbientLayer l) => Sfx.Echo = false;
    }
}
