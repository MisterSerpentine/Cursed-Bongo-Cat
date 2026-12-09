using CursedBongo.Core;
using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.Localization.Components;
using UnityEngine.UI;
using UI.Tooltips;

namespace CursedBongo
{
    /// <summary>
    /// A "Cursed" tab in the game's own Settings menu, built at runtime from copies of the game's own toggle,
    /// slider and button rows, so it looks and themes like the rest. Every row writes straight to the BepInEx
    /// config (which saves itself), and re-reads it whenever the tab opens.
    /// </summary>
    public sealed class ModSettingsMenu
    {

        private readonly List<Action> _refreshers = new List<Action>();
        private GameObject _holder;
        private Transform _page;
        private GameObject _toggleT, _sliderT, _buttonT;

        // hotkey capture
        private ConfigEntry<KeyCode> _capturing;
        private TMP_Text _captureLabel;
        private string _captureTitle;
        private readonly HashSet<int> _heldAtStart = new HashSet<int>();
        private KeyCode _waitRelease = KeyCode.None;

        /// <summary>True while a hotkey is being picked or the just-picked key is still held: the runner ignores hotkeys.</summary>
        public bool BlockHotkeys => _capturing != null || _waitRelease != KeyCode.None;

        public static ModSettingsMenu TryBuild()
        {
            try
            {
                var m = new ModSettingsMenu();
                if (m.Build()) return m;
            }
            catch (Exception e) { Plugin.Log.LogError($"menu: could not build the Cursed settings tab: {e}"); }
            return null;
        }

