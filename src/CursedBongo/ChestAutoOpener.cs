using System;
using BongoCat;
using CursedBongo.Core;
using UnityEngine;

namespace CursedBongo
{
    /// <summary>
    /// Opt-in (AutoOpenChests): opens the cosmetic and emote chests once they are ready and affordable,
    /// by pressing the game's own chest button. It spends pets exactly as a click would. Waits a few seconds
    /// after a chest becomes ready (so the game has settled, and a friend can still gift one), and backs off
    /// after each attempt while the game talks to Steam.
    /// </summary>
    public class ChestAutoOpener
    {
        private readonly ChestTimer _cosmetic = new ChestTimer(graceSeconds: 10f, cooldownSeconds: 30f);
        private readonly ChestTimer _emote = new ChestTimer(graceSeconds: 10f, cooldownSeconds: 30f);
        private float _nextCheck;
        private bool _broken;

        public void Tick()
        {
            float now = Time.unscaledTime;
            if (_broken || now < _nextCheck) return;
            _nextCheck = now + 1f;
            if (!Plugin.AutoOpenChests.Value) return;
            try
            {
                TryOpen(Shop.NormalShop, _cosmetic, now);
                TryOpen(Shop.EmoteShop, _emote, now);
            }
            catch (Exception e)
            {
                Plugin.Log.LogError($"chests: auto-open failed, turning it off until restart: {e}");
                _broken = true;
            }
        }

        private static void TryOpen(Shop shop, ChestTimer timer, float now)
        {
            if (!shop) return;
            if (!timer.ShouldOpen(shop.CanGetChest, now)) return;
            Plugin.Log.LogInfo($"chests: auto-opening the {shop.ChestType} chest");
            shop.OnClick();
        }
    }
}
