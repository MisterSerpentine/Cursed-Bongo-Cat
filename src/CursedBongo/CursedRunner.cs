using System;
using System.IO;
using BepInEx;
using CursedBongo.Core;
using Heathen.SteamworksIntegration;
using UnityEngine;

namespace CursedBongo
{
    /// <summary>Plugin-owned MonoBehaviour: resolves the game, watches the hotkeys, drives chaos, the takeover and the nuclear show.</summary>
    public class CursedRunner : MonoBehaviour
    {
        private readonly GameRefs _refs = new GameRefs();
        private readonly CatStateGuard _guard = new CatStateGuard();
        private readonly HotkeyEdge _hotkey = new HotkeyEdge();
        private readonly HotkeyEdge _panicKey = new HotkeyEdge();
        private PossessionShow _show;
        private ChaosEngine _chaos;
        private DesktopLayer _desk;
        private Takeover _takeover;
        private ModSettingsMenu _menu;
        private ModLink _link;
        private RoamController _roam;
        private RealTricks _real;
        private AmbientLayer _ambient;
        private Judge _judge;
        private PartyPlay _party;
        private bool _fullscreen;
        private float _nextFullscreenCheck;
#if DEVMENU
        private DevMenu _dev;
#endif
        private readonly ChestAutoOpener _chests = new ChestAutoOpener();
        private bool _failed;
        private float _nextWaitLog;

        private void Update()
        {
            if (_failed) return;
            try
            {
                if (!_refs.TryResolve())
                {
                    if (Time.unscaledTime >= _nextWaitLog)
                    {
                        _nextWaitLog = Time.unscaledTime + 5f;
                        Plugin.Log.LogInfo("runner: waiting for game");
                    }
                    return;
                }
                if (_show == null) Build();

#if DEBUG
                if (Time.unscaledTime >= _nextDbgPoll)
                {
                    _nextDbgPoll = Time.unscaledTime + 0.5f;
                    RunDevCommand(DebugCommands.Take());
                }
#endif

                _menu?.Tick();
#if DEVMENU
                _dev?.Tick();
#endif
                bool keysOk = _menu == null || !_menu.BlockHotkeys;
                if (_panicKey.Update(keysOk && Win32.IsKeyDown(Plugin.PanicKey.Value)))
                {
                    if (_show.Running) _show.Abort();
                    _chaos.Cancel();
                    _takeover.Panic();
                    _ambient.StopAll();
                    _party.StopAll();
                    _judge.StopAll();
                    _judge.Panicked();
                    _desk.ReturnHomeNow(); // roaming waits out the pause at home
                }

                if (_hotkey.Update(keysOk && Win32.IsKeyDown(Plugin.Hotkey.Value))) ToggleNuclear();

                _link?.Tick();
                _roam?.Tick();
                _chests.Tick();

                float dt = Time.unscaledDeltaTime;
                _chaos.Paused = _show.Running;
                _show.Tick(dt);
                _chaos.Tick(dt);
                _takeover.Tick(dt, _chaos.Raging);
                if (Time.unscaledTime >= _nextFullscreenCheck)
                {
                    _nextFullscreenCheck = Time.unscaledTime + 1f;
                    _fullscreen = _real.IsForegroundFullscreen();
                }
                _ambient.Tick(dt);
                _judge.Tick(dt);
                _party.Tick(dt);
            }
            catch (Exception e)
            {
                // One bad frame shouldn't spam the log every frame: log, restore, and go dormant.
                Plugin.Log.LogError($"CursedBongo crashed, disabling until restart: {e}");
                try { _ambient?.KillAll(); } catch { }
                try { _party?.StopAll(); } catch { }
                try { _takeover?.AbortCurrent(); _takeover?.SaveMemory(); } catch { }
                try { _desk?.ReturnHomeNow(); _guard.Restore(_refs); } catch { }
                _failed = true;
            }
        }

        private readonly CueLimiter _triggerLimit = new CueLimiter(1, TriggerGate.PerSenderSeconds);