        private bool Build()
        {
            var tabs = UnityEngine.Object.FindObjectsByType<Tabs>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .FirstOrDefault(x => x.name == "TabButtons" && x.transform.parent && x.transform.parent.name == "SettingsView");
            if (!tabs) { Plugin.Log.LogWarning("menu: settings tabs not found, no Cursed tab"); return false; }
            Transform view = tabs.transform.parent;
            Transform content = view.Find("ScrollView/Viewport/Content");
            Transform system = content ? content.Find("System") : null;
            Transform general = content ? content.Find("General") : null;
            Transform otherBtn = tabs.transform.Find("OtherSettings");
            _toggleT = system ? system.Find("Discord")?.gameObject : null;
            _buttonT = system ? system.Find("Screenshot")?.gameObject : null;
            _sliderT = general ? general.Find("CatScale")?.gameObject : null;
            if (!content || !system || !otherBtn || !_toggleT || !_buttonT || !_sliderT)
            {
                Plugin.Log.LogWarning($"menu: settings layout changed (content={content} system={system} other={otherBtn} toggle={_toggleT} button={_buttonT} slider={_sliderT}), no Cursed tab");
                return false;
            }

            // Copies are made under an inactive holder so none of the game's Awake/OnEnable logic runs on them
            // before their localization and click handlers are stripped.
            _holder = new GameObject("CursedBongoMenuHolder");
            _holder.SetActive(false);
            UnityEngine.Object.DontDestroyOnLoad(_holder);

            // ---- the page ----
            var page = Clone(system.gameObject);
            page.name = "Cursed";
            foreach (Transform child in page.transform.Cast<Transform>().ToList())
                if (child.name != "HeaderTxt") UnityEngine.Object.DestroyImmediate(child.gameObject);
            var category = page.transform.Find("HeaderTxt/CategoryTxt")?.GetComponent<TMP_Text>();
            if (category) category.text = "Cursed";
            var settingsWord = page.transform.Find("HeaderTxt/SettingsTxt")?.GetComponent<TMP_Text>();
            var liveWord = system.Find("HeaderTxt/SettingsTxt")?.GetComponent<TMP_Text>();
            if (settingsWord) _refreshers.Add(() =>
            {
                // the game's word for "Settings" is localized; borrow it once the game has filled it in
                string w = liveWord ? liveWord.text : "";
                settingsWord.text = string.IsNullOrEmpty(w) ? "Settings" : w;
            });
            _page = page.transform;

            Slider(SliderRow("Chaos level", 0, ChaosProfile.MaxLevel, true,
                () => Plugin.ChaosLevel.Value, v => Plugin.ChaosLevel.Value = (int)v,
                v => $"Chaos level: {(int)v} ({ChaosProfile.For((int)v).Name.ToLowerInvariant()})"));
            Toggle("Takeover", "The cat acts on its own: escapes, hops, fakes, screen events.", Plugin.Takeover);
            Toggle("Real-world tricks", "Moves your mouse, shoves windows (puts them back) and writes Notepad letters.", Plugin.RealWorldTricks);
            Cycle("Multi-monitor", Plugin.MultiMonitor, m =>
                m == MultiMonitorMode.Auto ? "roam everywhere" : m == MultiMonitorMode.EventsOnly ? "events only" : m == MultiMonitorMode.HopOnly ? "hop only" : "off");
            Toggle("Share with party", "Speech bubbles, pats, emotes and possession cues go to your lobby.", Plugin.ShareWithParty);
            Toggle("Friend effects", "Friends with the mod: their possession shows on their cat here, and their KABOOM can haunt yours.", Plugin.FriendEffects);
            Toggle("Friend triggers", "Friends with the mod can make your cat do tricks. Never your mouse, windows or desktop.", Plugin.FriendTriggers);
            Toggle("Auto-open chests", "Opens ready chests for you, spending pets. May break the game's rules: use at your own risk.", Plugin.AutoOpenChests);
            Toggle("Sounds", "Synthesized cat noises. Only you hear them.", Plugin.Sounds);
            Slider(SliderRow("Volume", 0, 1, false,
                () => Plugin.Volume.Value, v => Plugin.Volume.Value = v,
                v => $"Volume: {Mathf.RoundToInt(v * 100)}%"), onRelease: () => Sfx.Play(Core.SoundSynth.Pop, 1f, 0f));
            Cycle("Voice", Plugin.Voice, v =>
                v == VoiceMode.Babble ? "gibberish" : v == VoiceMode.Speech ? "windows voice" : v == VoiceMode.Mixed ? "mixed" : "off");
            Hotkey("Possession key", Plugin.Hotkey);
            Hotkey("Panic key", Plugin.PanicKey);
            Button("Play a cursed sound", () => Sfx.PlayRandom());

            page.transform.SetParent(content, false);
            page.SetActive(false);

            // ---- the tab button ----
            var btn = Clone(otherBtn.gameObject);
            btn.name = "CursedSettings";
            var label = btn.GetComponentInChildren<TMP_Text>(true);
            if (label) label.text = "Cursed";
            btn.transform.SetParent(tabs.transform, false);
            btn.transform.SetSiblingIndex(otherBtn.GetSiblingIndex() + 1);

            int index = AddTab(tabs, btn.GetComponent<Button>(), page);
            var button = btn.GetComponent<Button>();
            button.onClick = new Button.ButtonClickedEvent();
            button.onClick.AddListener(() => tabs.OpenTab(index));
            tabs.OnOpenTab += i => { if (i == index) Refresh(); };

            UnityEngine.Object.Destroy(_holder);
            Refresh();
            Plugin.Log.LogInfo($"menu: Cursed settings tab added (tab {index}, {_refreshers.Count} rows)");
            return true;
        }

        public void Refresh()
        {
            foreach (var r in _refreshers)
            {
                try { r(); } catch (Exception e) { Plugin.Log.LogWarning($"menu: refresh failed: {e.Message}"); }
            }
        }

        /// <summary>Per frame from the runner: hotkey capture.</summary>
        public void Tick()
        {
            if (_waitRelease != KeyCode.None && !Win32.IsKeyDown(_waitRelease)) _waitRelease = KeyCode.None;
            if (_capturing == null) return;
            if (Win32.IsVkDown(0x1B)) { EndCapture(null); return; } // Esc cancels
            foreach (var key in Win32.SupportedKeys)
            {
                int vk = Win32.ToVirtualKey(key);
                bool down = Win32.IsKeyDown(key);
                if (!down) { _heldAtStart.Remove(vk); continue; }
                if (_heldAtStart.Contains(vk)) continue;
                EndCapture(key);
                return;
            }
        }

