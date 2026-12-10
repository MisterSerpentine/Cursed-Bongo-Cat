using System.Collections;
using System.Collections.Generic;
using System.Linq;
using CursedBongo.Core;
using DG.Tweening;
using UnityEngine;
using Image = UnityEngine.UI.Image;
using Random = UnityEngine.Random;

namespace CursedBongo
{
    /// <summary>Wave 4: the cat in your windows (platformer, caret sitter) and body horror (mitosis, sneeze, hiccups, egg).</summary>
    public static class WindowEvents
    {
        public static IReadOnlyList<CatEvent> All => new[]
        {
            // These two read the user's windows / caret position, so they stay local: never triggered by friends.
            CatEvent.Of("Platformer", 2, Platformer, cooldown: 300f, needs: Needs.Stretch),
            CatEvent.Of("CaretSitter", 1, CaretSitter, cooldown: 180f),
            CatEvent.Of("Mitosis", 2, Mitosis, cooldown: 240f, remoteSafe: true),
            CatEvent.Of("Sneeze", 1, Sneeze, cooldown: 120f, remoteSafe: true),
            CatEvent.Of("Hiccup", 1, Hiccup, cooldown: 120f, remoteSafe: true),
            CatEvent.Of("Egg", 2, Egg, cooldown: 300f, remoteSafe: true),
        };

        /// <summary>Moves t to `to` along an arc `height` px high.</summary>
        private static IEnumerator Hop(Transform t, Vector3 to, float height, float seconds)
        {
            if (!t) yield break;
            var from = t.position;
            for (float u = 0; u < 1f; u += Time.deltaTime / seconds)
            {
                if (!t) yield break;
                var p = Vector3.Lerp(from, to, u);
                p.y += 4f * height * u * (1f - u);
                t.position = p;
                yield return null;
            }
            if (t) t.position = to;
        }

        /// <summary>Distance from the cat's position to its feet.</summary>
        private static float Foot(EventContext c) => c.CatWidth * 0.4f;

        // ---------------- platformer ----------------

        /// <summary>Walks along the tops of your windows, jumps between them, falls off and lands on the taskbar.</summary>
        private static IEnumerator Platformer(EventContext c)
        {
            yield return c.Desk.Stretch();
            if (!c.Desk.Stretched) yield break;
            var root = c.Root;
            root.DOKill();
            Vector3 home = root.position;
            float foot = Foot(c);
            var plats = WindowTops.Read(c.Desk, 60);
            var w = new PlatformWalker(home.x, home.y - foot);
            float dir = Random.value < 0.5f ? -1f : 1f;
            w.Jump(dir * 150f, 900f);
            Sfx.Play(SoundSynth.Boing, 0.7f, 0f);
            c.Say("the floor is lava");

            float minX = c.CatWidth * 0.4f, maxX = c.Desk.Layout.Bounds.Width - c.CatWidth * 0.4f;
            float duration = Random.Range(30f, 45f), nextRead = 0.1f, nextThink = 1.5f;
            for (float t = 0; t < duration; t += Time.deltaTime)
            {
                if (t >= nextRead) { plats = WindowTops.Read(c.Desk, 60); nextRead = t + 0.1f; }
                if (!w.Airborne)
                {
                    w.Vx = dir * 240f;
                    if (t >= nextThink)
                    {
                        nextThink = t + Random.Range(1.2f, 3f);
                        var targets = plats.Where(p => p.Id != w.On && Mathf.Abs((p.X0 + p.X1) / 2f - w.X) < 1100f && p.Y - w.Y < 600f && p.X1 - p.X0 > 80f).ToList();
                        if (targets.Count > 0 && Random.value < 0.65f)
                        {
                            var p = targets[Random.Range(0, targets.Count)];
                            float tx = Random.Range(p.X0 + 40f, p.X1 - 40f);
                            var (vx, vy) = Platforms.JumpTo(w.X, w.Y, tx, p.Y, w.Gravity, Random.Range(100f, 220f));
                            w.Jump(vx, vy);
                            dir = vx < 0f ? -1f : 1f;
                            Sfx.Play(SoundSynth.Boing, 0.5f, 0.2f);
                        }
                        else dir = -dir;
                    }
                }
                float floor = c.Desk.MonitorRectUnity(c.MonitorAt(new Vector3(w.X, w.Y, 0f))).yMin;
                bool wasAir = w.Airborne;
                w.Step(Mathf.Min(Time.deltaTime, 0.05f), plats, floor);
                if (wasAir && !w.Airborne) c.Fx.Punch(0.15f);
                if (w.X < minX || w.X > maxX) { w.X = Mathf.Clamp(w.X, minX, maxX); w.Vx = -w.Vx; dir = -dir; }
                float bob = w.Airborne ? 0f : Mathf.Abs(Mathf.Sin(t * 12f)) * 6f;
                root.position = new Vector3(w.X, w.Y + foot + bob, 0f);
                c.Fx.SetTilt(root, w.Airborne ? Mathf.Clamp(-w.Vx * 0.03f, -25f, 25f) : -dir * 6f);
                yield return null;
            }
            c.Fx.SetTilt(root, 0f);
            c.Say("ok im done");
            Sfx.Play(SoundSynth.Boing, 0.7f, 0f);
            yield return Hop(root, home, 260f, 0.9f);
            yield return new WaitForSeconds(0.3f);
        }

