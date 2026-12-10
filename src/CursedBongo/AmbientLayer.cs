using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using CursedBongo.Core;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace CursedBongo
{
    /// <summary>What the running ambient effects want the cat to look like this frame, relative to its home.</summary>
    public struct AmbientPose
    {
        public float Rotation, Scale, Alpha;
        public Vector3 Offset;
        public Color Tint;

        public static AmbientPose Identity => new AmbientPose { Scale = 1f, Alpha = 1f, Tint = Color.white };

        public bool IsIdentity =>
            Mathf.Abs(Rotation) < 0.01f && Mathf.Abs(Scale - 1f) < 0.0001f && Alpha > 0.999f && Offset.sqrMagnitude < 0.01f &&
            Tint.r > 0.999f && Tint.g > 0.999f && Tint.b > 0.999f;
    }

    /// <summary>One long, quiet effect. Ticked every frame until Tick returns false.</summary>
    public interface IAmbient
    {
        string Name { get; }
        void Start(AmbientLayer layer);
        /// <summary>Adds this effect's part to the pose. False once it has fully ended.</summary>
        bool Tick(AmbientLayer layer, float dt, ref AmbientPose pose);
        /// <summary>Begin ending (drift eases back over 3 s; the others end at once).</summary>
        void BeginStop(AmbientLayer layer);
        /// <summary>Remove everything now (quit, crash).</summary>
        void Kill(AmbientLayer layer);
    }

    /// <summary>
    /// The gaslighting layer: ambient effects that run alongside the takeover. They draw on the cat's inner visuals
    /// transform (Cat._visuals), below the root that events tween, so the two never fight. Everything stops on F10,
    /// at chaos level 0, with the takeover off, behind a fullscreen app, and on quit.
    /// </summary>
    public sealed class AmbientLayer
    {
        public static readonly AmbientSpec[] Specs =
        {
            new AmbientSpec("Drift", 2, 900),
            new AmbientSpec("Twin", 2, 900),
            new AmbientSpec("Ghost", 2, 0, auto: false),
        };

        public readonly GameRefs R;
        public readonly CatStateGuard G;
        public readonly DesktopLayer Desk;
        public readonly Fakes Fakes;
        public readonly MonoBehaviour Host;
        /// <summary>An event, the F9 show, stalking or rage is touching the cat.</summary>
        public readonly Func<bool> Busy;
        /// <summary>F10 pause, the takeover off, or a fullscreen app.</summary>
        public readonly Func<bool> Blocked;

        /// <summary>Dev menu: makes drift (and the twin's waits) this many times faster.</summary>
        public static float DevSpeed = 1f;

        private readonly AmbientScheduler _scheduler = new AmbientScheduler(Specs, startGapSeconds: 240, warmupSeconds: 90);
        private readonly List<IAmbient> _running = new List<IAmbient>();
        private readonly System.Random _rng = new System.Random();
        private readonly Transform _visuals;
        private readonly bool _visualsShared;
        private Vector3 _basePos, _baseScale;
        private Quaternion _baseRot;
        private CanvasGroup _group;
        private bool _posed, _tinted;
        private float _nextPick, _nextSubliminalRoll;
        private double _lastSubliminal = double.NegativeInfinity;
        private int _lastVariant = -1;
        private bool _flashing;

        public AmbientLayer(GameRefs r, CatStateGuard g, DesktopLayer desk, Fakes fakes, MonoBehaviour host, Func<bool> busy, Func<bool> blocked)
        {
            R = r; G = g; Desk = desk; Fakes = fakes; Host = host; Busy = busy; Blocked = blocked;
            var visualsHost = r.Cat ? AccessTools.Field(typeof(BongoCat.Cat), "_visuals")?.GetValue(r.Cat) as Transform : null;
            try { _visuals = MakeLayer(visualsHost); }
            catch (Exception e) { Plugin.Log.LogWarning($"ambient: couldn't add the ambient layer, posing the visuals directly: {e.Message}"); _visuals = visualsHost; }
            if (_visuals)
            {
                _basePos = _visuals.localPosition; _baseRot = _visuals.localRotation; _baseScale = _visuals.localScale;
                // Only true if the layer couldn't be added and the game's own transforms are being posed.
                _visualsShared = _visuals == visualsHost;
            }
            Plugin.Log.LogInfo($"ambient: layer={(_visuals ? _visuals.name : "missing")} under {(visualsHost ? visualsHost.name : "nothing")} shared={_visualsShared}");
            LoadDropIns();
        }

        /// <summary>
        /// Our own transform layer: a full-size child of the cat's visuals that adopts all of their children, so the
        /// pose never writes a transform the game (flip, bobbing, rotation) or an event also writes.
        /// </summary>
        private static Transform MakeLayer(Transform host)
        {
            if (!host) return null;
            var go = new GameObject("CursedAmbient", typeof(RectTransform));
            go.layer = host.gameObject.layer;
            var layer = (RectTransform)go.transform;
            var children = new List<Transform>();
            for (int i = 0; i < host.childCount; i++) children.Add(host.GetChild(i));
            layer.SetParent(host, false);
            layer.anchorMin = Vector2.zero; layer.anchorMax = Vector2.one;
            layer.sizeDelta = Vector2.zero; layer.anchoredPosition = Vector2.zero;
            if (host is RectTransform hr) layer.pivot = hr.pivot;
            layer.localRotation = Quaternion.identity; layer.localScale = Vector3.one;
            foreach (var c in children) c.SetParent(layer, false); // same rect as before, so same layout
            return layer;
        }

        public IEnumerable<string> Running { get { foreach (var a in _running) yield return a.Name; } }
        public bool IsRunning(string name) => _running.Exists(a => a.Name == name);
        public float Now => Time.unscaledTime;
        public System.Random Rng => _rng;

        /// <summary>The cat's on-screen width in pixels (200 if unknown).</summary>
        public float CatWidth
        {
            get
            {
                var root = R.CatRoot;
                float w = root is RectTransform rt ? rt.rect.width * Mathf.Abs(root.lossyScale.x) : 0f;
                return w > 20f ? w : 200f;
            }
        }

        public void Tick(float dt)
        {
            if (Blocked())
            {
                if (_running.Count > 0) StopAll();
            }
            else
            {
                var level = Plugin.Chaos;
                if (Now >= _nextPick)
                {
                    _nextPick = Now + 5f;
                    var name = _scheduler.Pick(Now, level.Level, level.AmbientSlots, new HashSet<string>(Running), _rng, level.GapScale);
                    if (name != null) Start(name);
                }
                if (Now >= _nextSubliminalRoll)
                {
                    _nextSubliminalRoll = Now + 10f;
                    if (SubliminalRules.Due(Now, _lastSubliminal, level.Level) && !Busy() && Random.value < 0.2f) Subliminal();
                }
            }

            var pose = AmbientPose.Identity;
            for (int i = _running.Count - 1; i >= 0; i--)
            {
                var a = _running[i];
                bool alive;
                try { alive = a.Tick(this, dt, ref pose); }
                catch (Exception e) { Plugin.Log.LogError($"ambient: {a.Name} failed: {e}"); alive = false; try { a.Kill(this); } catch { } }
                if (!alive) { _running.RemoveAt(i); _scheduler.Stopped(a.Name, Now); Plugin.Log.LogInfo($"ambient: {a.Name} ended"); }
            }
            Apply(pose);
        }

        /// <summary>Starts an effect by name (also used by the fake death's ghost and the dev menu). False if unknown or running.</summary>
        public bool Start(string name)
        {
            if (IsRunning(name)) return false;
            IAmbient a = name == "Drift" ? new DriftAmbient() : name == "Twin" ? new TwinAmbient() : name == "Ghost" ? (IAmbient)new GhostAmbient() : null;
            if (a == null) return false;
            try { a.Start(this); }
            catch (Exception e) { Plugin.Log.LogError($"ambient: {name} failed to start: {e}"); try { a.Kill(this); } catch { } return false; }
            _running.Add(a);
            _scheduler.Started(name, Now);
            Plugin.Log.LogInfo($"ambient: {name} started");
            return true;
        }

        public void Stop(string name) { foreach (var a in _running) if (a.Name == name) a.BeginStop(this); }

        /// <summary>F10, level 0, takeover off, fullscreen: everything begins ending (drift eases back over 3 s).</summary>
        public void StopAll() { foreach (var a in _running) a.BeginStop(this); }

        /// <summary>Quit or crash: gone now, cat fully restored.</summary>
        public void KillAll()
        {
            foreach (var a in _running) { try { a.Kill(this); } catch { } }
            _running.Clear();
            Apply(AmbientPose.Identity);
        }

        private void Apply(AmbientPose pose)
        {
            bool identity = pose.IsIdentity;
            if (_visuals && (!identity || _posed) && !(_visualsShared && Busy()))
            {
                _visuals.localPosition = _basePos + pose.Offset;
                _visuals.localRotation = _baseRot * Quaternion.Euler(0f, 0f, pose.Rotation);
                _visuals.localScale = _baseScale * pose.Scale;
                if (pose.Alpha < 0.999f && !_group) _group = _visuals.gameObject.AddComponent<CanvasGroup>();
                if (_group) _group.alpha = pose.Alpha;
                _posed = !identity;
                if (identity && _group) { Object.Destroy(_group); _group = null; }
            }
            // Colours: events and rage tint the cat themselves and restore home colours after; only tint when idle.
            bool tint = !(pose.Tint.r > 0.999f && pose.Tint.g > 0.999f && pose.Tint.b > 0.999f);
            if ((tint || _tinted) && !Busy())
            {
                G.TintHome(pose.Tint);
                _tinted = tint;
            }
        }

        // ---------------- subliminal frames ----------------

        private static readonly string[] BuiltIn = { "teeth", "eyes", "stare" };
        private readonly List<Sprite> _dropIns = new List<Sprite>();
        private static Sprite _circle;

        public int VariantCount => BuiltIn.Length + _dropIns.Count;
        public string VariantName(int i) => i < BuiltIn.Length ? BuiltIn[i] : "png " + (i - BuiltIn.Length + 1);

        /// <summary>For exactly one rendered frame, the cat is something else. Variant -1 = random.</summary>
        public void Subliminal(int variant = -1)
        {
            if (_flashing || !R.BodyImage) return;
            if (variant < 0) variant = SubliminalRules.NextVariant(_rng, _lastVariant, VariantCount);
            _lastVariant = variant;
            _lastSubliminal = Now;
            Host.StartCoroutine(Flash(variant));
        }

        private IEnumerator Flash(int variant)
        {
            _flashing = true;
            GameObject overlay = null;
            var render = BongoCat.OnDemandRenderHelper.Instance;
            // Ask for rendering a frame ahead, so the frame with the overlay is really drawn even when the game idles.
            bool held = render != null;
            render?.ResumeRendering();
            yield return null;
            try
            {
                var body = R.BodyImage.rectTransform;
                var corners = new Vector3[4];
                body.GetWorldCorners(corners);
                var size = new Vector2(Mathf.Abs(corners[2].x - corners[0].x), Mathf.Abs(corners[2].y - corners[0].y));
                var center = (corners[0] + corners[2]) / 2f;
                var root = Fakes.Panel(center, size, new Color(0, 0, 0, 0));
                overlay = root.gameObject;
                Draw(variant, root, size);
            }
            catch (Exception e) { Plugin.Log.LogWarning($"ambient: subliminal failed: {e.Message}"); }
            yield return new WaitForEndOfFrame(); // the one frame it's drawn in
            if (overlay) Object.Destroy(overlay);
            yield return null;                   // and one clean frame after
            if (held) render.TryPauseRendering();
            _flashing = false;
            Plugin.Log.LogInfo($"ambient: subliminal {VariantName(variant)}");
        }

        private void Draw(int variant, RectTransform root, Vector2 size)
        {
            if (variant >= BuiltIn.Length) { Img(root, Vector2.zero, size, Color.white, _dropIns[variant - BuiltIn.Length]); return; }
            float w = size.x, h = size.y;
            switch (BuiltIn[variant])
            {
                case "teeth":
                    Fakes.Panel(new Vector2(0f, -h * 0.12f), new Vector2(w * 0.62f, h * 0.2f), new Color(0.45f, 0.05f, 0.08f), root);
                    for (int i = 0; i < 8; i++)
                    {
                        float x = (i - 3.5f) * w * 0.072f;
                        Fakes.Panel(new Vector2(x, -h * 0.07f), new Vector2(w * 0.062f, h * 0.085f), new Color(0.96f, 0.93f, 0.82f), root);
                        Fakes.Panel(new Vector2(x, -h * 0.17f), new Vector2(w * 0.062f, h * 0.075f), new Color(0.93f, 0.9f, 0.78f), root);
                    }
                    break;
                case "eyes":
                    int n = Random.Range(9, 15);
                    for (int i = 0; i < n; i++)
                    {
                        var p = new Vector2(Random.Range(-0.38f, 0.38f) * w, Random.Range(-0.15f, 0.4f) * h);
                        float s = Random.Range(0.07f, 0.13f) * w;
                        Eye(root, p, s, (Win32.CursorUnityPos() - ((Vector2)root.position + p)));
                    }
                    break;
                default: // stare: two huge eyes locked on the cursor
                    for (int i = -1; i <= 1; i += 2)
                    {
                        var p = new Vector2(i * w * 0.17f, h * 0.12f);
                        Eye(root, p, w * 0.3f, (Win32.CursorUnityPos() - ((Vector2)root.position + p)), new Color(1f, 0.85f, 0.85f));
                    }
                    break;
            }
        }

        private void Eye(RectTransform root, Vector2 at, float size, Vector2 look, Color? white = null)
        {
            float m = look.magnitude;
            look = m < 0.001f ? Vector2.zero : look / m;
            Img(root, at, new Vector2(size, size * 0.8f), white ?? Color.white, Circle());
            Img(root, at + look * size * 0.22f, new Vector2(size * 0.42f, size * 0.42f), Color.black, Circle());
        }

        private void Img(RectTransform parent, Vector2 at, Vector2 size, Color c, Sprite s)
        {
            var rt = Fakes.Panel(at, size, c, parent);
            var img = rt.GetComponent<Image>();
            img.sprite = s;
            img.preserveAspect = false;
        }

        internal static Sprite Circle()
        {
            if (_circle) return _circle;
            const int n = 64;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = x - n / 2f + 0.5f, dy = y - n / 2f + 0.5f;
                    float a = Mathf.Clamp01(n / 2f - Mathf.Sqrt(dx * dx + dy * dy));
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            tex.SetPixels32(px);
            tex.Apply();
            _circle = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 1f);
            return _circle;
        }

        /// <summary>Optional PNGs in BepInEx\plugins\CursedBongo\subliminal: one frame each, like the sounds folder.</summary>
        private void LoadDropIns()
        {
            try
            {
                string dir = Path.Combine(Path.GetDirectoryName(typeof(AmbientLayer).Assembly.Location) ?? "", "subliminal");
                if (!Directory.Exists(dir)) return;
                foreach (var file in Directory.GetFiles(dir, "*.png"))
                {
                    var tex = new Texture2D(2, 2);
                    if (!ImageConversion.LoadImage(tex, File.ReadAllBytes(file))) continue;
                    _dropIns.Add(Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 1f));
                }
                Plugin.Log.LogInfo($"ambient: {_dropIns.Count} subliminal PNGs from {dir}");
            }
            catch (Exception e) { Plugin.Log.LogWarning($"ambient: couldn't load subliminal PNGs: {e.Message}"); }
        }
    }
}
