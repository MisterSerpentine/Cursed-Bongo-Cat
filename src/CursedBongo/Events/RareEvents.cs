using System.Collections;
using System.Collections.Generic;
using CursedBongo.Core;
using DG.Tweening;
using UnityEngine;

namespace CursedBongo
{
    /// <summary>Rare events (about 1 in 100 picks) and the ones that need the cat's memory.</summary>
    public static class RareEvents
    {
        public static IReadOnlyList<CatEvent> All => new[]
        {
            CatEvent.Of("TheCatLeaves", 1, TheCatLeaves, cooldown: 1800f, rare: true, remoteSafe: true),
            CatEvent.Of("WrongCat", 1, WrongCat, cooldown: 900f, rare: true, remoteSafe: true),
            CatEvent.Of("MemoryCallback", 1, MemoryCallback, cooldown: 600f, rare: true, minSessions: 3, remoteSafe: true),
        };

        /// <summary>Walks off the screen. Nothing for a minute. Comes back wearing sunglasses.</summary>
        private static IEnumerator TheCatLeaves(EventContext c)
        {
            var root = c.Root;
            Vector3 start = root.position;
            var r = c.Desk.MonitorRectUnity(c.Desk.CurrentMonitor);
            bool left = start.x - r.xMin < r.xMax - start.x;
            float off = left ? r.xMin - c.CatWidth * 2f : r.xMax + c.CatWidth * 2f;
            c.Say("brb forever");
            yield return new WaitForSeconds(1.2f);
            root.DOKill();
            root.DOMove(new Vector3(off, start.y, start.z), 2.5f).SetEase(Ease.InSine);
            yield return new WaitForSeconds(2.6f);
            root.localScale = Vector3.zero; // gone, also from neighbouring monitors
            yield return new WaitForSeconds(60f);

            root.position = new Vector3(off, start.y, start.z);
            root.localScale = c.G.HomeScale;
            root.DOMove(start, 1.5f).SetEase(Ease.OutCubic);
            var shades = Sunglasses(c);
            for (float t = 0; t < 1.6f; t += Time.deltaTime) { PlaceShades(c, shades); yield return null; }
            c.Say("anyway");
            for (float t = 0; t < 5f; t += Time.deltaTime) { PlaceShades(c, shades); yield return null; }
        }

        private static RectTransform Sunglasses(EventContext c)
        {
            float w = c.CatWidth;
            var bar = c.Fakes.Panel(c.Root.position, new Vector2(w * 0.5f, w * 0.05f), Color.black);
            c.Fakes.Panel(new Vector2(-w * 0.14f, -w * 0.03f), new Vector2(w * 0.2f, w * 0.12f), Color.black, bar);
            c.Fakes.Panel(new Vector2(w * 0.14f, -w * 0.03f), new Vector2(w * 0.2f, w * 0.12f), Color.black, bar);
            return bar;
        }

        private static void PlaceShades(EventContext c, RectTransform shades)
        {
            if (shades) shades.position = c.Root.position + new Vector3(0f, c.CatWidth * 0.2f, 0f);
        }

        /// <summary>Photo-negative cat. It doesn't recognise itself either.</summary>
        private static IEnumerator WrongCat(EventContext c)
        {
            c.G.TintInverted();
            c.Fx.Shake(6f, 0.3f);
            yield return new WaitForSeconds(2f);
            c.Say("who are you");
            yield return new WaitForSeconds(3f);
            c.Say("who am I");
            yield return new WaitForSeconds(3f);
        }

        /// <summary>The cat brings up your shared history.</summary>
        private static IEnumerator MemoryCallback(EventContext c)
        {
            c.Fx.LookAtCursor(c.Root, 30f, 1f);
            c.Say(Lines.Memory(c.Memory));
            yield return new WaitForSeconds(3f);
        }
    }
}