        /// <summary>A modded friend asked this cat to do a trick. TriggerGate decides; it never looks at the chaos level.</summary>
        private TriggerVerdict OnFriendTrigger(string name, ulong target, ulong sender)
        {
            var ev = _takeover.Find(name);
            ulong me = 0;
            try { var lobby = LobbyData.Current; if (lobby.IsValid) me = lobby.Me.user.id.m_SteamID; } catch { }
            var check = new TriggerCheck
            {
                FriendEffects = Plugin.FriendEffects.Value,
                FriendTriggers = Plugin.FriendTriggers.Value,
                Target = target,
                Me = me,
                Spec = ev?.Spec,
                Abilities = _takeover.CurrentAbilities(),
                // The takeover only tracks fullscreen while it runs, so look now.
                Paused = _takeover.Panicked || _real.IsForegroundFullscreen(),
                Busy = _takeover.Running || _show.Running || _party.Fighting,
            };
            var verdict = TriggerGate.Decide(check);
            if (verdict != TriggerVerdict.Run) return verdict;
            if (!_triggerLimit.Allow(sender, Time.unscaledTime)) return TriggerVerdict.Limited;
            _chaos.Cancel();
            _takeover.RunRemote(ev);
            return TriggerVerdict.Run;
        }

        /// <summary>
        /// A hivemind message: the same trigger gate as a friend's trigger (FriendTriggers, remote-safe, abilities,
        /// paused, busy), but party games have their own rate limits instead of the 15 s one.
        /// </summary>
        private bool OnHive(string name)
        {
            var ev = _takeover.Find(name);
            var check = new TriggerCheck
            {
                FriendEffects = Plugin.FriendEffects.Value,
                FriendTriggers = Plugin.FriendTriggers.Value,
                Spec = ev?.Spec,
                Abilities = _takeover.CurrentAbilities(),
                Paused = _takeover.Panicked || _real.IsForegroundFullscreen(),
                Busy = _takeover.Running || _show.Running || _party.Fighting,
            };
            var verdict = TriggerGate.Decide(check);
            Plugin.Log.LogInfo($"party: hivemind {name} -> {verdict}");
            if (verdict != TriggerVerdict.Run) return false;
            _chaos.Cancel();
            _takeover.RunRemote(ev);
            return true;
        }

        /// <summary>Remote-safe, non-rare events up to a tier that this PC can run: what a hivemind may share.</summary>
        private System.Collections.Generic.IReadOnlyList<CatEvent> HiveChoices(int tier)
        {
            var a = _takeover.CurrentAbilities();
            var list = new System.Collections.Generic.List<CatEvent>();
            foreach (var e in _takeover.Catalog)
                if (e.Spec.RemoteSafe && !e.Spec.Rare && e.Spec.Tier <= tier && Director.NeedsMet(e.Spec.Needs, a)) list.Add(e);
            return list;
        }

        private void ToggleNuclear()
        {
            if (_show.Running) _show.Abort();
            else { _takeover.AbortCurrent(); _chaos.Cancel(); _party.StopAll(); _show.Start(); _judge.Nuked(); }
        }