        // ---------------- caret sitter ----------------

        /// <summary>Shrinks and sits on top of your text cursor, following it as you type. Position only, never the text.</summary>
        private static IEnumerator CaretSitter(EventContext c)
        {
            if (!Native.CaretRect(out var caret)) { Plugin.Log.LogInfo("caret: no caret in the focused app, skipping"); yield break; }
            // Tier 1 runs at Mild, which never stretches the window: only a caret on the cat's own monitor(s) counts.
            if (c.Desk.Covered.IndexAt(caret.Left, caret.Top) < 0) { Plugin.Log.LogInfo("caret: caret is on another monitor, skipping"); yield break; }

            var root = c.Root;
            var home = c.G.HomeScale;
            root.DOKill();
            root.DOScale(Vector3.zero, 0.15f);
            yield return new WaitForSeconds(0.2f);
            root.localScale = home * 0.3f;
            Vector3 Target(IntRect r) => c.Desk.ToUnity(r.Left, r.Top) + new Vector3(0f, Foot(c), 0f);
            root.position = Target(caret);
            root.localScale = Vector3.zero;
            root.DOScale(home * 0.3f, 0.2f).SetEase(Ease.OutBack);
            Sfx.Play(SoundSynth.Squeak, 0.6f, 0f);
            c.Say("comfy");

            float lost = 0f, nextRead = 0f;
            var last = caret;
            for (float t = 0; t < 20f && lost < 2f; t += Time.deltaTime)
            {
                if (t >= nextRead)
                {
                    nextRead = t + 0.05f;
                    if (Native.CaretRect(out var now) && c.Desk.Covered.IndexAt(now.Left, now.Top) >= 0)
                    {
                        lost = 0f;
                        if (now.Left != last.Left || now.Top != last.Top) { c.Fx.SelfTap(); last = now; } // "types" along
                    }
                    else lost += 0.05f;
                }
                root.position = Vector3.Lerp(root.position, Target(last), Mathf.Min(1f, 12f * Time.deltaTime));
                yield return null;
            }
            c.Say(lost >= 2f ? "where'd it go" : "ok that's enough typing");
            yield return new WaitForSeconds(0.8f);
            root.DOScale(Vector3.zero, 0.15f);
            yield return new WaitForSeconds(0.2f);
        }

        // ---------------- mitosis ----------------

