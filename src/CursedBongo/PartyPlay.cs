using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using BongoCat.Multiplayer;
using CursedBongo.Core;
using DG.Tweening;
using Heathen.SteamworksIntegration;
using UnityEngine;
using Image = UnityEngine.UI.Image;
using Random = UnityEngine.Random;

namespace CursedBongo
{
    /// <summary>
    /// Hot potato, hivemind and cat fight between modded cats in a lobby. Only cats whose owners have both
    /// FriendEffects and FriendTriggers on take part. Every client animates only the cats on its own screen; nothing
    /// here touches the mouse, windows or files. Messages are checked like triggers (see PartyGames for the formats).
    /// </summary>
    public sealed class PartyPlay
    {
        private readonly GameRefs _r;
        private readonly CatStateGuard _g;
        private readonly CursedFx _fx;
        private readonly Fakes _fakes;
        private readonly MonoBehaviour _host;
        private readonly ModLink _link;
        private readonly Func<bool> _busy, _blocked;
        private readonly Func<string, bool> _runHive;
        private readonly Func<int, IReadOnlyList<CatEvent>> _hiveChoices;

        private readonly CueLimiter _messages = new CueLimiter(20, 10f);
        private readonly CueLimiter _newGames = new CueLimiter(1, 60f);
        private readonly PotatoTracker _pot = new PotatoTracker();
        private float _now, _lastGameSeen = -PartyStarter.LobbyGapSeconds, _passAt, _nextTick;
        private RectTransform _aura;
        private Coroutine _fight;
        private readonly List<(Transform t, Vector3 pos, Vector3 scale, Quaternion rot)> _fightCats = new List<(Transform, Vector3, Vector3, Quaternion)>();

        public static PartyPlay Instance { get; private set; }

        /// <summary>A cat fight is animating on this screen (the cat's own tricks wait).</summary>
        public bool Fighting => _fight != null;

        /// <summary>For the dev menu: what the last party game did.</summary>
        public string Status { get; private set; } = "idle";

        /// <param name="runHive">Runs a hivemind event on this cat if the trigger gate allows it; true if it ran.</param>
        /// <param name="hiveChoices">The remote-safe events up to a tier that this PC can run.</param>
        public PartyPlay(GameRefs r, CatStateGuard g, CursedFx fx, Fakes fakes, MonoBehaviour host, ModLink link,
            Func<bool> busy, Func<bool> blocked, Func<string, bool> runHive, Func<int, IReadOnlyList<CatEvent>> hiveChoices)
        {
            _r = r; _g = g; _fx = fx; _fakes = fakes; _host = host; _link = link;
            _busy = busy; _blocked = blocked; _runHive = runHive; _hiveChoices = hiveChoices;
            Instance = this;
        }

        // ---------------- who's playing ----------------

        private static bool TryLobby(out LobbyData lobby)
        {
            try { lobby = LobbyData.Current; return lobby.IsValid; }
            catch { lobby = default; return false; }
        }

        private static bool MeEligible => Plugin.FriendEffects.Value && Plugin.FriendTriggers.Value && PartyShare.Allowed(quiet: true);

        private static ulong Me => TryLobby(out var l) ? l.Me.user.id.m_SteamID : 0;

