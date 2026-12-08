using System.Collections;
using System.Collections.Generic;
using CursedBongo.Core;
using DG.Tweening;
using UnityEngine;

namespace CursedBongo
{
    /// <summary>Tier 2 — Bold: the cat leaves its monitor.</summary>
    public static class Tier2Events
    {
        public static IReadOnlyList<CatEvent> All => new[]
        {
            CatEvent.Of("Escape", 2, Escape, cooldown: 180f, needs: Needs.Stretch | Needs.MultiMonitor),
            CatEvent.Of("Hopscotch", 2, Hopscotch, cooldown: 180f, needs: Needs.MultiMonitor),
            CatEvent.Of("ErrorPopup", 2, ErrorPopup, cooldown: 150f),
            CatEvent.Of("ProgressBar", 2, ProgressBar, cooldown: 150f),
        };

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
                Vector2 cursor = Win32.CursorUnityPos();
                Vector2 away = (Vector2)popup.position - cursor;
                if (away.magnitude < 260f)
                {
                    Vector2 dir = away.magnitude < 1f ? Vector2.right : away / away.magnitude;
                    popup.position = c.Desk.Clamp(popup.position + (Vector3)(dir * 1100f * Time.deltaTime));
                }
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
            for (int i = 0; i < hops; i++)
            {
                root.DOKill();
                root.DOScale(Vector3.zero, 0.15f);
                yield return new WaitForSeconds(0.2f);
                if (!c.Desk.HopTo(c.OtherMonitor())) break;
                yield return null;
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