        /// <summary>Every keypress splits off another cat (24 at most); then they all squelch back into one fat cat.</summary>
        private static IEnumerator Mitosis(EventContext c)
        {
            const int Cap = 24;
            var root = c.Root;
            var home = c.G.HomeScale;
            var r = c.Desk.MonitorRectUnity(c.Desk.CurrentMonitor);
            float m = c.CatWidth * 0.4f;
            var cats = new List<Transform>();
            c.Say("i feel... divided");
            float seen = c.RecentTaps.Count > 0 ? c.RecentTaps[c.RecentTaps.Count - 1] : 0f;
            float nextAuto = 0.8f;

            void Split()
            {
                if (cats.Count >= Cap) return;
                var parent = cats.Count > 0 && Random.value < 0.7f ? cats[Random.Range(0, cats.Count)] : root;
                if (!parent) parent = root;
                var made = c.Fx.SpawnClones(1, parent.position);
                if (made.Count == 0) return;
                var k = made[0];
                k.localScale = home * 0.85f;
                float a = Random.Range(0f, 6.283f), d = Random.Range(90f, 170f);
                var to = parent.position + new Vector3(Mathf.Cos(a) * d, Mathf.Sin(a) * d, 0f);
                to = new Vector3(Mathf.Clamp(to.x, r.xMin + m, r.xMax - m), Mathf.Clamp(to.y, r.yMin + m, r.yMax - m), 0f);
                k.DOMove(to, 0.6f).SetEase(Ease.OutElastic);
                Sfx.Play(SoundSynth.Squelch, 0.5f, 0.06f);
                cats.Add(k);
            }

            for (float t = 0; t < 15f; t += Time.deltaTime)
            {
                int fresh = 0;
                for (int i = c.RecentTaps.Count - 1; i >= 0 && c.RecentTaps[i] > seen; i--) fresh++;
                if (fresh > 0) { seen = c.RecentTaps[c.RecentTaps.Count - 1]; nextAuto = t + 0.8f; }
                else if (t >= nextAuto) { fresh = 1; nextAuto = t + 0.6f; } // no input: it splits anyway
                for (int i = 0; i < fresh; i++) Split();
                if (fresh > 0) foreach (var k in cats) if (k && Random.value < 0.5f) c.Fx.SelfTap(k.GetComponent<BongoCat.Cat>());
                foreach (var k in cats) // the wobble
                    if (k) k.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 9f + k.GetInstanceID()) * 8f);
                yield return null;
            }

