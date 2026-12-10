using System.Collections;
using System.Collections.Generic;
using CursedBongo.Core;
using UnityEngine;

namespace CursedBongo
{
    /// <summary>Wave 5: the performance review, the diary, and the cat starting a party game by itself.</summary>
    public static class MetaEvents
    {
        public static IReadOnlyList<CatEvent> All => new[]
        {
            // Shows your own tallies: local only.
            CatEvent.Of("PerformanceReview", 2, PerformanceReview, cooldown: 3600f,
                ready: () => Judge.Instance != null && Judge.Instance.SessionMinutes >= 60f),
            CatEvent.Of("Diary", 2, Diary, cooldown: 1800f, needs: Needs.RealTricks,
                ready: () => Judge.Instance != null && Judge.Instance.IgnoredMinutes >= 20f),
            CatEvent.Of("PartyGame", 2, PartyGame, cooldown: PartyStarter.LobbyGapSeconds,
                ready: () => PartyPlay.Instance != null && PartyPlay.Instance.MayStartAuto()),
        };

        /// <summary>A report card about you. Grade never above B-.</summary>
        private static IEnumerator PerformanceReview(EventContext c)
        {
            c.Clickable();
            var r = c.Desk.MonitorRectUnity(c.Desk.CurrentMonitor);
            var win = c.Fakes.Window("Performance Review - CONFIDENTIAL", new Vector2(480f, 420f), r.center, new Color(1f, 0.99f, 0.93f), out var body);
            bool closed = false;
            Fakes.OnClick((RectTransform)win.Find("TitleBar/Close"), () => closed = true);
            var box = c.Fakes.Panel(Vector2.zero, new Vector2(460f, 380f), new Color(0, 0, 0, 0), body);
            c.Fakes.Text(box, "<b>Employee: Human</b>\nReviewer: Cat\n\n" + JudgeLines.Report(c.Memory.Judge), 19f,
                new Color(0.12f, 0.12f, 0.15f), TMPro.TextAlignmentOptions.TopLeft);
            Sfx.Play(SoundSynth.Ding, 0.8f, 0f);
            Judge.Instance?.SayLocal("we need to talk about ur performance");
            for (float t = 0; t < 20f && !closed; t += Time.deltaTime) yield return null;
            if (closed) { Judge.Instance?.SayLocal("running from feedback. noted."); yield return new WaitForSeconds(0.8f); }
        }

        /// <summary>You ignored it for 20 minutes: it writes about it in its diary, and opens it for you.</summary>
        private static IEnumerator Diary(EventContext c)
        {
            int minutes = Mathf.FloorToInt(Judge.Instance != null ? Judge.Instance.IgnoredMinutes : 20f);
            c.Say("dear diary...");
            yield return new WaitForSeconds(1.5f);
            if (!c.Real.OpenDiary(Lines.Diary(c.Memory, minutes))) c.Say("nvm. u wouldn't read it anyway");
            yield return new WaitForSeconds(2f);
        }

        /// <summary>Starts a hot potato, hivemind or cat fight with the other modded cats in the lobby.</summary>
        private static IEnumerator PartyGame(EventContext c)
        {
            var party = PartyPlay.Instance;
            if (party == null) yield break;
            switch (Random.Range(0, 3))
            {
                case 0: party.StartPotato(); c.Say("catch!"); break;
                case 1: party.StartFight(); break;
                default:
                    var hive = party.StartHive(autonomous: true);
                    if (hive != null) yield return hive.Run(c); // this cat joins in, inside this same event
                    break;
            }
            yield return new WaitForSeconds(1f);
        }
    }
}