        private void Build()
        {
            _guard.CaptureHome(_refs);
            Sfx.Init();
            var fx = new CursedFx(_refs, _guard);
            _desk = new DesktopLayer(this);
            _show = new PossessionShow(_refs, _guard, fx, this, _desk);
            _chaos = new ChaosEngine(_refs, _guard, fx, this);
            var ctx = new EventContext { R = _refs, G = _guard, Fx = fx, Desk = _desk, Host = this, Fakes = new Fakes(_refs), Real = _real = new RealTricks(_desk) };
            // Ambient fakes (subliminal frames) get their own Fakes, so an event's clean-up never wipes them.
            ctx.Ambient = _ambient = new AmbientLayer(_refs, _guard, _desk, new Fakes(_refs), this,
                busy: () => _takeover.Running || _show.Running || _chaos.Stalking || _chaos.Raging || (_party != null && _party.Fighting),
                blocked: () => _takeover.Panicked || !Plugin.Takeover.Value || Plugin.Chaos.Level <= 0 || _fullscreen);
            _takeover = new Takeover(ctx, EventCatalog.All, Path.Combine(Paths.ConfigPath, "CursedBongo.state.txt"));
            _takeover.Blocked = () => _show.Running || _chaos.Stalking || (_party != null && _party.Fighting);
            _judge = new Judge(ctx, new Fakes(_refs), busy: () => _takeover.Running || _show.Running,
                blocked: () => _takeover.Panicked || Plugin.Chaos.Level <= 0 || _fullscreen, save: _takeover.SaveMemory);
            _takeover.Completed = _ => _judge.Survived();
            _chaos.Busy = () => _takeover.Running;
            _chaos.ChatterScale = () => _takeover.Mind.ChatterScale;
            _chaos.MoodChatter = () => _takeover.Mind.Chatter();
            _chaos.Napping = () => _takeover.Mind.Mood == Mood.Sleepy;
            _menu = ModSettingsMenu.TryBuild();
            _roam = new RoamController(_desk, this, () => _takeover.Running || _show.Running || _chaos.Stalking,
                () => _takeover.Panicked, () => _real.IsForegroundFullscreen());
            _link = new ModLink(_refs, fx, () => _show.Running || _takeover.Running);
            _link.Trigger = OnFriendTrigger;
            PartyShare.Link = _link;
            _party = _link.Party = new PartyPlay(_refs, _guard, fx, new Fakes(_refs), this, _link,
                busy: () => _takeover.Running || _show.Running, blocked: () => _takeover.Panicked || _fullscreen,
                runHive: OnHive, hiveChoices: HiveChoices);
#if DEVMENU
            _dev = new DevMenu(new DevMenuDeps { Takeover = _takeover, Show = _show, Chaos = _chaos, Link = _link, Refs = _refs, Desk = _desk, Ambient = _ambient, Party = _party, Judge = _judge });
            Plugin.Log.LogInfo("dev: dev build, menu available");
#endif
        }

#if DEBUG
        private float _nextDbgPoll;

        /// <summary>Debug builds only: commands from BepInEx\cursed-debug.txt, so testing needs no keystrokes.</summary>
        private void RunDevCommand(string cmd)
        {
            if (cmd == null) return;
            if (cmd == "stretch") { _desk.Refresh(); StartCoroutine(_desk.Stretch()); }
            else if (cmd == "unstretch") _desk.Unstretch();
            else if (cmd == "hop") { _desk.Refresh(); if (!_desk.HopTo((_desk.CurrentMonitor + 1) % _desk.Layout.Monitors.Count)) _desk.HopHome(); }
            else if (cmd == "home") _desk.HopHome();
            else if (cmd == "panic") { _chaos.Cancel(); _takeover.Panic(); _ambient.StopAll(); }
            else if (cmd == "abort") _takeover.AbortCurrent();
            else if (cmd == "nuclear") ToggleNuclear();
            else if (cmd == "dumpui") DevUiDump.Dump();
            else if (cmd == "shot") StartCoroutine(DevUiDump.Shot());
            else if (cmd == "audioprobe") DevUiDump.AudioProbe();
            else if (cmd.StartsWith("scroll ")) DevUiDump.Scroll(float.Parse(cmd.Substring(7).Trim(), System.Globalization.CultureInfo.InvariantCulture));
            else if (cmd.StartsWith("click ")) DevUiDump.Click(cmd.Substring(6).Trim());
            else if (cmd.StartsWith("settings ")) DevUiDump.OpenSettingsTab(int.Parse(cmd.Substring(9).Trim()));
            else if (cmd.StartsWith("sound ")) Sfx.Play(cmd.Substring(6).Trim(), 1f, 0f);
            else if (cmd.StartsWith("event ")) _takeover.ForceNext(cmd.Substring(6).Trim());
            StartCoroutine(LogCatSoon());
        }

        private System.Collections.IEnumerator LogCatSoon()
        {
            yield return new WaitForSeconds(1f);
            Plugin.Log.LogInfo($"dbg: cat at desktop {_desk.ToDesktop(_refs.CatRoot.position)} (window {_desk.Window}, monitor {_desk.CurrentMonitor}, active {DesktopLayer.Active}, control {_takeover.Control:0})");
        }
#endif

        private void OnApplicationQuit()
        {
            try { _link?.Dispose(); } catch { }
            try { _ambient?.KillAll(); } catch { }
            try { _party?.StopAll(); } catch { }
            try { Sfx.StopAll(); _show?.Abort(); _chaos?.Cancel(); _takeover?.AbortCurrent(); _takeover?.SaveMemory(); _desk?.ReturnHomeNow(); } catch { }
            Sfx.Shutdown();
        }
    }
}