            c.Say("REUNITE");
            foreach (var k in cats) if (k) { k.DOKill(); k.DOMove(root.position, 0.7f).SetEase(Ease.InBack); k.DOScale(home * 0.3f, 0.7f); }
            yield return new WaitForSeconds(0.75f);
            foreach (var k in cats) if (k) Object.Destroy(k.gameObject);
            Sfx.Play(SoundSynth.Squelch, 1f, 0f);
            float fat = 1.4f + 0.04f * cats.Count;
            root.DOScale(new Vector3(home.x * fat * 1.2f, home.y * fat, home.z), 0.4f).SetEase(Ease.OutElastic);
            c.Say(cats.Count >= Cap ? "i contain multitudes" : "ate my siblings");
            yield return new WaitForSeconds(2.5f);
            Sfx.Play(SoundSynth.Fart, 0.5f, 0f);
            root.DOScale(home, 2f).SetEase(Ease.OutElastic);
            yield return new WaitForSeconds(2f);
        }

        // ---------------- sneeze and hiccups ----------------

        /// <summary>"ah... ah..." then a sneeze that shakes everything on the game's own canvases (never real windows).</summary>
        private static IEnumerator Sneeze(EventContext c)
        {
            var root = c.Root;
            var home = c.G.HomeScale;
            for (int i = 0; i < 2; i++)
            {
                c.Say(i == 0 ? "ah..." : "ah... AH...");
                root.DOScale(new Vector3(home.x * 0.95f, home.y * (1.1f + 0.08f * i), home.z), 0.8f).SetEase(Ease.OutQuad);
                c.Fx.SetTilt(root, 8f + 6f * i);
                yield return new WaitForSeconds(Random.Range(1.1f, 1.6f));
            }
            Sfx.Play(SoundSynth.Sneeze, 1f, 0f);
            yield return new WaitForSeconds(0.6f); // the "CHOO" lands here
            c.Say("CHOO");
            c.Fx.SetTilt(root, -15f);
            root.DOScale(new Vector3(home.x * 1.15f, home.y * 0.85f, home.z), 0.12f);
            c.Fx.Rocket();

            // Shake every direct child of every root overlay canvas of the game, then put each one back exactly.
            var parts = new List<(Transform t, Vector3 at)>();
            foreach (var cv in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                if (cv && cv.isRootCanvas && cv.renderMode == RenderMode.ScreenSpaceOverlay && cv.transform != c.Fakes.CanvasRect)
                    foreach (Transform ch in cv.transform) parts.Add((ch, ch.position));
            void PutBack() { foreach (var p in parts) if (p.t) p.t.position = p.at; }
            c.OnCleanUp.Insert(0, PutBack);
            for (float t = 0; t < 0.7f; t += Time.deltaTime)
            {
                float amp = 25f * (1f - t / 0.7f);
                foreach (var p in parts) if (p.t) p.t.position = p.at + new Vector3(Random.Range(-amp, amp), Random.Range(-amp, amp), 0f);
                yield return null;
            }
            PutBack();
            c.Fx.SetTilt(root, 0f);
            root.DOScale(home, 0.3f).SetEase(Ease.OutBack);
            yield return new WaitForSeconds(0.8f);
            c.Say(Random.value < 0.5f ? "bless me" : "sorry. allergic to you");
            yield return new WaitForSeconds(1f);
        }

        /// <summary>5 to 8 hiccups over ~10 s: each one a little hop that lands somewhere slightly else.</summary>
        private static IEnumerator Hiccup(EventContext c)
        {
            var root = c.Root;
            root.DOKill();
            Vector3 home = root.position;
            var r = c.Desk.MonitorRectUnity(c.Desk.CurrentMonitor);
            float m = c.CatWidth * 0.5f;
            int n = Random.Range(5, 9);
            c.Say("*hic*");
            for (int i = 0; i < n; i++)
            {
                Sfx.Play(SoundSynth.Hic, 1f, 0f);
                c.Fx.Punch(0.2f);
                var to = root.position + new Vector3(Random.Range(40f, 140f) * (Random.value < 0.5f ? -1f : 1f), Random.Range(-50f, 50f), 0f);
                to = new Vector3(Mathf.Clamp(to.x, r.xMin + m, r.xMax - m), Mathf.Clamp(to.y, r.yMin + m, r.yMax - m), 0f);
                root.position = Vector3.Lerp(root.position, to, 0.6f); // the short teleport...
                yield return Hop(root, to, 40f, 0.2f);                 // ...and the little hop
                if (i == n / 2) c.Say("*hic* make it st*hic*op");
                yield return new WaitForSeconds(Random.Range(0.8f, 1.6f));
            }
            c.Say("i think it's gone");
            yield return new WaitForSeconds(1f);
            yield return Hop(root, home, 60f, 0.4f);
            if (Random.value < 0.5f) { Sfx.Play(SoundSynth.Hic, 1f, 0f); c.Fx.Punch(0.2f); c.Say("*hic*"); }
            yield return new WaitForSeconds(0.8f);
        }

        // ---------------- egg ----------------

        /// <summary>Strains, lays an egg onto the floor (the taskbar if there's one under it), and it hatches a tiny cat.</summary>
        private static IEnumerator Egg(EventContext c)
        {
            var root = c.Root;
            var home = c.G.HomeScale;
            var r = c.Desk.MonitorRectUnity(c.Desk.CurrentMonitor);
            float floor = r.yMin;
            foreach (var tb in WindowTops.TaskbarRects())
            {
                var top = c.Desk.ToUnity((tb.Left + tb.Right) / 2, tb.Top);
                if (tb.Width > tb.Height && r.Contains(new Vector3(top.x, top.y + 1f, 0f)) && top.y < r.yMin + r.height * 0.3f) floor = Mathf.Max(floor, top.y);
            }

            c.Say("hnnnnngh");
            c.Fx.Shake(6f, 2.2f);
            for (float t = 0; t < 2.2f; t += Time.deltaTime)
            {
                c.Fx.Tint(Color.Lerp(Color.white, new Color(1f, 0.55f, 0.55f), Mathf.Abs(Mathf.Sin(t * 3f))));
                root.localScale = new Vector3(home.x * (1f + 0.06f * Mathf.Sin(t * 20f)), home.y * (0.92f + 0.04f * Mathf.Sin(t * 20f)), home.z);
                yield return null;
            }
            c.G.Restore(c.R);
            Sfx.Play(SoundSynth.Pop, 1f, 0f);

            var eggSize = new Vector2(46f, 60f);
            var start = root.position - new Vector3(0f, Foot(c) * 0.6f, 0f);
            start.x = Mathf.Clamp(start.x, r.xMin + 60f, r.xMax - 60f);
            var egg = c.Fakes.Panel(start, eggSize, new Color(0.98f, 0.95f, 0.85f));
            var img = egg.GetComponent<Image>();
            img.sprite = AmbientLayer.Circle();
            var rest = new Vector3(start.x, floor + eggSize.y / 2f, 0f);
            egg.DOMove(rest, 0.7f).SetEase(Ease.OutBounce);
            c.Say("oh");
            yield return new WaitForSeconds(1.5f);

            for (int i = 0; i < 3; i++)
            {
                for (float t = 0; t < 0.6f; t += Time.deltaTime)
                {
                    if (egg) egg.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 30f) * 14f * (1f - t / 0.6f));
                    yield return null;
                }
                Sfx.Play(SoundSynth.Crack, 0.9f, 0f);
                var crack = c.Fakes.Panel(new Vector2(Random.Range(-10f, 10f), 6f - i * 8f), new Vector2(26f + i * 6f, 3f), new Color(0.3f, 0.25f, 0.2f), egg);
                crack.localRotation = Quaternion.Euler(0f, 0f, Random.Range(-35f, 35f));
                yield return new WaitForSeconds(Random.Range(0.7f, 1.3f));
            }

            Sfx.Play(SoundSynth.Pop, 1f, 0f);
            Sfx.Play(SoundSynth.Squeak, 0.8f, 0f);
            for (int i = 0; i < 6; i++) // shell bits fly off
            {
                var bit = c.Fakes.Panel(rest, new Vector2(12f, 10f), new Color(0.98f, 0.95f, 0.85f));
                bit.GetComponent<Image>().sprite = AmbientLayer.Circle();
                StartHop(c, bit, rest + new Vector3(Random.Range(-90f, 90f), -eggSize.y / 2f + 5f, 0f), Random.Range(40f, 90f), 0.5f);
            }
            if (egg) egg.gameObject.SetActive(false);

            var kids = c.Fx.SpawnClones(1, rest);
            if (kids.Count == 0) { yield return new WaitForSeconds(1f); yield break; }
            var kid = kids[0];
            kid.localScale = home * 0.22f;
            float kFoot = c.CatWidth * 0.22f * 0.4f;
            var kCat = kid.GetComponent<BongoCat.Cat>();
            c.Say("it's a boy");
            float x = rest.x, dir = Random.value < 0.5f ? -1f : 1f, nextTurn = Random.Range(1f, 3f), nextSqueak = 0.5f;
            for (float t = 0; t < 15f && kid; t += Time.deltaTime)
            {
                Vector2 cur = Win32.CursorUnityPos();
                bool scared = Mathf.Abs(cur.x - x) < 120f && Mathf.Abs(cur.y - floor) < 200f;
                if (scared) dir = cur.x < x ? 1f : -1f;
                else if (t >= nextTurn) { dir = -dir; nextTurn = t + Random.Range(1f, 3f); }
                x += dir * (scared ? 420f : 200f) * Time.deltaTime;
                if (x < r.xMin + 30f || x > r.xMax - 30f) { dir = -dir; x = Mathf.Clamp(x, r.xMin + 30f, r.xMax - 30f); }
                kid.position = new Vector3(x, floor + kFoot + Mathf.Abs(Mathf.Sin(t * 14f)) * 14f, 0f);
                kid.localRotation = Quaternion.Euler(0f, 0f, -dir * 8f);
                if (t >= nextSqueak) { Sfx.Play(SoundSynth.Squeak, 0.35f, 0f); c.Fx.SelfTap(kCat); nextSqueak = t + Random.Range(0.8f, 2f); }
                yield return null;
            }
            if (!kid) yield break;
            kid.localRotation = Quaternion.identity;
            Sfx.Play(SoundSynth.Boing, 0.6f, 0f);
            yield return Hop(kid, root.position, 220f, 0.8f);
            if (kid) Object.Destroy(kid.gameObject);
            c.Fx.Punch(0.3f);
            c.Fx.Hearts(3, root.position);
            c.Say(Random.value < 0.5f ? "welcome home son" : "absorbed. as nature intended");
            yield return new WaitForSeconds(1.5f);
        }

        private static void StartHop(EventContext c, RectTransform t, Vector3 to, float height, float seconds) =>
            c.Host.StartCoroutine(Hop(t, to, height, seconds));
    }
}
