using System.Collections;
using System.Collections.Generic;
using CursedBongo.Core;
using DG.Tweening;
using UnityEngine;
using Image = UnityEngine.UI.Image;

namespace CursedBongo
{
    /// <summary>Tier 2 — Bold: the cat leaves its monitor.</summary>
    public static class Tier2Events
    {
        public static IReadOnlyList<CatEvent> All => new[]
        {
            CatEvent.Of("Escape", 2, Escape, cooldown: 180f, needs: Needs.Stretch | Needs.MultiMonitor, remoteSafe: true),
            CatEvent.Of("Hopscotch", 2, Hopscotch, cooldown: 180f, needs: Needs.MultiMonitor, remoteSafe: true),
            CatEvent.Of("ErrorPopup", 2, ErrorPopup, cooldown: 150f, remoteSafe: true),
            CatEvent.Of("ProgressBar", 2, ProgressBar, cooldown: 150f, remoteSafe: true),
            CatEvent.Of("Peekaboo", 2, Peekaboo, cooldown: 180f, needs: Needs.Stretch | Needs.MultiMonitor, remoteSafe: true),
            CatEvent.Of("CloneEveryMonitor", 2, CloneEveryMonitor, cooldown: 180f, needs: Needs.Stretch, remoteSafe: true),
            CatEvent.Of("Conga", 2, Conga, cooldown: 240f, needs: Needs.Stretch, remoteSafe: true),
            CatEvent.Of("Gravity", 2, Gravity, cooldown: 180f, needs: Needs.Stretch, remoteSafe: true),
            CatEvent.Of("CatRain", 2, CatRain, cooldown: 240f, needs: Needs.Stretch, remoteSafe: true),
            CatEvent.Of("CursorKidnap", 2, CursorKidnap, cooldown: 240f, needs: Needs.RealTricks),
            CatEvent.Of("WindowBully", 2, WindowBully, cooldown: 240f, needs: Needs.RealTricks),
            CatEvent.Of("FakeUpdate", 2, FakeUpdate, cooldown: 240f, remoteSafe: true),
            CatEvent.Of("Captcha", 2, Captcha, cooldown: 240f, remoteSafe: true),
            CatEvent.Of("Hacker", 2, Hacker, cooldown: 240f, remoteSafe: true),
        };

        /// <summary>Moves a fake away from the cursor when it comes within <paramref name="radius"/>. True if it moved.</summary>
        public static bool RunAway(RectTransform rt, System.Func<Vector3, Vector3> clamp, float radius, float speed)
        {
            Vector2 cursor = Win32.CursorUnityPos();
            Vector2 away = (Vector2)rt.position - cursor;
            if (away.magnitude >= radius) return false;
            Vector2 dir = away.magnitude < 1f ? Vector2.right : away / away.magnitude;
            rt.position = clamp(rt.position + (Vector3)(dir * speed * Time.deltaTime));
            return true;
        }

        private static Rect CatMonitor(EventContext c) => c.Desk.MonitorRectUnity(c.Desk.CurrentMonitor);

        private static System.Func<Vector3, Vector3> ClampTo(Rect r, float mx, float my) =>
            p => new Vector3(Mathf.Clamp(p.x, r.xMin + mx, r.xMax - mx), Mathf.Clamp(p.y, r.yMin + my, r.yMax - my), 0f);

