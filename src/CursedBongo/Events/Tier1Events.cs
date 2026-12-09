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
            CatEvent.Of("LongCat", 1, LongCat, remoteSafe: true),
            CatEvent.Of("Pancake", 1, Pancake, remoteSafe: true),
            CatEvent.Of("FatCat", 1, FatCat, remoteSafe: true),
            CatEvent.Of("Tiny", 1, Tiny, remoteSafe: true),
            CatEvent.Of("UpsideDown", 1, UpsideDown, remoteSafe: true),
            CatEvent.Of("Rainbow", 1, Rainbow, remoteSafe: true),
            CatEvent.Of("Teleport", 1, Teleport, remoteSafe: true),
            CatEvent.Of("CloneBurst", 1, CloneBurst, remoteSafe: true),
            CatEvent.Of("Fart", 1, Fart, remoteSafe: true),
            CatEvent.Of("DrumSolo", 1, DrumSolo, remoteSafe: true),
            CatEvent.Of("SpinOut", 1, SpinOut, remoteSafe: true),
            CatEvent.Of("Vibrate", 1, Vibrate, remoteSafe: true),
            CatEvent.Of("Flicker", 1, Flicker, remoteSafe: true),
            CatEvent.Of("Stare", 1, Stare, cooldown: 120f, remoteSafe: true),
            CatEvent.Of("Mimic", 1, Mimic, cooldown: 120f, remoteSafe: true),
            CatEvent.Of("FakeCursor", 1, FakeCursor, cooldown: 120f, remoteSafe: true),
            CatEvent.Of("Peek", 1, Peek, cooldown: 90f, remoteSafe: true),
            CatEvent.Of("Whisper", 1, Whisper, cooldown: 90f, remoteSafe: true),
            CatEvent.Of("Toasts", 1, Toasts, cooldown: 120f, remoteSafe: true),
            CatEvent.Of("NotResponding", 1, NotResponding, cooldown: 180f, remoteSafe: true),
        };

        /// <summary>One to three fake Windows notifications slide in bottom-right of the cat's monitor.</summary>
        private static IEnumerator Toasts(EventContext c)
        {
            c.Clickable();
            var r = c.Desk.MonitorRectUnity(c.Desk.CurrentMonitor);
            int n = Random.Range(1, 2 + Mathf.Min(2, (int)c.Intensity));
            var cards = new List<RectTransform>();
            var off = new Vector3(420f, 0f, 0f);
            for (int i = 0; i < n; i++)
            {
                var parts = Lines.Toasts.Next().Split('|');
                // Centre of a 360x96 card, 16 px from the right, stacked up from above a ~48 px taskbar.
                var target = new Vector3(r.xMax - 16f - 180f, r.yMin + 64f + 48f + i * 108f, 0f);
                var card = c.Fakes.Toast(parts[0], parts[1], target + off);
                var cc = card;
                Fakes.OnClick(card, () => { if (cc) { cc.DOKill(); cc.DOMove(target + off, 0.25f).SetEase(Ease.InCubic); } });
                card.DOMove(target, 0.35f).SetEase(Ease.OutCubic);
                Sfx.Play(Core.SoundSynth.Ding, 0.7f, 0f);
                cards.Add(card);
                yield return new WaitForSeconds(0.8f);
            }
            yield return new WaitForSeconds(5f);
            foreach (var card in cards)
                if (card) { card.DOKill(); card.DOMove(new Vector3(card.position.x + 420f, card.position.y, 0f), 0.35f).SetEase(Ease.InCubic); }
            yield return new WaitForSeconds(0.5f);
        }

        /// <summary>The cat greys out under a "(Not Responding)" caption and ignores taps, then snaps back drumming.</summary>
        private static IEnumerator NotResponding(EventContext c)
        {
            c.Clickable();
            var at = c.Root.position;
            float w = c.CatWidth;
            c.Fx.Tint(new Color(0.78f, 0.78f, 0.78f));
            c.Fakes.Panel(at, new Vector2(w * 1.1f, w), new Color(1f, 1f, 1f, 0.35f));
            var caption = c.Fakes.Panel(at + new Vector3(0f, w * 0.65f, 0f), new Vector2(330f, 34f), new Color(1f, 1f, 1f, 0.95f), raycast: true);
            c.Fakes.Text(caption, "Bongo Cat (Not Responding)", 16f, new Color(0.1f, 0.1f, 0.1f));
            var spin = c.Fakes.Spinner(null, at + new Vector3(w * 0.6f, 0f, 0f), 18f, new Color(0.2f, 0.45f, 0.9f));
            bool clicked = false;
            Fakes.OnClick(caption, () => clicked = true);
            TapFreezePatch.Frozen = c.R.Cat;
            c.OnCleanUp.Add(() => TapFreezePatch.Frozen = null);
            float hang = Random.Range(6f, 10f);
            for (float t = 0; t < hang && !clicked; t += Time.deltaTime)
            {
                if (spin) spin.localRotation = Quaternion.Euler(0f, 0f, -300f * t);
                yield return null;
            }
            TapFreezePatch.Frozen = null;
            c.Fakes.Clear();
            c.G.Restore(c.R);
            Sfx.Play(Core.SoundSynth.Boom, 1f, 0f);
            c.Fx.Shake(0.4f, 1.2f);
            c.Say(Lines.NotResponding.Next());
            for (float t = 0; t < 1.2f; t += 0.04f) { c.Fx.SelfTap(); yield return new WaitForSeconds(0.04f); }
            yield return new WaitForSeconds(0.6f);
        }

        /// <summary>Dead silent, follows your cursor with its whole body for 10 seconds.</summary>
        private static IEnumerator Stare(EventContext c)
        {
            for (float t = 0; t < 10f; t += Time.deltaTime) { c.Fx.LookAtCursor(c.Root, 70f, 0.08f); yield return null; }
            c.Say("...");
            yield return new WaitForSeconds(1.5f);
        }

        /// <summary>Replays your recent typing rhythm back at you, two seconds late.</summary>
        private static IEnumerator Mimic(EventContext c)
        {
            if (c.RecentTaps.Count < 5)
            {
                c.Say("type something. i dare u");
                yield return new WaitForSeconds(5f);
            }
            var taps = new List<float>(c.RecentTaps);
            if (taps.Count > 20) taps = taps.GetRange(taps.Count - 20, 20);
            if (taps.Count < 3) for (int i = 0; i < 12; i++) taps.Add(i * Random.Range(0.08f, 0.3f)); // nothing to copy: freestyle
            c.Say("u type like this:");
            yield return new WaitForSeconds(2f);
            for (int i = 0; i < taps.Count; i++)
            {
                c.Fx.SelfTap();
                c.Fx.Punch(0.15f);
                if (i + 1 < taps.Count) yield return new WaitForSeconds(Mathf.Clamp(taps[i + 1] - taps[i], 0.03f, 0.5f));
            }
            yield return new WaitForSeconds(0.5f);
            c.Say("pathetic");
            yield return new WaitForSeconds(1f);
        }

        /// <summary>A second cursor shadows yours, badly, then wanders off on its own.</summary>
        private static IEnumerator FakeCursor(EventContext c)
        {
            var cur = c.Fakes.FakeCursor();
            Vector3 offset = new Vector3(Random.Range(40f, 90f), Random.Range(-60f, -20f), 0f);
            cur.position = (Vector3)Win32.CursorUnityPos() + offset;
            for (float t = 0; t < 7f; t += Time.deltaTime)
            {
                Vector3 target = (Vector3)Win32.CursorUnityPos() + offset;
                cur.position = Vector3.Lerp(cur.position, target, 4f * Time.deltaTime);
                yield return null;
            }
            c.Say("which one is real?");
            Vector3 away = c.Desk.RandomPoint(80);
            for (float t = 0; t < 3f; t += Time.deltaTime) { cur.position = Vector3.Lerp(cur.position, away, 2f * Time.deltaTime); yield return null; }
        }

        /// <summary>Slides off the nearest edge of its monitor and peeks back in, twice.</summary>
        private static IEnumerator Peek(EventContext c)
        {
            var root = c.Root;
            Vector3 start = root.position;
            var r = c.Desk.MonitorRectUnity(c.Desk.CurrentMonitor);
            bool left = start.x - r.xMin < r.xMax - start.x;
            float w = root is RectTransform rt ? rt.rect.width * root.lossyScale.x : 200f;
            if (w < 50f) w = 200f;
            float hidden = left ? r.xMin - w * 0.6f : r.xMax + w * 0.6f;
            float peek = left ? r.xMin + w * 0.05f : r.xMax - w * 0.05f;

            root.DOMove(new Vector3(hidden, start.y, start.z), 0.5f).SetEase(Ease.InBack);
            yield return new WaitForSeconds(1.5f);
            for (int i = 0; i < 2; i++)
            {
                root.DOMove(new Vector3(peek, start.y, start.z), 0.4f).SetEase(Ease.OutQuad);
                c.Fx.SetTilt(root, left ? -25f : 25f);
                if (i == 1) c.Say("hi");
                yield return new WaitForSeconds(1.2f);
                root.DOMove(new Vector3(hidden, start.y, start.z), 0.25f).SetEase(Ease.InQuad);
                yield return new WaitForSeconds(1.5f);
            }
            c.Fx.SetTilt(root, 0f);
            root.DOMove(start, 0.6f).SetEase(Ease.OutBack);
            yield return new WaitForSeconds(0.7f);
        }

        /// <summary>Three tiny-text whispers in a row.</summary>
        private static IEnumerator Whisper(EventContext c)
        {
            var speech = c.R.Speech ? c.R.Speech.transform : null;
            if (speech)
            {
                var scale = speech.localScale;
                speech.localScale = scale * 0.6f;
                c.OnCleanUp.Add(() => { if (speech) speech.localScale = scale; });
            }
            for (int i = 0; i < 3; i++)
            {
                c.Say(Lines.Whisper.Next());
                yield return new WaitForSeconds(2.2f);
            }
        }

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
