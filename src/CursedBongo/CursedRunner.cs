using System;
using CursedBongo.Core;
using UnityEngine;

namespace CursedBongo
{
    /// <summary>Plugin-owned MonoBehaviour: resolves the game, watches the hotkey, drives chaos and the nuclear show.</summary>
    public class CursedRunner : MonoBehaviour
    {
        private readonly GameRefs _refs = new GameRefs();
        private readonly CatStateGuard _guard = new CatStateGuard();
        private readonly HotkeyEdge _hotkey = new HotkeyEdge();
        private PossessionShow _show;
        private ChaosEngine _chaos;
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
                if (_show == null)
                {
                    _guard.CaptureHome(_refs);
                    var fx = new CursedFx(_refs, _guard);
                    _show = new PossessionShow(_refs, _guard, fx, this);
                    _chaos = new ChaosEngine(_refs, _guard, fx, this);
                }

                if (_hotkey.Update(Win32.IsKeyDown(Plugin.Hotkey.Value)))
                {
                    if (_show.Running) _show.Abort();
                    else { _chaos.Cancel(); _show.Start(); }
                }

                float dt = Time.unscaledDeltaTime;
                _chaos.Paused = _show.Running;
                _show.Tick(dt);
                _chaos.Tick(dt);
            }
            catch (Exception e)
            {
                // One bad frame shouldn't spam the log every frame: log, restore, and go dormant.
                Plugin.Log.LogError($"CursedBongo crashed, disabling until restart: {e}");
                try { _guard.Restore(_refs); } catch { }
                _failed = true;
            }
        }

        private void OnApplicationQuit()
        {
            try { _show?.Abort(); _chaos?.Cancel(); } catch { }
        }
    }
}