        /// <summary>"Installing Cat 2.0": a blue update screen over the cat's monitor that counts to 97, back down, then 404%.</summary>
        private static IEnumerator FakeUpdate(EventContext c)
        {
            c.Clickable();
            var r = CatMonitor(c);
            var screen = c.Fakes.FullScreen(r, new Color(0f, 0.35f, 0.7f, 0.82f));
            bool clicked = false;
            Fakes.OnClick(screen, () => clicked = true);
            var spin = c.Fakes.Spinner(screen, new Vector2(0f, 90f), 22f, Color.white);
            var pctBox = c.Fakes.Panel(new Vector2(0f, 10f), new Vector2(900f, 50f), new Color(0, 0, 0, 0), screen);
            var pct = c.Fakes.Text(pctBox, "Working on updates  0%", 30f, Color.white);
            var subBox = c.Fakes.Panel(new Vector2(0f, -70f), new Vector2(900f, 90f), new Color(0, 0, 0, 0), screen);
            var sub = c.Fakes.Text(subBox, "Installing Cat 2.0\nDon't turn off your computer.", 24f, Color.white);
            const float duration = 20f;
            for (float t = 0; t < duration && !clicked; t += Time.deltaTime)
            {
                pct.text = $"Working on updates  {Mathf.RoundToInt(Core.UpdateCurve.Percent(t, duration))}%";
                if (spin) spin.localRotation = Quaternion.Euler(0f, 0f, -300f * t);
                yield return null;
            }
            if (clicked) { c.Say("HEY i was updating"); yield return new WaitForSeconds(0.8f); yield break; }
            pct.text = "Update failed successfully";
            sub.text = "Your cat is now Cat 1.0. Undoing changes forever.";
            if (spin) spin.gameObject.SetActive(false);
            Sfx.Play(Core.SoundSynth.Ding, 1f, 0f);
            for (float t = 0; t < 2f && !clicked; t += Time.deltaTime) yield return null;
        }

        /// <summary>"Select all squares with a cat": every square is the cat, and Verify runs away.</summary>
        private static IEnumerator Captcha(EventContext c)
        {
            c.Clickable();
            var r = CatMonitor(c);
            var win = c.Fakes.Window("I'm not a robot", new Vector2(420f, 540f), r.center, new Color(0.97f, 0.97f, 0.97f), out var body);
            bool closed = false, verified = false;
            Fakes.OnClick((RectTransform)win.Find("TitleBar/Close"), () => closed = true);
            var head = c.Fakes.Panel(new Vector2(0f, 200f), new Vector2(400f, 80f), new Color(0.26f, 0.52f, 0.96f), body);
            c.Fakes.Text(head, "Select all squares with a <b>cat</b>", 22f, Color.white);

            var squares = new List<Image>();
            var sprite = c.R.BodyImage ? c.R.BodyImage.sprite : null;
            for (int row = 0; row < 3; row++)
                for (int col = 0; col < 3; col++)
                {
                    var sq = c.Fakes.Panel(new Vector2((col - 1) * 118f, -20f + (1 - row) * 118f), new Vector2(110f, 110f), Color.white, body);
                    var pic = c.Fakes.Panel(Vector2.zero, new Vector2(96f, 96f), new Color(0.9f, 0.9f, 0.9f), sq);
                    var img = pic.GetComponent<Image>();
                    if (sprite) { img.sprite = sprite; img.color = Color.white; img.preserveAspect = true; }
                    var frame = sq.GetComponent<Image>();
                    Fakes.OnClick(sq, () => frame.color = frame.color == Color.white ? new Color(0.26f, 0.52f, 0.96f) : Color.white);
                    squares.Add(frame);
                }

            var statusBox = c.Fakes.Panel(new Vector2(-80f, -225f), new Vector2(220f, 36f), new Color(0, 0, 0, 0), body);
            var status = c.Fakes.Text(statusBox, "", 16f, new Color(0.8f, 0.1f, 0.1f), TMPro.TextAlignmentOptions.Left);
            var verify = c.Fakes.Panel(new Vector2(140f, -225f), new Vector2(110f, 36f), new Color(0.26f, 0.52f, 0.96f), body, raycast: true);
            c.Fakes.Text(verify, "<b>VERIFY</b>", 17f, Color.white);
            Fakes.OnClick(verify, () => verified = true);
            var clamp = ClampTo(r, 60f, 30f);

            string[] wrong = { "Please try again.", "Wrong. There were more cats.", "Are you even trying?" };
            int tries = 0;
            float nextHelp = 6f;
            for (float t = 0; t < 26f && !closed && tries < 3; t += Time.deltaTime)
            {
                RunAway(verify, clamp, 200f, 700f);
                if (t >= nextHelp) { verified = true; c.Fx.SelfTap(); } // the cat "helps" by pressing it
                if (verified)
                {
                    verified = false;
                    nextHelp = t + 6f;
                    status.text = wrong[tries];
                    foreach (var sq in squares) if (sq) sq.color = Color.white;
                    Sfx.Play(Core.SoundSynth.Ding, 0.8f, 0f);
                    tries++;
                }
                yield return null;
            }
            if (closed) { c.Say("coward"); yield return new WaitForSeconds(0.8f); yield break; }
            status.text = "<b>you are not a cat</b>";
            c.Say("ur not one of us");
            yield return new WaitForSeconds(1.5f);
        }

