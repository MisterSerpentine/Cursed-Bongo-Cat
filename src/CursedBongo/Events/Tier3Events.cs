using System.Collections;
using System.Collections.Generic;
using CursedBongo.Core;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CursedBongo
{
    /// <summary>Tier 3 — Takeover: big, across all monitors.</summary>
    public static class Tier3Events
    {
        public static IReadOnlyList<CatEvent> All => new[]
        {
            CatEvent.Of("BSOD", 3, Bsod, cooldown: 600f),
            CatEvent.Of("Ransom", 3, Ransom, cooldown: 600f, remoteSafe: true),
            CatEvent.Of("Giant", 3, Giant, cooldown: 600f, needs: Needs.Stretch, remoteSafe: true),
            CatEvent.Of("NotepadLetter", 3, NotepadLetter, cooldown: 1800f, needs: Needs.RealTricks, minSessions: 2),
            CatEvent.Of("CursorPossession", 3, CursorPossession, cooldown: 480f, needs: Needs.RealTricks),
            CatEvent.Of("WindowConga", 3, WindowConga, cooldown: 600f, needs: Needs.RealTricks),
        };

        /// <summary>Writes you a letter in Notepad. Nothing is ever typed into anything.</summary>
        private static IEnumerator NotepadLetter(EventContext c)
        {
            c.Say("i wrote u something");
            yield return new WaitForSeconds(1.5f);
            if (!c.Real.OpenLetter(Lines.Letter(c.Memory))) c.Say("nvm");
            yield return new WaitForSeconds(2f);
        }

        /// <summary>Takes your cursor and draws a heart with it.</summary>
        private static IEnumerator CursorPossession(EventContext c)
        {
            c.Say("let me drive");
            yield return new WaitForSeconds(0.5f);
            var (sx, sy) = Native.Cursor();
            bool escaped = false;
            yield return c.Real.Kidnap(5f, t =>
            {
                float a = t / 5f * 6.2831853f;
                float s = Mathf.Sin(a);
                float hx = 16f * s * s * s;
                float hy = 13f * Mathf.Cos(a) - 5f * Mathf.Cos(2 * a) - 2f * Mathf.Cos(3 * a) - Mathf.Cos(4 * a);
                return (sx + (int)(hx * 9f), sy - (int)(hy * 9f) - 45);
            }, () => escaped = true);
            c.Say(escaped ? "rude" : "i drew u a heart <3");
            c.Fx.Hearts(5);
            yield return new WaitForSeconds(1f);
        }

        /// <summary>Your windows do a little dance. Then they go back exactly where they were.</summary>
        private static IEnumerator WindowConga(EventContext c)
        {
            var targets = new List<System.IntPtr>();
            var fg = c.Real.ForegroundTarget();
            if (fg != System.IntPtr.Zero) targets.Add(fg);
            targets.AddRange(c.Real.OtherTargets(3 - targets.Count, fg));
            if (targets.Count == 0) { c.Say("no windows. sad"); yield break; }
            c.Say("DANCE FOR ME");
            for (float t = 0; t < 4f; t += Time.deltaTime)
            {
                for (int i = 0; i < targets.Count; i++)
                {
                    float ph = t * 8f + i * 1.7f;
                    c.Real.TryShove(targets[i], (int)(Mathf.Sin(ph) * 40f), (int)(Mathf.Cos(ph * 1.3f) * 25f));
                }
                if (Random.value < 0.08f) c.Fx.SelfTap();
                yield return null;
            }
            c.Real.RestoreAll();
            c.Say("good job");
            yield return new WaitForSeconds(1f);
        }

        /// <summary>Grows until it spans every monitor and watches you.</summary>
        private static IEnumerator Giant(EventContext c)
        {
            yield return c.Desk.Stretch();
            var root = c.Root;
            Vector3 start = root.position;
            var b = c.Desk.Layout.Bounds;
            Vector3 centre = c.Desk.Clamp(new Vector3(b.Width / 2f, b.Height / 2f, 0f));
            float factor = Mathf.Clamp(b.Width / c.CatWidth, 2f, 40f);
            root.DOKill();
            root.DOMove(centre, 1.2f).SetEase(Ease.InOutCubic);
            root.DOScale(c.G.HomeScale * factor, 2.2f).SetEase(Ease.InOutCubic);
            c.Fx.SetBobSpeed(0.3f);
            yield return new WaitForSeconds(2.3f);
            c.Say("you work for me now");
            for (float t = 0; t < 8f; t += Time.deltaTime)
            {
                c.Fx.LookAtCursor(root, 25f, 0.05f);
                if (Random.value < 0.01f) c.Fx.SelfTap();
                yield return null;
            }
            root.DOScale(c.G.HomeScale, 1f).SetEase(Ease.InBack);
            root.DOMove(start, 1f);
            yield return new WaitForSeconds(1.1f);
        }

        /// <summary>Monitors the window covers right now: all when stretched, else the current one.</summary>
        public static List<int> CoveredMonitors(EventContext c)
        {
            var list = new List<int>();
            if (c.Desk.Stretched) for (int i = 0; i < c.Desk.Layout.Monitors.Count; i++) list.Add(i);
            else list.Add(c.Desk.CurrentMonitor);
            return list;
        }

        /// <summary>A fake blue screen on every monitor: "Your PC ran into a cat".</summary>
        private static IEnumerator Bsod(EventContext c)
        {
            yield return c.Desk.Stretch();
            var percents = new List<TMP_Text>();
            var blue = new Color(0.0f, 0.47f, 0.84f);
            foreach (int m in CoveredMonitors(c))
            {
                var r = c.Desk.MonitorRectUnity(m);
                var panel = c.Fakes.FullScreen(r, blue);
                float left = -r.width * 0.5f + r.width * 0.12f;
                Block(c, panel, ":(", 150f, left, r.height * 0.22f, 400f, 200f);
                Block(c, panel, "Your PC ran into a cat and needs to restart. We're just collecting some cat hair, and then we'll restart for you.",
                    30f, left, r.height * 0.02f, r.width * 0.6f, 120f);
                percents.Add(Block(c, panel, "0% complete", 30f, left, -r.height * 0.1f, 600f, 50f));
                var qr = c.Fakes.Panel(new Vector2(left + 70f, -r.height * 0.26f), new Vector2(140f, 140f), Color.white, panel);
                c.Fakes.Text(qr, "=^.^=", 34f, Color.black);
                Block(c, panel, "For more information about this issue and possible fixes, visit bongo.cat/stopcode\nStop code: CAT_ON_KEYBOARD",
                    17f, left + 170f, -r.height * 0.26f, r.width * 0.5f, 140f);
            }
            for (float t = 0; t < 6f; t += Time.deltaTime)
            {
                int pct = Mathf.Min(100, (int)(t / 6f * 100f));
                foreach (var p in percents) if (p) p.text = pct + "% complete";
                yield return null;
            }
            c.Fakes.Clear();
            c.Say("jk");
            c.Fx.Punch(0.5f);
            yield return new WaitForSeconds(1.5f);
        }

        private static TMP_Text Block(EventContext c, RectTransform panel, string text, float size, float left, float y, float w, float h)
        {
            var rt = c.Fakes.Panel(new Vector2(left + w * 0.5f, y), new Vector2(w, h), new Color(0, 0, 0, 0), panel);
            return c.Fakes.Text(rt, text, size, Color.white, TextAlignmentOptions.Left);
        }

        /// <summary>A ransom note for your pets. Paying makes the cat drum. Not paying makes it gloat.</summary>
        private static IEnumerator Ransom(EventContext c)
        {
            var r = c.Desk.MonitorRectUnity(c.Desk.CurrentMonitor);
            var root = c.Fakes.Panel(r.center, new Vector2(560f, 260f), new Color(0.35f, 0.02f, 0.02f, 0.97f), raycast: true);
            var title = c.Fakes.Panel(new Vector2(0f, 95f), new Vector2(540f, 50f), new Color(0, 0, 0, 0), root);
            c.Fakes.Text(title, "<b>YOUR PETS HAVE BEEN ENCRYPTED</b>", 26f, new Color(1f, 0.85f, 0.2f));
            var bodyRt = c.Fakes.Panel(new Vector2(0f, 38f), new Vector2(520f, 56f), new Color(0, 0, 0, 0), root);
            c.Fakes.Text(bodyRt, Lines.Ransom.Next(), 19f, Color.white);
            var countRt = c.Fakes.Panel(new Vector2(0f, -22f), new Vector2(200f, 50f), new Color(0, 0, 0, 0), root);
            var count = c.Fakes.Text(countRt, "10", 40f, new Color(1f, 0.85f, 0.2f));
            var btnRt = c.Fakes.Panel(new Vector2(0f, -85f), new Vector2(160f, 46f), new Color(0.95f, 0.75f, 0.1f), root, raycast: true);
            c.Fakes.Text(btnRt, "<b>PAY</b>", 22f, Color.black);
            bool paid = false;
            btnRt.gameObject.AddComponent<Button>().onClick.AddListener(() => paid = true);
            c.Fx.Shake(10f, 0.4f);

            for (float t = 10f; t > 0f && !paid; t -= Time.deltaTime)
            {
                count.text = "<b>" + Mathf.CeilToInt(t) + "</b>";
                yield return null;
            }
            c.Fakes.Clear();
            if (paid)
            {
                c.Say("pleasure doing business");
                for (int i = 0; i < 20; i++) { c.Fx.SelfTap(); c.Fx.Punch(0.2f); yield return new WaitForSeconds(0.05f); }
            }
            else
            {
                c.Say("too late. ur pets are mine now");
                c.Fx.Hearts(8);
                yield return new WaitForSeconds(1.5f);
            }
        }
    }
}