        // ---------------- rows ----------------

        private void Toggle(string title, string tooltip, ConfigEntry<bool> entry)
        {
            var row = Row(_toggleT, title);
            var check = row.transform.Find("Content/Toggle/Checkmark")?.gameObject;
            var tip = row.GetComponent<HoverTooltip>();
            if (tip) tip.SetText(tooltip);
            var button = row.GetComponent<Button>();
            button.onClick = new Button.ButtonClickedEvent();
            button.onClick.AddListener(() => { entry.Value = !entry.Value; Sfx.Play(Core.SoundSynth.Pop, 0.6f, 0f); Refresh(); });
            _refreshers.Add(() => { if (check) check.SetActive(entry.Value); });
        }

        private (GameObject row, Slider slider, TMP_Text title, Func<float> get, Action<float> set, Func<float, string> format)
            SliderRow(string name, float min, float max, bool whole, Func<float> get, Action<float> set, Func<float, string> format)
        {
            var row = Clone(_sliderT);
            row.name = name;
            var apply = row.transform.Find("ApplyBtn");
            if (apply) UnityEngine.Object.DestroyImmediate(apply.gameObject);
            row.transform.SetParent(_page, false);
            var slider = row.GetComponentInChildren<Slider>(true);
            slider.onValueChanged = new Slider.SliderEvent();
            slider.minValue = min;
            slider.maxValue = max;
            slider.wholeNumbers = whole;
            var title = row.transform.Find("Title")?.GetComponent<TMP_Text>();
            return (row, slider, title, get, set, format);
        }

        private void Slider((GameObject row, Slider slider, TMP_Text title, Func<float> get, Action<float> set, Func<float, string> format) s,
            Action onRelease = null)
        {
            bool refreshing = false;
            s.slider.onValueChanged.AddListener(v =>
            {
                if (s.title) s.title.text = s.format(v);
                if (refreshing) return;
                s.set(v);
            });
            if (onRelease != null)
            {
                var trigger = s.slider.gameObject.AddComponent<PointerUpRelay>();
                trigger.OnUp = onRelease;
            }
            _refreshers.Add(() =>
            {
                refreshing = true;
                s.slider.SetValueWithoutNotify(s.get());
                if (s.title) s.title.text = s.format(s.slider.value);
                refreshing = false;
            });
        }

        private void Cycle<T>(string title, ConfigEntry<T> entry, Func<T, string> show) where T : struct, Enum
        {
            var values = (T[])Enum.GetValues(typeof(T));
            var (text, button) = ButtonRow(title);
            button.onClick.AddListener(() =>
            {
                int i = Array.IndexOf(values, entry.Value);
                entry.Value = values[(i + 1) % values.Length];
                Sfx.Play(Core.SoundSynth.Pop, 0.6f, 0f);
                Refresh();
            });
            _refreshers.Add(() => text.text = $"{title}: {show(entry.Value)}");
        }

        private void Hotkey(string title, ConfigEntry<KeyCode> entry)
        {
            var (text, button) = ButtonRow(title);
            button.onClick.AddListener(() =>
            {
                if (_capturing != null) EndCapture(null);
                _capturing = entry;
                _captureLabel = text;
                _captureTitle = title;
                _heldAtStart.Clear();
                foreach (var k in Win32.SupportedKeys) if (Win32.IsKeyDown(k)) _heldAtStart.Add(Win32.ToVirtualKey(k));
                text.text = $"{title}: press F1-F12 or A-Z (Esc cancels)";
            });
            _refreshers.Add(() => { if (_capturing != entry) text.text = $"{title}: {entry.Value}"; });
        }