        /// <summary>A green-on-black terminal the cat "hacks" in, typing on its bongos in sync.</summary>
        private static IEnumerator Hacker(EventContext c)
        {
            c.Clickable();
            var r = CatMonitor(c);
            var at = ClampTo(r, 330f, 200f)(c.Root.position + new Vector3(0f, 300f, 0f));
            var term = c.Fakes.Panel(at, new Vector2(640f, 380f), new Color(0.02f, 0.03f, 0.02f, 0.92f), raycast: true);
            bool clicked = false;
            Fakes.OnClick(term, () => clicked = true);
            var text = c.Fakes.Text(term, "", 17f, new Color(0.2f, 1f, 0.3f), TMPro.TextAlignmentOptions.TopLeft);
            var shown = new List<string>();
            System.Action<string> add = line =>
            {
                shown.Add(line);
                if (shown.Count > 12) shown.RemoveAt(0);
                text.text = "<mspace=0.55em>" + string.Join("\n", shown.ToArray()) + "</mspace>";
            };
            c.Say("i'm in");
            add("C:\\CAT> hack.exe --target=treats.db");
            for (float t = 0; t < 15f && !clicked;)
            {
                float wait = Random.Range(0.35f, 0.7f);
                for (float w = 0; w < wait && !clicked; w += Time.deltaTime) yield return null;
                t += wait;
                add("> " + Lines.Hacker.Next());
                c.Fx.SelfTap();
            }
            if (clicked) { c.Say("u saw nothing"); yield return new WaitForSeconds(0.8f); yield break; }
            add("<color=#7CFF7C><b>ACCESS GRANTED: treats.db</b></color>");
            Sfx.Play(Core.SoundSynth.Ding, 1f, 0f);
            c.Say("hehehe");
            for (float t = 0; t < 2f && !clicked; t += Time.deltaTime) yield return null;
        }

        /// <summary>Grabs your real mouse cursor and drags it in circles around the cat for 3 seconds.</summary>
        private static IEnumerator CursorKidnap(EventContext c)
        {
            c.Say("mine");
            c.Fx.Punch(0.3f);
            yield return new WaitForSeconds(0.4f);
            bool escaped = false;
            yield return c.Real.Kidnap(3f, t =>
            {
                var (cx, cy) = c.Desk.ToDesktop(c.Root.position);
                float a = t * 9f;
                return (cx + (int)(Mathf.Cos(a) * 130f), cy + (int)(Mathf.Sin(a) * 130f));
            }, () => escaped = true);
            c.Say(escaped ? "fine, keep it" : "ok u can have it back");
            yield return new WaitForSeconds(1f);
        }

        /// <summary>Walks up to the window you're using and shoves it around. It goes back exactly afterwards.</summary>
        private static IEnumerator WindowBully(EventContext c)
        {
            var h = c.Real.ForegroundTarget();
            if (h == System.IntPtr.Zero) { c.Say("no windows to bully. boring"); yield break; }
            yield return c.Desk.Stretch();
            var w = Native.WindowRect(h);
            var root = c.Root;
            bool fromLeft = Random.value < 0.5f;
            int edgeX = fromLeft ? w.Left : w.Right;
            Vector3 target = c.Desk.Clamp(c.Desk.ToUnity(edgeX + (fromLeft ? -60 : 60), (w.Top + w.Bottom) / 2));
            root.DOKill();
            root.DOMove(target, 1f).SetEase(Ease.InOutCubic);
            c.Say("this window is in my way");
            yield return new WaitForSeconds(1.1f);
            int push = fromLeft ? 1 : -1;
            for (int i = 1; i <= 3; i++)
            {
                c.Fx.Punch(0.4f);
                c.Fx.Shake(12f, 0.25f);
                for (float t = 0; t < 0.25f; t += Time.deltaTime)
                {
                    if (!c.Real.TryShove(h, (int)(push * 65 * (i - 1 + t / 0.25f)), 0)) break;
                    yield return null;
                }
                yield return new WaitForSeconds(0.35f);
            }
            c.Say(Random.value < 0.5f ? "get rekt" : "and stay there");
            for (float t = 0; t < 0.6f; t += Time.deltaTime)
            {
                c.Real.TryShove(h, push * 195, (int)(Mathf.Sin(t * 60f) * 12f));
                yield return null;
            }
            yield return new WaitForSeconds(1.2f);
        }

