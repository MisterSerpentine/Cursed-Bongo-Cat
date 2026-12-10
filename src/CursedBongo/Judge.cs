using System;
using System.Collections;
using CursedBongo.Core;
using DG.Tweening;
using UnityEngine;

namespace CursedBongo
{
    /// <summary>
    /// "It judges you". Keeps the tallies in SessionState.Judge: letters a-z and backspace are polled the same way
    /// as the hotkeys (key state only, never hooked; a press bumps a counter and is forgotten), taps come from the
    /// cat. Shows achievements as fake toasts and says rude things about the numbers, on this screen only: none of
    /// it is ever sent to the party.
    /// </summary>
    public sealed class Judge
    {
        private const int Backspace = 0x08;

        private readonly EventContext _c;
        private readonly Fakes _fakes;
        private readonly Func<bool> _busy, _blocked;
        private readonly Action _save;
        private readonly bool[] _down = new bool[27];
        private float _now, _lastTap, _nextCheck = 30f, _nextLine;
        private readonly System.Random _rng = new System.Random();

        public static Judge Instance { get; private set; }

        public Judge(EventContext c, Fakes fakes, Func<bool> busy, Func<bool> blocked, Action save)
        {
            _c = c; _fakes = fakes; _busy = busy; _blocked = blocked; _save = save;
            _nextLine = UnityEngine.Random.Range(480f, 900f);
            // During its own tricks the cat taps itself (drum solos, mimic): those aren't you.
            c.R.Cat.OnTap.AddListener(n => { if (_busy()) return; Stats.Keys += Math.Max(0, n); _lastTap = _now; });
            Instance = this;
        }

        private JudgeStats Stats => _c.Memory.Judge;

        /// <summary>Minutes since this session started.</summary>
        public float SessionMinutes => _now / 60f;

        /// <summary>Minutes since the cat was last tapped (you typed) this session.</summary>
        public float IgnoredMinutes => (_now - _lastTap) / 60f;

        public void Panicked() => Stats.Panics++;
        public void Nuked() => Stats.Nukes++;
        public void Survived() => Stats.Survived++;

        public void Tick(float dt)
        {
            _now += dt;
            if (Plugin.Chaos.Level > 0) Poll();
            if (IgnoredMinutes > Stats.LongestIdle) Stats.LongestIdle = IgnoredMinutes;
            if (_blocked() || _busy()) return;

            if (_now >= _nextCheck)
            {
                _nextCheck = _now + 30f;
                var earned = Achievements.NewlyEarned(_c.Memory);
                if (earned.Count > 0)
                {
                    var a = earned[0]; // one at a time; the next one shows on the next check
                    Achievements.Unlock(_c.Memory, a);
                    _save();
                    Plugin.Log.LogInfo($"judge: achievement {a.Id}");
                    _c.Host.StartCoroutine(Toast(a));
                    return;
                }
            }
            if (_now >= _nextLine)
            {
                _nextLine = _now + UnityEngine.Random.Range(480f, 900f) / Mathf.Max(1f, Plugin.Chaos.Intensity * 0.6f);
                string line = JudgeLines.Pick(Stats, _rng);
                if (line != null) SayLocal(line);
            }
        }

        /// <summary>Said on this screen only: the numbers are nobody else's business.</summary>
        public void SayLocal(string line)
        {
            _c.R.Say(line);
            Sfx.Speak(line);
        }

        private void Poll()
        {
            for (int i = 0; i < 27; i++)
            {
                bool down = Win32.IsVkDown(i < 26 ? 0x41 + i : Backspace);
                if (down && !_down[i])
                {
                    if (i < 26) Stats.Letters[i]++;
                    else Stats.Backspaces++;
                }
                _down[i] = down;
            }
        }

        public IEnumerator Toast(Achievement a)
        {
            BongoCat.OnDemandRenderHelper.Instance?.ResumeRenderingForDuration(8f);
            var desk = _c.Desk;
            var r = desk.MonitorRectUnity(desk.CurrentMonitor);
            var target = new Vector3(r.xMax - 16f - 180f, r.yMin + 64f + 48f, 0f);
            var off = new Vector3(420f, 0f, 0f);
            var card = _fakes.Toast("Achievement unlocked", $"<b>{a.Title}</b>\n{a.Text}", target + off);
            Sfx.Play(SoundSynth.Ding, 0.8f, 0f);
            card.DOMove(target, 0.35f).SetEase(Ease.OutCubic);
            yield return new WaitForSeconds(6f);
            if (card) card.DOMove(target + off, 0.35f).SetEase(Ease.InCubic);
            yield return new WaitForSeconds(0.5f);
            _fakes.Clear();
        }

        /// <summary>F10: any toast goes away now.</summary>
        public void StopAll() => _fakes.Clear();

        /// <summary>Dev: unlock-check now and show the next one even if it was unlocked already.</summary>
        public void DevToast(Achievement a) => _c.Host.StartCoroutine(Toast(a));
    }
}
