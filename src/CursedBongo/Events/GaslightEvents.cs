using System;
using System.Collections;
using System.Collections.Generic;
using CursedBongo.Core;
using DG.Tweening;
using UnityEngine;
using Random = UnityEngine.Random;

namespace CursedBongo
{
    /// <summary>Wave 3's events. The ambient effects (drift, the twin, the ghost) live in AmbientLayer.</summary>
    public static class GaslightEvents
    {
        public static IReadOnlyList<CatEvent> All => new[]
        {
            // Draws over the taskbar, so it stays local: never triggered by friends.
            CatEvent.Of("WrongClock", 2, WrongClock, cooldown: 600f, needs: Needs.Stretch),
            CatEvent.Of("FakeDeath", 2, FakeDeath, cooldown: 900f, remoteSafe: true),
        };

        /// <summary>For ~20 s every taskbar clock shows the wrong thing.</summary>
        private static IEnumerator WrongClock(EventContext c)
        {
            var clocks = TaskbarClocks.Find();
            if (clocks.Count == 0) { Plugin.Log.LogInfo("clock: no taskbar clock found, skipping"); yield break; }
            yield return c.Desk.Stretch();
            if (!c.Desk.Stretched) yield break;

            var texts = new List<TMPro.TMP_Text>();
            foreach (var r in clocks)
            {
                var center = c.Desk.ToUnity((r.Left + r.Right) / 2, (r.Top + r.Bottom) / 2);
                var panel = c.Fakes.Panel(center, new Vector2(r.Width, r.Height), new Color(0.11f, 0.11f, 0.13f, 1f));
                texts.Add(c.Fakes.Text(panel, "", Mathf.Clamp(r.Height * 0.3f, 11f, 15f), Color.white));
            }
            int mode = Random.Range(0, 4);
            var start = DateTime.Now;
            c.Say(mode == 1 ? "it's cat o'clock" : "what time is it");
            int lastStep = -1;
            for (float t = 0; t < 20f; t += Time.deltaTime)
            {
                string s;
                switch (mode)
                {
                    case 0: s = "13:61\n32/13/" + start.Year; break;
                    case 1: s = "CAT\nO'CLOCK"; break;
                    case 2:
                        int step = (int)(t * 4f); // backwards, four seconds a second
                        var shown = start.AddSeconds(-step);
                        s = shown.ToString("HH:mm:ss") + "\n" + shown.ToString("dd/MM/yyyy");
                        if (step != lastStep && step % 4 == 0) Sfx.Play(SoundSynth.Tick, 0.6f, 0f);
                        lastStep = step;
                        break;
                    default: s = "99:99\n??/??/????"; break;
                }
                foreach (var tx in texts) if (tx) tx.text = s;
                yield return null;
            }
            c.Say("anyway");
            yield return new WaitForSeconds(0.5f);
        }

        /// <summary>Goes limp and falls over to a flatline; a tombstone; then comes back as a ghost for a few minutes.</summary>
        private static IEnumerator FakeDeath(EventContext c)
        {
            var root = c.Root;
            c.Say(Random.value < 0.5f ? "ow my heart" : "i don't feel so good");
            yield return new WaitForSeconds(0.8f);
            TapFreezePatch.Frozen = c.R.Cat;
            c.OnCleanUp.Add(() => TapFreezePatch.Frozen = null);
            c.OnCleanUp.Add(() => c.Fx.SetBobSpeed(1f));
            Sfx.Play(SoundSynth.Flatline, 1f, 0f);
            c.Fx.SetBobSpeed(0f);
            root.DOKill();
            root.DOLocalRotate(new Vector3(0f, 0f, Random.value < 0.5f ? -90f : 90f), 0.5f).SetEase(Ease.OutBounce);
            root.DOMove(root.position + new Vector3(0f, -c.CatWidth * 0.2f, 0f), 0.5f).SetEase(Ease.InQuad);
            c.Fx.Tint(new Color(0.6f, 0.6f, 0.65f));
            yield return new WaitForSeconds(1.5f);

            c.Clickable();
            var r = c.Desk.MonitorRectUnity(c.Desk.CurrentMonitor);
            var at = root.position + new Vector3(c.CatWidth * 0.9f, 0f, 0f);
            at.x = Mathf.Clamp(at.x, r.xMin + 70f, r.xMax - 70f);
            at.y = Mathf.Clamp(at.y, r.yMin + 90f, r.yMax - 90f);
            var stone = c.Fakes.Panel(at, new Vector2(120f, 150f), new Color(0.55f, 0.55f, 0.58f), raycast: true);
            c.Fakes.Panel(new Vector2(0f, -80f), new Vector2(170f, 14f), new Color(0.33f, 0.24f, 0.16f), stone);
            c.Fakes.Text(stone, "<b>R.I.P.</b>\nhere lies\ncat", 18f, new Color(0.15f, 0.15f, 0.15f));
            bool early = false;
            Fakes.OnClick(stone, () => early = true);
            float lie = Random.Range(20f, 28f); // the tombstone is a fake: gone within 30 s
            for (float t = 0; t < lie && !early; t += Time.deltaTime) yield return null;

            c.Fakes.Clear();
            TapFreezePatch.Frozen = null;
            c.Fx.SetBobSpeed(1f);
            c.G.Restore(c.R);
            Sfx.Play(SoundSynth.Riser, 0.8f, 0f);
            c.Ambient?.Start("Ghost");
            c.Say(early ? "u woke me up" : "i'm back. kind of");
            yield return new WaitForSeconds(1f);
        }
    }
}