        /// <summary>SteamIDs of the cats that may play: modded, both friend switches on (this player included).</summary>
        public static List<ulong> Eligible()
        {
            var list = new List<ulong>();
            if (!TryLobby(out var lobby)) return list;
            try
            {
                ulong me = lobby.Me.user.id.m_SteamID;
                foreach (var m in lobby.Members)
                {
                    ulong id = m.user.id.m_SteamID;
                    bool ok = id == me ? MeEligible
                        : m[PartyProtocol.MemberKey] == PartyProtocol.MemberValue && m[PartyProtocol.TriggersMemberKey] == "1";
                    if (ok) list.Add(id);
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning($"party: couldn't list members: {e.Message}"); }
            return list;
        }

        /// <summary>The cat of this player on this screen (null when hidden or gone).</summary>
        private Transform CatOf(ulong id)
        {
            if (id == Me) return _r.CatRoot;
            if (!TryLobby(out var lobby)) return null;
            try
            {
                foreach (var m in lobby.Members)
                    if (m.user.id.m_SteamID == id)
                        return MultiplayerLobbyReferences.GameplayInstances.TryGetValue(m.user, out var inst) && inst && !inst.IsHidden && inst.cat
                            ? inst.cat.transform : null;
            }
            catch { }
            return null;
        }

        private static string NameOf(ulong id)
        {
            if (!TryLobby(out var lobby)) return "someone";
            try { foreach (var m in lobby.Members) if (m.user.id.m_SteamID == id) return m.user.Name; } catch { }
            return "someone";
        }

        /// <summary>The cat may start a game on its own: 2+ cats can play and none was seen in the last 10 minutes.</summary>
        public bool MayStartAuto() => MeEligible && !_pot.Active && _fight == null && PartyStarter.MayStart(Eligible().Count, _now, _lastGameSeen);

        // ---------------- starting (this cat's idea, or the dev menu) ----------------

        private bool CanStart(out List<ulong> cats)
        {
            cats = Eligible();
            if (!MeEligible) { Status = "your FriendEffects/FriendTriggers are off, or sharing isn't allowed here"; return false; }
            if (cats.Count < 2) { Status = "needs 2+ modded cats with triggers on"; return false; }
            return true;
        }

        public bool StartPotato()
        {
            if (!CanStart(out var cats)) return false;
            uint round = (uint)Random.Range(1, int.MaxValue);
            ulong holder = cats[Random.Range(0, cats.Count)];
            int ms = Random.Range(20000, 40001);
            if (!_link.SendRaw(PartyGames.EncodePotato(round, holder, 0, ms))) { Status = "couldn't send"; return false; }
            _lastGameSeen = _now;
            TakePass(round, holder, 0, ms);
            Status = "hot potato started";
            return true;
        }

        /// <summary>Starts a hivemind and posts the shared line to the party. Returns the event for this cat to run.</summary>
        public CatEvent StartHive(bool autonomous)
        {
            if (!CanStart(out _)) return null;
            var choices = _hiveChoices(autonomous ? 2 : 3); // the cat's own picks stay lighter than a hand-sent one
            if (choices.Count == 0) { Status = "no event to share"; return null; }
            var ev = choices[Random.Range(0, choices.Count)];
            uint seed = (uint)Random.Range(1, int.MaxValue);
            if (!_link.SendRaw(PartyGames.EncodeHive(ev.Spec.Name, seed))) { Status = "couldn't send"; return null; }
            _lastGameSeen = _now;
            PartyShare.Say(_r, Lines.Hive[PartyGames.Pick(seed, Lines.Hive.Length)]); // only the starter posts it
            Status = "hivemind: " + ev.Spec.Name;
            return ev;
        }

        public bool StartFight()
        {
            if (!CanStart(out var cats)) return false;
            int i = Random.Range(0, cats.Count), j = Random.Range(0, cats.Count - 1);
            if (j >= i) j++;
            uint seed = (uint)Random.Range(1, int.MaxValue);
            if (!_link.SendRaw(PartyGames.EncodeFight(cats[i], cats[j], seed))) { Status = "couldn't send"; return false; }
            _lastGameSeen = _now;
            Fight(cats[i], cats[j], seed, initiator: true);
            return true;
        }

        // ---------------- receiving ----------------

        /// <summary>A party-game message from a modded lobby member (already checked by ModLink).</summary>
        public void Receive(string message, ulong sender)
        {
            if (!Plugin.FriendEffects.Value || !Plugin.FriendTriggers.Value) return;
            if (!_messages.Allow(sender, _now)) return;
            var cats = Eligible();
            if (!cats.Contains(sender)) return;

            if (PartyGames.TryDecodePotato(message, out uint round, out ulong holder, out int hop, out int ms))
            {
                if (!cats.Contains(holder)) return;
                bool fresh = !_pot.Active || round != _pot.Round;
                if (fresh && !_newGames.Allow(sender, _now)) return;
                if (fresh) _lastGameSeen = _now;
                TakePass(round, holder, hop, ms);
            }
            else if (PartyGames.TryDecodeHive(message, out string name, out uint seed))
            {
                if (!_newGames.Allow(sender, _now)) return;
                _lastGameSeen = _now;
                if (_blocked()) return;
                if (_runHive(name))
                {
                    string line = Lines.Hive[PartyGames.Pick(seed, Lines.Hive.Length)];
                    _r.Say(line); // shown here only; the starter already posted it to the party
                    Sfx.Speak(line);
                }
                Status = "hivemind received: " + name;
            }
            else if (PartyGames.TryDecodeFight(message, out ulong a, out ulong b, out uint fseed))
            {
                if (!cats.Contains(a) || !cats.Contains(b) || !_newGames.Allow(sender, _now)) return;
                _lastGameSeen = _now;
                if (_blocked()) return;
                Fight(a, b, fseed, initiator: false);
            }
        }

        // ---------------- hot potato ----------------

        private void TakePass(uint round, ulong holder, int hop, int ms)
        {
            if (!_pot.Accept(round, holder, hop, ms, _now)) return;
            if (holder == Me) _passAt = _now + Random.Range(3f, 6f);
            Sfx.Play(SoundSynth.Whoosh, 0.4f, 0f);
            BongoCat.OnDemandRenderHelper.Instance?.ResumeRenderingForDuration(Mathf.Max(1f, _pot.Deadline - _now) + 2f);
            Status = $"hot potato: {NameOf(holder)} has it";
        }

        public void Tick(float dt)
        {
            _now += dt;
            if (!_pot.Active) { HideAura(); return; }
            ulong me = Me;
            if (_blocked() || !Eligible().Contains(_pot.Holder) || _pot.Stale(_now)) { EndPotato(); return; } // F10, holder left, or went quiet
            if (_pot.Exploded(_now)) { Boom(_pot.Holder == me, CatOf(_pot.Holder)); EndPotato(); return; }

            if (_pot.Holder == me && _now >= _passAt)
            {
                var others = Eligible().Where(id => id != me).ToList();
                if (others.Count > 0)
                {
                    var next = others[Random.Range(0, others.Count)];
                    int hop = _pot.Hop + 1, ms = Mathf.RoundToInt((_pot.Deadline - _now) * 1000f);
                    if (_link.SendRaw(PartyGames.EncodePotato(_pot.Round, next, hop, ms))) TakePass(_pot.Round, next, hop, ms);
                    else _passAt = _now + 1f;
                }
                else _passAt = _now + 1f;
            }

            if (_now >= _nextTick)
            {
                Sfx.Play(SoundSynth.Tick, 0.5f, 0f);
                _nextTick = _now + Mathf.Clamp((_pot.Deadline - _now) / 8f, 0.15f, 1f);
            }
            ShowAura(CatOf(_pot.Holder));
        }

        private void ShowAura(Transform cat)
        {
            if (!cat) { HideAura(); return; }
            if (!_aura)
            {
                _aura = _fakes.Panel(cat.position, new Vector2(260f, 260f), new Color(0.9f, 0.1f, 0.25f, 0.3f));
                _aura.GetComponent<Image>().sprite = AmbientLayer.Circle();
            }
            _aura.gameObject.SetActive(true);
            _aura.position = cat.position;
            float s = 1f + 0.12f * Mathf.Sin(_now * 10f);
            _aura.localScale = new Vector3(s, s, 1f);
        }

        private void HideAura() { if (_aura) _aura.gameObject.SetActive(false); }

        private void EndPotato()
        {
            _pot.End();
            HideAura();
            Status = "idle";
        }

        /// <summary>KABOOM: on this cat for real (plus a haunt line), or just on the friend's cat on this screen.</summary>
        private void Boom(bool mine, Transform cat)
        {
            BongoCat.OnDemandRenderHelper.Instance?.ResumeRenderingForDuration(3f);
            Sfx.Play(SoundSynth.Boom, mine ? 1f : 0.6f, 0f);
            if (mine)
            {
                if (!_busy()) { _fx.Punch(1.5f); _fx.Shake(30f, 1f); for (int i = 0; i < 6; i++) _fx.Rocket(); }
                _r.Say(Lines.Haunted.Next());
                Sfx.Play(SoundSynth.Boo, 0.8f, 0f);
            }
            else if (cat)
            {
                cat.DOComplete();
                cat.DOPunchScale(new Vector3(1.5f, 1.5f, 0f), 0.35f, 8, 0.5f);
                cat.DOShakePosition(1f, new Vector3(30f, 30f, 0f), 30, 90f, false, true);
            }
        }

        // ---------------- cat fight ----------------

        private void Fight(ulong a, ulong b, uint seed, bool initiator)
        {
            StopFight();
            _fight = _host.StartCoroutine(FightRoutine(a, b, seed, initiator));
        }

        private IEnumerator FightRoutine(ulong a, ulong b, uint seed, bool initiator)
        {
            ulong me = Me, winner = PartyGames.FightWinner(a, b, seed);
            Status = $"cat fight: {NameOf(a)} vs {NameOf(b)}";
            BongoCat.OnDemandRenderHelper.Instance?.ResumeRenderingForDuration(10f);
            var ta = CatOf(a); var tb = CatOf(b);
            if (a == me && _busy()) ta = null; // this cat is in the middle of its own trick: it sits this one out
            if (b == me && _busy()) tb = null;
            _fightCats.Clear();
            foreach (var t in new[] { ta, tb }) if (t) { t.DOKill(); _fightCats.Add((t, t.position, t.localScale, t.localRotation)); }

            Vector3 mid = ta && tb ? (ta.position + tb.position) / 2f : ta ? ta.position : tb ? tb.position : Vector3.zero;
            bool show = ta || tb;
            if (show)
            {
                if (ta) ta.DOMove(mid + new Vector3(-30f, 0f, 0f), 0.4f).SetEase(Ease.InQuad);
                if (tb) tb.DOMove(mid + new Vector3(30f, 0f, 0f), 0.4f).SetEase(Ease.InQuad);
                yield return new WaitForSeconds(0.4f);

                var puffs = new List<RectTransform>();
                for (int i = 0; i < 7; i++)
                {
                    var p = _fakes.Panel(mid, Vector2.one * Random.Range(110f, 180f), new Color(0.75f, 0.72f, 0.68f, 0.92f));
                    p.GetComponent<Image>().sprite = AmbientLayer.Circle();
                    puffs.Add(p);
                }
                string[] bits = { "POW!", "BONK", "*", "WHAM", "@#$%!", "BOING", "*", "SMACK" };
                float nextBit = 0f;
                for (float t = 0; t < 6f; t += Time.deltaTime)
                {
                    for (int i = 0; i < puffs.Count; i++)
                        if (puffs[i]) puffs[i].position = mid + new Vector3(Mathf.Sin(t * 9f + i * 1.7f) * 55f, Mathf.Cos(t * 7f + i * 2.3f) * 40f, 0f);
                    if (t >= nextBit)
                    {
                        nextBit = t + Random.Range(0.2f, 0.4f);
                        var bit = _fakes.Panel(mid, new Vector2(160f, 50f), new Color(0, 0, 0, 0));
                        _fakes.Text(bit, $"<b>{bits[Random.Range(0, bits.Length)]}</b>", 30f, new Color(1f, Random.Range(0.2f, 0.9f), 0.1f));
                        bit.DOMove(mid + new Vector3(Random.Range(-220f, 220f), Random.Range(60f, 200f), 0f), 0.8f).SetEase(Ease.OutQuad);
                        Sfx.Play(Random.value < 0.5f ? SoundSynth.Boing : SoundSynth.Pop, 0.5f, 0.1f);
                        if (ta) ta.position = mid + new Vector3(Random.Range(-40f, 40f), Random.Range(-40f, 40f), 0f);
                        if (tb) tb.position = mid + new Vector3(Random.Range(-40f, 40f), Random.Range(-40f, 40f), 0f);
                    }
                    yield return null;
                }
                _fakes.Clear();

                var tw = winner == a ? ta : tb;
                var tl = winner == a ? tb : ta;
                foreach (var c in _fightCats)
                {
                    if (c.t == tw) { c.t.position = mid + new Vector3(0f, 40f, 0f); c.t.DOScale(c.scale * 1.6f, 0.4f).SetEase(Ease.OutBack); }
                    if (c.t == tl) { c.t.position = mid + new Vector3(140f, -20f, 0f); c.t.DOScale(new Vector3(c.scale.x * 1.4f, c.scale.y * 0.2f, c.scale.z), 0.25f).SetEase(Ease.OutBounce); }
                }
                Sfx.Play(SoundSynth.Splat, 0.8f, 0f);
                var banner = _fakes.Panel(mid + new Vector3(0f, 190f, 0f), new Vector2(420f, 60f), new Color(0, 0, 0, 0.6f));
                _fakes.Text(banner, $"<b>{(winner == me ? "YOU" : NameOf(winner).ToUpperInvariant())} WINS</b>", 30f, Color.yellow);
            }

            if (initiator) PartyShare.Say(_r, winner == me ? "i won the cat fight. obviously" : $"{NameOf(winner)} won the cat fight");
            yield return new WaitForSeconds(show ? 2.5f : 0f);
            RestoreFight();
            _fight = null;
            Status = "idle";
        }

        private void RestoreFight()
        {
            _fakes.Clear();
            foreach (var c in _fightCats)
            {
                if (!c.t) continue;
                c.t.DOKill();
                if (c.t == _r.CatRoot) _g.Restore(_r);
                else { c.t.position = c.pos; c.t.localScale = c.scale; c.t.localRotation = c.rot; }
            }
            _fightCats.Clear();
            _aura = null; // Clear() destroyed it too
        }

        private void StopFight()
        {
            if (_fight != null) { _host.StopCoroutine(_fight); _fight = null; }
            RestoreFight();
        }

        /// <summary>F10 or quit: every party animation on this screen stops and the cats go back.</summary>
        public void StopAll()
        {
            StopFight();
            EndPotato();
            Status = "idle";
        }
    }
}