        /// <summary>Pops up on another monitor; when your cursor gets close it ducks away and pops up elsewhere.</summary>
        private static IEnumerator Peekaboo(EventContext c)
        {
            yield return c.Desk.Stretch();
            if (!c.Desk.Stretched) yield break;
            var root = c.Root;
            var home = c.G.HomeScale;
            Vector3 start = root.position;
            for (int round = 0; round < 4; round++)
            {
                root.DOKill();
                root.DOScale(Vector3.zero, 0.15f);
                yield return new WaitForSeconds(0.2f);
                int m = c.OtherMonitor();
                if (m < 0) break;
                root.position = c.PointOn(m, 0.15f);
                root.DOScale(home, 0.25f).SetEase(Ease.OutBack);
                c.Say(round == 0 ? "peekaboo" : Lines.Taunt.Next());
                for (float t = 0; t < 4f; t += Time.deltaTime)
                {
                    c.Fx.LookAtCursor(root, 40f);
                    if (((Vector2)root.position - Win32.CursorUnityPos()).magnitude < 300f) { c.Say("eek"); break; }
                    yield return null;
                }
            }
            root.DOKill();
            root.DOScale(Vector3.zero, 0.15f);
            yield return new WaitForSeconds(0.2f);
            root.position = start;
            root.DOScale(home, 0.25f).SetEase(Ease.OutBack);
            yield return new WaitForSeconds(0.3f);
        }

        /// <summary>One clone in the middle of every monitor, all staring at your cursor.</summary>
        private static IEnumerator CloneEveryMonitor(EventContext c)
        {
            yield return c.Desk.Stretch();
            var clones = new List<Transform>();
            foreach (int m in Tier3Events.CoveredMonitors(c))
                clones.AddRange(c.Fx.SpawnClones(1, c.Desk.MonitorCenterUnity(m)));
            foreach (var t in clones) if (t) { var s = t.localScale; t.localScale = Vector3.zero; t.DOScale(s * 1.6f, 0.4f).SetEase(Ease.OutBack); }
            c.Say("we are everywhere");
            for (float t = 0; t < 6f; t += Time.deltaTime)
            {
                foreach (var cl in clones) c.Fx.LookAtCursor(cl, 60f, 0.1f);
                c.Fx.LookAtCursor(c.Root, 60f, 0.1f);
                yield return null;
            }
            foreach (var cl in clones)
            {
                if (!cl) continue;
                c.Fx.Hearts(3, cl.position);
                Object.Destroy(cl.gameObject);
                yield return new WaitForSeconds(0.15f);
            }
        }

        /// <summary>A train of clones snakes through every monitor behind the cat.</summary>
        private static IEnumerator Conga(EventContext c)
        {
            yield return c.Desk.Stretch();
            var root = c.Root;
            Vector3 start = root.position;
            var path = new List<Vector3> { start };
            var order = new List<int>();
            for (int i = 0; i < c.Desk.Layout.Monitors.Count; i++) order.Add(i);
            order.Sort((a, b) => c.Desk.MonitorCenterUnity(a).x.CompareTo(c.Desk.MonitorCenterUnity(b).x));
            foreach (int m in order) { path.Add(c.PointOn(m, 0.25f)); path.Add(c.PointOn(m, 0.25f)); }
            for (int i = order.Count - 1; i >= 0; i--) path.Add(c.PointOn(order[i], 0.25f));
            path.Add(start);

            int n = Mathf.RoundToInt(8 + 4 * c.Intensity);
            var clones = c.Fx.SpawnClones(n, start);
            var trail = new List<Vector3>();
            const float speed = 1100f, spacing = 0.12f;
            c.Say("CONGA");
            float time = 0f;
            for (int seg = 0; seg + 1 < path.Count; seg++)
            {
                Vector3 a = path[seg], b = path[seg + 1];
                float dur = Mathf.Max(0.1f, (b - a).magnitude / speed);
                for (float t = 0; t < dur; t += Time.deltaTime)
                {
                    root.position = Vector3.Lerp(a, b, t / dur);
                    trail.Add(root.position);
                    time += Time.deltaTime;
                    float fps = trail.Count / Mathf.Max(0.01f, time);
                    for (int i = 0; i < clones.Count; i++)
                    {
                        if (!clones[i]) continue;
                        int lag = Mathf.RoundToInt((i + 1) * spacing * fps);
                        clones[i].position = trail[Mathf.Max(0, trail.Count - 1 - lag)];
                    }
                    if (Random.value < 0.03f) c.Fx.SelfTap();
                    yield return null;
                }
            }
            foreach (var cl in clones) if (cl) { c.Fx.Hearts(1, cl.position); Object.Destroy(cl.gameObject); }
            yield return new WaitForSeconds(0.3f);
        }

