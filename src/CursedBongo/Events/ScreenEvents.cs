using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

namespace CursedBongo
{
    /// <summary>
    /// Tier 3 desktop effects: a snapshot of your desktop melts, shatters, flips or gets eaten, then vanishes.
    /// Snapshots live in memory only and are destroyed with the effect.
    /// </summary>
    public static class ScreenEvents
    {
        public static IReadOnlyList<CatEvent> All => new[]
        {
            CatEvent.Of("Melt", 3, Melt, cooldown: 900f),
            CatEvent.Of("Shatter", 3, Shatter, cooldown: 900f),
            CatEvent.Of("Flip", 3, Flip, cooldown: 900f),
            CatEvent.Of("Eaten", 3, Eaten, cooldown: 900f),
        };

        private struct Shot { public Texture2D Tex; public Rect Rect; }

        /// <summary>Stretches (if possible), snapshots every covered monitor, and puts black behind where the pieces go.</summary>
        private static IEnumerator Grab(EventContext c, List<Shot> shots, List<Graphic> fade)
        {
            yield return c.Desk.Stretch();
            yield return null;
            foreach (int m in Tier3Events.CoveredMonitors(c))
            {
                var tex = ScreenGrab.Capture(c.Desk.Layout.Monitors[m]);
                if (!tex) continue;
                c.Fakes.Track(tex);
                shots.Add(new Shot { Tex = tex, Rect = c.Desk.MonitorRectUnity(m) });
            }
            // Behind the game's UI, so the live cat stays visible on top of the wrecked desktop.
            c.Fakes.SetBehindGame(true);
            foreach (var s in shots) fade.Add(c.Fakes.FullScreen(s.Rect, Color.black).GetComponent<Graphic>());
        }

        private static List<RawImage> Tiles(EventContext c, Shot s, int cols, int rows, List<Graphic> fade)
        {
            var list = new List<RawImage>();
            float tw = s.Rect.width / cols, th = s.Rect.height / rows;
            for (int y = 0; y < rows; y++)
                for (int x = 0; x < cols; x++)
                {
                    var r = new Rect(s.Rect.xMin + x * tw, s.Rect.yMin + y * th, tw + 1f, th + 1f);
                    var img = ScreenGrab.Show(c.Fakes, s.Tex, r, new Rect((float)x / cols, (float)y / rows, 1f / cols, 1f / rows));
                    list.Add(img);
                    fade.Add(img);
                }
            return list;
        }

        private static IEnumerator FadeOut(List<Graphic> gs, float seconds)
        {
            var start = new List<Color>();
            foreach (var g in gs) start.Add(g ? g.color : Color.clear);
            for (float t = 0; t < seconds; t += Time.deltaTime)
            {
                for (int i = 0; i < gs.Count; i++) if (gs[i]) { var col = start[i]; col.a *= 1f - t / seconds; gs[i].color = col; }
                yield return null;
            }
        }

        /// <summary>The desktop melts down into the void in 24 drippy strips.</summary>
        private static IEnumerator Melt(EventContext c)
        {
            var shots = new List<Shot>(); var fade = new List<Graphic>();
            yield return Grab(c, shots, fade);
            if (shots.Count == 0) yield break;
            var strips = new List<(RectTransform rt, float speed)>();
            foreach (var s in shots)
                foreach (var img in Tiles(c, s, 24, 1, fade))
                    strips.Add((img.rectTransform, Random.Range(0.25f, 1.2f)));
            c.Say("uh oh");
            yield return new WaitForSeconds(0.6f);
            for (float t = 0; t < 4f; t += Time.deltaTime)
            {
                foreach (var (rt, speed) in strips) if (rt) rt.position += new Vector3(0f, -speed * (60f + t * 260f) * Time.deltaTime, 0f);
                yield return null;
            }
            c.Say("i think i broke it");
            yield return FadeOut(fade, 0.6f);
        }

