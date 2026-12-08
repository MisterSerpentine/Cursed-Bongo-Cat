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
        };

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