        /// <summary>Drops to the bottom of its monitor and bounces along the bottoms of all monitors and back.</summary>
        private static IEnumerator Gravity(EventContext c)
        {
            yield return c.Desk.Stretch();
            var root = c.Root;
            Vector3 start = root.position;
            float half = c.CatWidth * 0.4f;
            float Floor(float x) => c.Desk.MonitorRectUnity(c.MonitorAt(new Vector3(x, start.y, 0f))).yMin + half;

            c.Say("weeeee");
            root.DOKill();
            root.DOMove(new Vector3(start.x, Floor(start.x), 0f), 0.8f).SetEase(Ease.OutBounce);
            yield return new WaitForSeconds(0.9f);

            var b = c.Desk.Layout.Bounds;
            float minX = half, maxX = b.Width - half;
            float x = start.x, dir = Random.value < 0.5f ? -1f : 1f;
            for (float t = 0; t < 6f; t += Time.deltaTime)
            {
                x += dir * 900f * Time.deltaTime;
                if (x < minX || x > maxX) { dir = -dir; x = Mathf.Clamp(x, minX, maxX); c.Fx.Punch(0.3f); }
                float hop = Mathf.Abs(Mathf.Sin(t * 7f)) * 160f * (1f - t / 7f);
                root.position = new Vector3(x, Floor(x) + hop, 0f);
                c.Fx.SetTilt(root, Mathf.Sin(t * 14f) * 15f);
                yield return null;
            }
            c.Fx.SetTilt(root, 0f);
            root.DOMove(start, 0.8f).SetEase(Ease.OutBack);
            yield return new WaitForSeconds(0.9f);
        }

        /// <summary>It's raining cats. On every monitor.</summary>
        private static IEnumerator CatRain(EventContext c)
        {
            yield return c.Desk.Stretch();
            c.Say("it's raining me");
            var monitors = Tier3Events.CoveredMonitors(c);
            int total = Mathf.RoundToInt(10 * c.Intensity);
            for (int i = 0; i < total; i++)
            {
                var r = c.Desk.MonitorRectUnity(monitors[Random.Range(0, monitors.Count)]);
                float x = Random.Range(r.xMin + 60f, r.xMax - 60f);
                var drop = c.Fx.SpawnClones(1, new Vector3(x, r.yMax + 80f, 0f));
                foreach (var t in drop)
                {
                    var tt = t;
                    tt.DOMove(new Vector3(x, r.yMin + 60f, 0f), Random.Range(0.9f, 1.5f)).SetEase(Ease.InQuad).OnComplete(() =>
                    {
                        if (!tt) return;
                        c.Fx.Hearts(1, tt.position);
                        Object.Destroy(tt.gameObject);
                    });
                    tt.DOLocalRotate(new Vector3(0, 0, Random.Range(-360f, 360f)), 1.5f, RotateMode.LocalAxisAdd);
                }
                yield return new WaitForSeconds(3f / total);
            }
            yield return new WaitForSeconds(1.8f);
        }

        /// <summary>A fake error dialog whose OK button runs away from the cursor.</summary>
        private static IEnumerator ErrorPopup(EventContext c)
        {
            var parts = Lines.ErrorPopup.Next().Split('|');
            var popup = c.Fakes.ErrorPopup(parts[0], parts[1], "OK", c.Desk.RandomPoint(300));
            bool clicked = false;
            var btn = popup.Find("Button")?.GetComponent<UnityEngine.UI.Button>();
            if (btn) btn.onClick.AddListener(() => clicked = true);
            c.Fx.Punch(0.3f);
            for (float t = 0; t < 8f && !clicked; t += Time.deltaTime)
            {
                RunAway(popup, c.Desk.Clamp, 260f, 1100f);
                yield return null;
            }
            if (clicked) { c.Say("how did u click that"); c.Fx.Hearts(6, popup.position); }
            else { c.Say("couldn't catch it lol"); c.Fx.Hearts(3, popup.position); }
            yield return new WaitForSeconds(1.2f);
        }