        /// <summary>The desktop cracks into tiles that fly apart.</summary>
        private static IEnumerator Shatter(EventContext c)
        {
            var shots = new List<Shot>(); var fade = new List<Graphic>();
            yield return Grab(c, shots, fade);
            if (shots.Count == 0) yield break;
            var parts = new List<(RectTransform rt, Vector3 v, float spin)>();
            foreach (var s in shots)
                foreach (var img in Tiles(c, s, 8, 6, fade))
                {
                    Vector3 away = (Vector3)(img.rectTransform.position - (Vector3)s.Rect.center);
                    Vector3 v = away.normalized * Random.Range(300f, 900f) + new Vector3(0f, Random.Range(200f, 600f), 0f);
                    parts.Add((img.rectTransform, v, Random.Range(-360f, 360f)));
                }
            c.Fx.Punch(0.6f);
            c.Fx.SelfTap();
            c.Say("CRACK");
            yield return new WaitForSeconds(0.5f);
            for (float t = 0; t < 2.5f; t += Time.deltaTime)
            {
                for (int i = 0; i < parts.Count; i++)
                {
                    var (rt, v, spin) = parts[i];
                    if (!rt) continue;
                    v.y -= 1400f * Time.deltaTime;
                    rt.position += v * Time.deltaTime;
                    rt.localRotation = Quaternion.Euler(0f, 0f, spin * t);
                    parts[i] = (rt, v, spin);
                }
                yield return null;
            }
            yield return FadeOut(fade, 0.4f);
        }

        /// <summary>The whole desktop flips upside down. Then back. Probably.</summary>
        private static IEnumerator Flip(EventContext c)
        {
            var shots = new List<Shot>(); var fade = new List<Graphic>();
            yield return Grab(c, shots, fade);
            if (shots.Count == 0) yield break;
            var imgs = new List<RawImage>();
            foreach (var s in shots) imgs.AddRange(Tiles(c, s, 1, 1, fade));
            c.Say("australia mode: desktop edition");
            foreach (var img in imgs) img.rectTransform.DOLocalRotate(new Vector3(0f, 0f, 180f), 0.9f).SetEase(Ease.OutBack);
            yield return new WaitForSeconds(3.9f);
            foreach (var img in imgs) img.rectTransform.DOLocalRotate(Vector3.zero, 0.7f).SetEase(Ease.InOutCubic);
            yield return new WaitForSeconds(0.8f);
            yield return FadeOut(fade, 0.3f);
        }

        /// <summary>The cat eats your desktop, tile by tile.</summary>
        private static IEnumerator Eaten(EventContext c)
        {
            var shots = new List<Shot>(); var fade = new List<Graphic>();
            yield return Grab(c, shots, fade);
            if (shots.Count == 0) yield break;
            var tiles = new List<RawImage>();
            foreach (var s in shots) tiles.AddRange(Tiles(c, s, 16, 10, fade));

            var root = c.Root;
            Vector3 start = root.position;
            var b = new Rect(shots[0].Rect.position, shots[0].Rect.size);
            foreach (var s in shots) { b.xMin = Mathf.Min(b.xMin, s.Rect.xMin); b.xMax = Mathf.Max(b.xMax, s.Rect.xMax); }
            c.Say("nom");
            root.DOKill();
            float rows = 3f;
            for (int pass = 0; pass < rows; pass++)
            {
                float y = shots[0].Rect.yMin + shots[0].Rect.height * (pass + 0.5f) / rows;
                bool ltr = pass % 2 == 0;
                float x0 = ltr ? b.xMin : b.xMax, x1 = ltr ? b.xMax : b.xMin;
                float dur = Mathf.Abs(x1 - x0) / 1800f;
                for (float t = 0; t < dur; t += Time.deltaTime)
                {
                    root.position = new Vector3(Mathf.Lerp(x0, x1, t / dur), y + Mathf.Sin(t * 20f) * 20f, 0f);
                    foreach (var tile in tiles)
                    {
                        if (!tile || tile.rectTransform.localScale.x < 0.99f) continue;
                        if (((Vector2)(tile.rectTransform.position - root.position)).magnitude < 170f)
                        {
                            tile.rectTransform.DOScale(Vector3.zero, 0.15f);
                            if (Random.value < 0.15f) { c.Fx.SelfTap(); c.Fx.Punch(0.2f); }
                        }
                    }
                    yield return null;
                }
            }
            c.Say("burp");
            root.DOMove(start, 0.6f);
            yield return FadeOut(fade, 0.5f);
        }
    }
}