        private void EndCapture(KeyCode? key)
        {
            var entry = _capturing;
            _capturing = null;
            if (entry == null) return;
            if (key.HasValue)
            {
                entry.Value = key.Value;
                _waitRelease = key.Value; // don't fire the possession because the key that was just picked is held
                Sfx.Play(Core.SoundSynth.Pop, 0.8f, 0f);
                Plugin.Log.LogInfo($"menu: {_captureTitle} set to {key.Value}");
            }
            if (_captureLabel) _captureLabel.text = $"{_captureTitle}: {entry.Value}";
            Refresh();
        }

        private void Button(string title, Action onClick)
        {
            var (_, button) = ButtonRow(title);
            button.onClick.AddListener(() => onClick());
        }

        private (TMP_Text text, Button button) ButtonRow(string title)
        {
            var row = Row(_buttonT, title);
            var button = row.GetComponent<Button>();
            button.onClick = new Button.ButtonClickedEvent();
            return (row.GetComponentInChildren<TMP_Text>(true), button);
        }

        private GameObject Row(GameObject template, string title)
        {
            var row = Clone(template);
            row.name = title;
            var overlay = row.transform.Find("DisableOverlay");
            if (overlay) UnityEngine.Object.DestroyImmediate(overlay.gameObject);
            var text = row.transform.Find("Content/Label")?.GetComponent<TMP_Text>() ?? row.GetComponentInChildren<TMP_Text>(true);
            if (text) text.text = title;
            var tip = row.GetComponent<HoverTooltip>();
            if (tip) tip.SetText(""); // no inherited tooltip from the template
            row.transform.SetParent(_page, false);
            return row;
        }

        /// <summary>Copies a UI object into the inactive holder and strips the game's localization from it.</summary>
        private GameObject Clone(GameObject template)
        {
            var go = UnityEngine.Object.Instantiate(template, _holder.transform, false);
            foreach (var loc in go.GetComponentsInChildren<LocalizeStringEvent>(true)) UnityEngine.Object.DestroyImmediate(loc);
            return go;
        }

        /// <summary>Appends {button, page} to the game's private Tabs.tabs array.</summary>
        private static int AddTab(Tabs tabs, Button button, GameObject page)
        {
            var field = AccessTools.Field(typeof(Tabs), "tabs");
            var tabType = AccessTools.Inner(typeof(Tabs), "Tab");
            var old = (Array)field.GetValue(tabs);
            var last = old.GetValue(old.Length - 1);
            var lastButton = (Button)AccessTools.Field(tabType, "button").GetValue(last);
            var lastGroup = (CanvasGroup)AccessTools.Field(tabType, "canvasGroup").GetValue(last);

            // The game fades whichever object the last tab's CanvasGroup lives on; mirror that.
            CanvasGroup group;
            if (lastGroup && lastButton && lastGroup.gameObject == lastButton.gameObject) group = button.GetComponent<CanvasGroup>() ?? button.gameObject.AddComponent<CanvasGroup>();
            else group = page.GetComponent<CanvasGroup>() ?? page.AddComponent<CanvasGroup>();

            var tab = Activator.CreateInstance(tabType);
            AccessTools.Field(tabType, "button").SetValue(tab, button);
            AccessTools.Field(tabType, "tab").SetValue(tab, page);
            AccessTools.Field(tabType, "canvasGroup").SetValue(tab, group);
            var grown = Array.CreateInstance(tabType, old.Length + 1);
            Array.Copy(old, grown, old.Length);
            grown.SetValue(tab, old.Length);
            field.SetValue(tabs, grown);
            Plugin.Log.LogInfo($"menu: tab fade target is the {(group.gameObject == page ? "page" : "button")}");
            return old.Length;
        }
    }

    /// <summary>Calls OnUp when the pointer is released over a slider (for a volume preview blip).</summary>
    public sealed class PointerUpRelay : MonoBehaviour, UnityEngine.EventSystems.IPointerUpHandler
    {
        public Action OnUp;
        public void OnPointerUp(UnityEngine.EventSystems.PointerEventData eventData) => OnUp?.Invoke();
    }
}