        /// <summary>An alarming progress bar that stalls at 87%.</summary>
        private static IEnumerator ProgressBar(EventContext c)
        {
            var r = c.Desk.MonitorRectUnity(c.Desk.CurrentMonitor);
            var bar = c.Fakes.Progress(Lines.Progress.Next(), r.center);
            for (float t = 0; t < 4f; t += Time.deltaTime) { bar.Set(0.87f * t / 4f); yield return null; }
            bar.Set(0.87f);
            yield return new WaitForSeconds(2.5f);
            c.Say(Random.value < 0.5f ? "jk" : "almost done hehe");
            for (float t = 0; t < 0.6f; t += Time.deltaTime) { bar.Set(0.87f + 0.13f * t / 0.6f); yield return null; }
            bar.Set(1f);
            yield return new WaitForSeconds(0.8f);
        }

        /// <summary>Runs off its monitor, tours the other screens, comes back.</summary>
        private static IEnumerator Escape(EventContext c)
        {
            yield return c.Desk.Stretch();
            if (!c.Desk.Stretched) yield break;
            var root = c.Root;
            Vector3 home = root.position;
            c.Say(Lines.Taunt.Next());

            var targets = c.OtherMonitors();
            int stops = Random.Range(2, 5);
            for (int s = 0; s < stops; s++)
            {
                int m = targets[s % targets.Count];
                root.DOKill();
                root.DOMove(c.PointOn(m), 1.2f).SetEase(Ease.OutCubic);
                for (float t = 0; t < 1.3f; t += Time.deltaTime) { c.Fx.LookAtCursor(root, 30f); yield return null; }
                c.Fx.Punch(0.3f);
                if (Random.value < 0.6f) c.Say(Lines.Taunt.Next());
                yield return new WaitForSeconds(Random.Range(0.4f, 1.2f));
            }
            root.DOKill();
            root.DOMove(home, 1.2f).SetEase(Ease.InOutCubic);
            yield return new WaitForSeconds(1.3f);
            c.Say("miss me?");
        }

        /// <summary>Pops out of existence on one monitor and into another, a few times.</summary>
        private static IEnumerator Hopscotch(EventContext c)
        {
            var root = c.Root;
            var home = c.G.HomeScale;
            int hops = Random.Range(3, 6);
            if (c.Desk.Roaming && c.Desk.Stretched)
            {
                // Roaming: the window already covers every monitor, so the cat's resting spot hops instead,
                // and it stays wherever the last hop lands.
                for (int i = 0; i < hops; i++)
                {
                    int m = c.OtherMonitor();
                    if (m < 0) yield break;
                    root.DOKill();
                    root.DOScale(Vector3.zero, 0.15f);
                    yield return new WaitForSeconds(0.2f);
                    c.Desk.MoveFrameTo(c.PointOn(m, 0.25f));
                    root.DOScale(home, 0.25f).SetEase(Ease.OutBack);
                    c.Say(Lines.Taunt.Next());
                    yield return new WaitForSeconds(1.5f);
                }
                yield break;
            }
            for (int i = 0; i < hops; i++)
            {
                root.DOKill();
                root.DOScale(Vector3.zero, 0.15f);
                yield return new WaitForSeconds(0.2f);
                if (!c.Desk.HopTo(c.OtherMonitor())) break;
                yield return null;
                c.KeepCatOnScreen();
                root.DOScale(home, 0.25f).SetEase(Ease.OutBack);
                c.Say(Lines.Taunt.Next());
                yield return new WaitForSeconds(1.5f);
            }
            root.DOKill();
            root.DOScale(Vector3.zero, 0.15f);
            yield return new WaitForSeconds(0.2f);
            c.Desk.HopHome();
            yield return null;
            root.DOScale(home, 0.25f).SetEase(Ease.OutBack);
            yield return new WaitForSeconds(0.3f);
        }
    }
}
