using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

namespace CursedBongo
{
    /// <summary>Tier 1 — Twitchy: small, creepy, one screen. Starts with the v1 mutations.</summary>
    public static class Tier1Events
    {
        public static IReadOnlyList<CatEvent> All => new[]
        {
            CatEvent.Of("LongCat", 1, LongCat),
            CatEvent.Of("Pancake", 1, Pancake),
            CatEvent.Of("FatCat", 1, FatCat),
            CatEvent.Of("Tiny", 1, Tiny),
            CatEvent.Of("UpsideDown", 1, UpsideDown),
            CatEvent.Of("Rainbow", 1, Rainbow),
            CatEvent.Of("Teleport", 1, Teleport),
            CatEvent.Of("CloneBurst", 1, CloneBurst),
            CatEvent.Of("Fart", 1, Fart),
            CatEvent.Of("DrumSolo", 1, DrumSolo),
            CatEvent.Of("SpinOut", 1, SpinOut),
            CatEvent.Of("Vibrate", 1, Vibrate),
            CatEvent.Of("Flicker", 1, Flicker),
        };

        private static IEnumerator LongCat(EventContext c)
        {
            var home = c.G.HomeScale;
            c.Root.DOScale(new Vector3(home.x * 0.8f, home.y * 3.2f, home.z), 0.4f).SetEase(Ease.OutElastic);
            c.Say("looooong");
            yield return new WaitForSeconds(5f);
        }

        private static IEnumerator Pancake(EventContext c)
        {
            var home = c.G.HomeScale;
            c.Root.DOScale(new Vector3(home.x * 1.8f, home.y * 0.25f, home.z), 0.25f).SetEase(Ease.OutBounce);
            c.Say("ow my everything");
            yield return new WaitForSeconds(4f);
        }

        private static IEnumerator FatCat(EventContext c)
        {
            var home = c.G.HomeScale;
            c.Root.DOScale(new Vector3(home.x * 2.4f, home.y * 1.3f, home.z), 1.5f).SetEase(Ease.OutElastic);
            c.Say("i ate the bongos");
            yield return new WaitForSeconds(5f);
        }

        private static IEnumerator Tiny(EventContext c)
        {
            c.Root.DOScale(c.G.HomeScale * 0.25f, 0.3f);
            c.Say("smol");
            yield return new WaitForSeconds(5f);
        }

        private static IEnumerator UpsideDown(EventContext c)
        {
            c.Fx.SetTilt(c.Root, 180f);
            c.Say("australia mode");
            yield return new WaitForSeconds(6f);
        }

        private static IEnumerator Rainbow(EventContext c)
        {
            for (float t = 0; t < 7f; t += Time.deltaTime) { c.Fx.Tint(CursedFx.Rainbow(t * 1.5f)); yield return null; }
        }

        private static IEnumerator Teleport(EventContext c)
        {
            var home = c.G.HomeScale;
            c.Say("brb");
            c.Root.DOScale(Vector3.zero, 0.15f);
            yield return new WaitForSeconds(0.2f);
            c.Root.position = c.Desk.RandomPoint(150);
            c.Root.DOScale(home, 0.2f).SetEase(Ease.OutBack);
            yield return new WaitForSeconds(6f);
            c.Root.DOScale(Vector3.zero, 0.15f);
            yield return new WaitForSeconds(0.2f);
        }

        private static IEnumerator CloneBurst(EventContext c)
        {
            c.Say("mitosis");
            var clones = c.Fx.SpawnClones(Mathf.RoundToInt(3 * c.Intensity), c.Root.position);
            foreach (var t in clones) t.DOMove(c.Desk.RandomPoint(120), 1.5f).SetEase(Ease.OutCubic);
            yield return new WaitForSeconds(4f);
            foreach (var t in clones)
            {
                if (!t) continue;
                c.Fx.Hearts(2, t.position);
                c.Fx.SelfTap(t.GetComponent<BongoCat.Cat>());
                Object.Destroy(t.gameObject);
                yield return new WaitForSeconds(0.25f);
            }
        }

        private static IEnumerator Fart(EventContext c)
        {
            c.Say(Lines.Fart.Next());
            c.Fx.Shake(15f, 0.6f);
            for (int i = 0; i < 6 * c.Intensity; i++) { c.Fx.Rocket(); yield return new WaitForSeconds(0.05f); }
            yield return new WaitForSeconds(2f);
        }

        private static IEnumerator DrumSolo(EventContext c)
        {
            c.Say("DRUM SOLO");
            for (int i = 0; i < 50; i++) { c.Fx.SelfTap(); c.Fx.Punch(0.2f); yield return new WaitForSeconds(0.06f); }
        }

        private static IEnumerator SpinOut(EventContext c)
        {
            c.Fx.Spin(1.5f, 4);
            c.Say("WHEEEEE");
            yield return new WaitForSeconds(1.6f);
        }

        private static IEnumerator Vibrate(EventContext c)
        {
            c.Fx.Shake(20f, 2.5f);
            c.Say("bzzzzzzzzzzz");
            yield return new WaitForSeconds(2.6f);
        }

        private static IEnumerator Flicker(EventContext c)
        {
            c.Say("i see you");
            yield return c.Fx.Flicker(0.08f);
            yield return new WaitForSeconds(1f);
            yield return c.Fx.Flicker(0.05f);
            yield return new WaitForSeconds(1f);
        }
    }
}
