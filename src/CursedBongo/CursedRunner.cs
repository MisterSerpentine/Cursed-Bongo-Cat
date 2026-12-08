using System;
using System.IO;
using BepInEx;
using CursedBongo.Core;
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

                if (_panicKey.Update(Win32.IsKeyDown(Plugin.PanicKey.Value)))
                {
                    if (_show.Running) _show.Abort();
                    _chaos.Cancel();
                    _takeover.Panic();
                }

                if (_hotkey.Update(Win32.IsKeyDown(Plugin.Hotkey.Value))) ToggleNuclear();

                float dt = Time.unscaledDeltaTime;
                _chaos.Paused = _show.Running;
                _show.Tick(dt);
                _chaos.Tick(dt);
                _takeover.Tick(dt, _chaos.Raging);
            }
            catch (Exception e)
            {
                // One bad frame shouldn't spam the log every frame: log, restore, and go dormant.
                Plugin.Log.LogError($"CursedBongo crashed, disabling until restart: {e}");
                try { _takeover?.AbortCurrent(); _takeover?.SaveMemory(); } catch { }
                try { _desk?.ReturnHomeNow(); _guard.Restore(_refs); } catch { }
                _failed = true;
            }
        }

        private void ToggleNuclear()
        {
            if (_show.Running) _show.Abort();
            else { _takeover.AbortCurrent(); _chaos.Cancel(); _show.Start(); }
        }

        private void Build()
        {
            _guard.CaptureHome(_refs);
            var fx = new CursedFx(_refs, _guard);
            _desk = new DesktopLayer(this);
            _show = new PossessionShow(_refs, _guard, fx, this, _desk);
            _chaos = new ChaosEngine(_refs, _guard, fx, this);
            var ctx = new EventContext { R = _refs, G = _guard, Fx = fx, Desk = _desk, Host = this, Fakes = new Fakes(_refs), Real = new RealTricks(_desk) };
            _takeover = new Takeover(ctx, EventCatalog.All, Path.Combine(Paths.ConfigPath, "CursedBongo.state.txt"));
            _takeover.Blocked = () => _show.Running || _chaos.Stalking;
            _chaos.Busy = () => _takeover.Running;
        }

        private void OnApplicationQuit()
        {
            try { _show?.Abort(); _chaos?.Cancel(); _takeover?.AbortCurrent(); _takeover?.SaveMemory(); _desk?.ReturnHomeNow(); } catch { }
        }
    }
}
