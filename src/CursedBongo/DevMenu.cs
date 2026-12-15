#if DEVMENU
using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using CursedBongo.Core;
using Heathen.SteamworksIntegration;
using TMPro;
using UnityEngine;

namespace CursedBongo
{
    /// <summary>What the dev menu drives. Filled in by the runner.</summary>
    public sealed class DevMenuDeps
    {
        public Takeover Takeover;
        public PossessionShow Show;
        public ChaosEngine Chaos;
        public ModLink Link;
        public GameRefs Refs;
        public DesktopLayer Desk;
        public AmbientLayer Ambient;
        public PartyPlay Party;
        public Judge Judge;
    }

    /// <summary>
    /// The owner's dev menu (dev builds only, never in the friends' zip). Type the code anywhere to open or close it.
    /// Built from uGUI panels and buttons on its own canvas: the game strips IMGUI down to Label and Box, and the game's
    /// click-through already treats uGUI under the cursor as clickable. Rows are rebuilt from the tab's draw function,
    /// a tiny immediate-mode layer: Label/Button/Toggle/Row, paged instead of scrolled.
    /// </summary>
    public sealed class DevMenu
    {
        private const string Code = "pussy";
        private const float W = 580f, H = 720f, Pad = 8f, RowH = 26f, Font = 14f;
        private const int RowsPerPage = 20;
        private static readonly Act[] Acts = { Act.Ramp, Act.Frenzy, Act.Swarm, Act.Climax, Act.Implode, Act.Boom, Act.Aftermath };
        private static readonly Color Bg = new Color(0.08f, 0.08f, 0.1f, 0.94f), Btn = new Color(0.25f, 0.25f, 0.32f, 1f),
            BtnOn = new Color(0.55f, 0.2f, 0.6f, 1f), TextCol = new Color(0.92f, 0.92f, 0.95f, 1f);

        private readonly DevMenuDeps _d;
        private readonly KeySequence _code = new KeySequence(Code, 3f);
        private readonly bool[] _down = new bool[26];
        private readonly List<(string title, Action draw)> _tabs = new List<(string, Action)>();
        private readonly Fakes _fakes;

        private RectTransform _root, _content;
        private (int x, int y) _desktopPos;
        private bool _placed, _dirty;
        private int _tab, _page, _filter, _monitorShift;
        private float _nextRefresh;
        private string _flash = "";
        private float _flashUntil;
        private ulong _target;

        // immediate-mode build state
        private readonly List<List<(string text, Action click, bool on)>> _rows = new List<List<(string, Action, bool)>>();
        private List<(string, Action, bool)> _row;

        public bool Open { get; private set; }

        public DevMenu(DevMenuDeps deps)
        {
            _d = deps;
            _fakes = new Fakes(deps.Refs);
            AddTab("Events", DrawEvents);
            AddTab("Brain", DrawBrain);
            AddTab("Show", DrawShow);
            AddTab("Sound", DrawSound);
            AddTab("Memory", DrawMemory);
            AddTab("Settings", DrawSettings);
            AddTab("Party", DrawParty);
            AddTab("Simulate", DrawSimulate);
            AddTab("Ambient", DrawAmbient);
        }

        public void AddTab(string title, Action draw) => _tabs.Add((title, draw));

        /// <summary>Per frame: watches for the code; keeps the menu in place and its live values fresh.</summary>
        public void Tick()
        {
            float now = Time.unscaledTime;
            for (int i = 0; i < 26; i++)
            {
                bool down = Win32.IsKeyDown(KeyCode.A + i);
                if (down && !_down[i] && _code.Feed((char)('a' + i), now)) Toggle();
                _down[i] = down;
            }
            if (!Open) return;
            Place();
            // Rebuilding swaps the buttons: never while a mouse button is down, or a click could land on a stale one.
            if ((_dirty || now >= _nextRefresh) && !Native.AnyMouseButtonDown())
            {
                _nextRefresh = now + 1f;
                _dirty = false;
                Rebuild();
            }
        }

        private void Toggle()
        {
            Open = !Open;
            Sfx.Play(SoundSynth.Boing, 0.8f, 0f);
            Plugin.Log.LogInfo(Open ? "dev: menu open" : "dev: menu closed");
            // The game only stops click-through over UI while its cursor is "visible" and Gaming Mode is off: force it,
            // so clicks on the menu never land on the window behind. And it only draws on demand: keep it drawing.
            if (Open) Interactive.Hold(this); else Interactive.Release(this);
            if (Open)
            {
                _placed = false; _dirty = true; _monitorShift = 0;
                BongoCat.OnDemandRenderHelper.Instance?.ResumeRendering();
            }
            else
            {
                if (_root) { UnityEngine.Object.Destroy(_root.gameObject); _root = null; }
                BongoCat.OnDemandRenderHelper.Instance?.TryPauseRendering();
            }
        }

        private void Flash(string s) { _flash = s; _flashUntil = Time.unscaledTime + 4f; _dirty = true; }

        // ---------------- placement ----------------

        /// <summary>Keeps the menu at a fixed desktop spot (the window stretches and shrinks under it).</summary>
        private void Place()
        {
            var desk = _d.Desk;
            // Only monitors the window covers right now (all of them while stretched): anywhere else the menu would be
            // off the window and invisible.
            var covered = desk.Covered.Monitors;
            if (_placed && !covered.Any(m => m.Contains(_desktopPos.x, _desktopPos.y))) _placed = false;
            if (!_placed)
            {
                var cat = desk.Layout.Monitors[Mathf.Clamp(desk.CurrentMonitor, 0, desk.Layout.Monitors.Count - 1)];
                int start = Math.Max(0, covered.ToList().FindIndex(m => m.Equals(cat)));
                int n = covered.Count;
                var mon = covered[((start + _monitorShift) % n + n) % n];
                _desktopPos = (mon.Left + 40 + (int)(W / 2), mon.Top + 40 + (int)(H / 2));
                _placed = true;
            }
            if (!_root) return;
            var p = desk.ToUnity(_desktopPos.x, _desktopPos.y);
            _root.position = new Vector3(p.x, p.y, 0f);
        }

        // ---------------- immediate-mode layer ----------------

        private void Rebuild()
        {
            if (_root) UnityEngine.Object.Destroy(_root.gameObject);
            var p = _d.Desk.ToUnity(_desktopPos.x, _desktopPos.y);
            _root = _fakes.Panel(new Vector3(p.x, p.y, 0f), new Vector2(W, H), Bg, raycast: true);
            _root.name = "CursedDevMenu";

            // header: tabs (2 rows), flash
            _rows.Clear(); _row = null;
            BeginRow();
            for (int i = 0; i < _tabs.Count; i++)
            {
                int k = i;
                Item(_tabs[i].title, () => { _tab = k; _page = 0; _dirty = true; }, _tab == i);
                if (i == 3) { EndRow(); BeginRow(); }
            }
            EndRow();
            Label(Time.unscaledTime < _flashUntil ? "> " + _flash : " ");
            Label(NowLine());
            int header = _rows.Count;
            var headerRows = _rows.ToList();

            // body
            _rows.Clear();
            try { _tabs[_tab].draw(); }
            catch (Exception e) { Label("tab failed: " + e.Message); }
            var body = _rows.ToList();
            int pages = Math.Max(1, (body.Count + RowsPerPage - 1) / RowsPerPage);
            _page = Mathf.Clamp(_page, 0, pages - 1);

            // footer
            _rows.Clear();
            BeginRow();
            Item("< page", () => { _page--; _dirty = true; });
            Item($"{_page + 1}/{pages}", null);
            Item("page >", () => { _page++; _dirty = true; });
            Item("next monitor", () => { _monitorShift++; _placed = false; _dirty = true; });
            Item("close", Toggle);
            EndRow();
            var footer = _rows.ToList();

            float y = Pad;
            foreach (var r in headerRows) { Draw(r, y); y += RowH + 2f; }
            y += 4f;
            foreach (var r in body.Skip(_page * RowsPerPage).Take(RowsPerPage)) { Draw(r, y); y += RowH + 2f; }
            Draw(footer[0], H - Pad - RowH);
        }

        private void Draw(List<(string text, Action click, bool on)> row, float top)
        {
            float w = (W - 2 * Pad - (row.Count - 1) * 4f) / row.Count;
            for (int i = 0; i < row.Count; i++)
            {
                var (text, click, on) = row[i];
                float x = Pad + i * (w + 4f);
                var anchored = new Vector2(-W / 2f + x + w / 2f, H / 2f - top - RowH / 2f);
                if (click == null)
                {
                    var holder = _fakes.Panel(anchored, new Vector2(w, RowH), new Color(0, 0, 0, 0), _root);
                    _fakes.Text(holder, text, Font, TextCol, TextAlignmentOptions.Left);
                    continue;
                }
                var b = _fakes.Panel(anchored, new Vector2(w, RowH), on ? BtnOn : Btn, _root, raycast: true);
                _fakes.Text(b, text, Font, TextCol);
                var button = b.gameObject.AddComponent<UnityEngine.UI.Button>();
                var act = click;
                button.onClick.AddListener(() =>
                {
                    try { act(); } catch (Exception e) { Flash("failed: " + e.Message); }
                    _dirty = true;
                });
            }
        }

        private void BeginRow() { EndRow(); _row = new List<(string, Action, bool)>(); }

        private void EndRow()
        {
            if (_row != null && _row.Count > 0) _rows.Add(_row);
            _row = null;
        }

        private void Item(string text, Action click, bool on = false)
        {
            if (_row != null) _row.Add((text, click, on));
            else _rows.Add(new List<(string, Action, bool)> { (text, click, on) });
        }

        private void Label(string text) => Item(text, null);
        private void Button(string text, Action click) => Item(text, click);
        private void Toggle(string text, bool value, Action<bool> set) => Item((value ? "[x] " : "[ ] ") + text, () => set(!value), value);

        private void Choice(string[] names, int selected, Action<int> pick, int perRow = 7)
        {
            BeginRow();
            for (int i = 0; i < names.Length; i++)
            {
                int k = i;
                Item(names[i], () => pick(k), i == selected);
                if ((i + 1) % perRow == 0 && i + 1 < names.Length) { EndRow(); BeginRow(); }
            }
            EndRow();
        }

        // ---------------- tabs ----------------

        private static readonly string[] Filters = { "All", "T1", "T2", "T3", "Rare", "Remote" };

        private IEnumerable<CatEvent> Filtered(int filter) => _d.Takeover.Catalog.Where(e =>
            filter == 0 || (filter <= 3 && e.Spec.Tier == filter && !e.Spec.Rare) || (filter == 4 && e.Spec.Rare) || (filter == 5 && e.Spec.RemoteSafe));

        /// <summary>What the cat is doing right now, on every tab.</summary>
        private string NowLine()
        {
            var t = _d.Takeover;
            var parts = new List<string>();
            if (t.Current != null) parts.Add($"{t.Current.Spec.Name}{(t.CurrentIsRemote ? " (friend)" : "")} {t.CurrentSeconds:0}s");
            if (_d.Show.Running) parts.Add("F9 show");
            if (_d.Chaos.Stalking) parts.Add("stalking");
            if (_d.Chaos.Raging) parts.Add("rage");
            if (_d.Party.Fighting) parts.Add("cat fight");
            var amb = _d.Ambient.Running.ToList();
            if (amb.Count > 0) parts.Add(string.Join("+", amb));
            if (parts.Count == 0) parts.Add(t.Running ? "event" : $"idle, next in {t.NextEventIn:0}s");
            var d = _d.Desk;
            string where = d.Roaming ? "roaming" : d.Stretched ? "stretched" : d.Hopped ? "hopped" : "home";
            return $"now: {string.Join(" | ", parts)}   [{where}, mon {d.CurrentMonitor + 1}]";
        }

        private void DrawEvents()
        {
            var cur = _d.Takeover.Current;
            Button(cur != null ? $"Abort {cur.Spec.Name}" : "Abort current event", () => { _d.Takeover.AbortCurrent(); Flash("aborted"); });
            Choice(Filters, _filter, i => { _filter = i; _page = 0; });
            foreach (var ev in Filtered(_filter))
            {
                var s = ev.Spec;
                float cd = _d.Takeover.CooldownLeft(ev);
                BeginRow();
                Item($"{(cur == ev ? ">> " : "")}{s.Name} T{s.Tier}{(s.Rare ? " rare" : "")}{(s.RemoteSafe ? " R" : "")}{(cd > 0 ? $" cd{cd:0}" : "")}", null, cur == ev);
                Label(s.Needs == Needs.None ? "" : s.Needs.ToString());
                Button("Run", () =>
                {
                    if (_d.Show.Running) { Flash("F9 show is running"); return; }
                    _d.Chaos.Cancel();
                    string why = _d.Takeover.RunNow(s.Name);
                    Flash(why == null ? "running " + s.Name : s.Name + ": " + why);
                });
                EndRow();
            }
        }

        private static readonly string[] TierNames = { "tier: auto", "1", "2", "3" };
        private static readonly float[] Gaps = { 0.1f, 0.5f, 1f, 2f, 5f };
        private static readonly string[] LevelNames = { "config", "0", "1", "2", "3", "4", "5" };

        private void DrawBrain()
        {
            var t = _d.Takeover;
            Label($"current: {(t.Current != null ? t.Current.Spec.Name + (t.CurrentIsRemote ? " (remote)" : "") : "-")}");
            Label($"next event in {t.NextEventIn:0} s{(t.DevPaused ? " (paused)" : "")}");
            Label($"control {t.Control:0}   meter tier {t.MeterTier}   effective tier {t.EffectiveTier}");
            Label($"level {Plugin.Chaos.Level} {Plugin.Chaos.Name}{(Plugin.DevLevelOverride >= 0 ? " (override)" : "")}");
            Label("history: " + string.Join(", ", t.History));

            var m = t.Mind;
            Label($"mood {m.Mood} ({m.MoodLeft:0} s left)   energy {m.Energy:0.00}   urge {m.Urge:0.00}/{m.Threshold:0.00}   avg gap {t.MeanGap:0} s");
            Label($"activity {m.Activity:0.0} taps/s   idle {m.SecondsSinceTap:0} s");
            BeginRow();
            foreach (Mood mood in Enum.GetValues(typeof(Mood))) Item(mood.ToString(), () => m.DevSetMood(mood), m.Mood == mood);
            EndRow();
            BeginRow();
            Label("energy");
            foreach (var e in new[] { 0.1f, 0.5f, 0.9f }) Button(e.ToString("0.0"), () => m.DevSetEnergy(e));
            Button("fill urge", m.DevFillUrge);
            Button("sulk, then revenge", () => m.Panicked(0f));
            EndRow();

            BeginRow();
            Label($"control {t.Control:0}");
            foreach (int dv in new[] { -50, -10, 10, 50 }) Button((dv > 0 ? "+" : "") + dv, () => t.SetControl(t.Control + dv));
            Button("0", () => t.SetControl(0)); Button("100", () => t.SetControl(100));
            EndRow();
            Choice(TierNames, t.DevTierOverride, i => t.DevTierOverride = i);
            BeginRow();
            Label("gap");
            foreach (var g in Gaps) Item(g + "x", () => t.DevGapScale = g, Mathf.Approximately(t.DevGapScale, g));
            EndRow();
            BeginRow();
            Toggle("skip cooldowns", t.IgnoreCooldowns, v => t.IgnoreCooldowns = v);
            Toggle("pause takeover", t.DevPaused, v => t.DevPaused = v);
            EndRow();
            Label("level for this session (config = use settings):");
            Choice(LevelNames, Plugin.DevLevelOverride + 1, i => Plugin.DevLevelOverride = i - 1);
        }

        private void DrawShow()
        {
            Label(_d.Show.Running ? "F9 show running" : "F9 show idle");
            foreach (var act in Acts)
                Button("Start at " + act, () =>
                {
                    if (_d.Show.Running) _d.Show.Abort();
                    _d.Takeover.AbortCurrent();
                    _d.Chaos.Cancel();
                    _d.Show.Start(act);
                });
            Button("Stop", () => _d.Show.Abort());
        }

        private void DrawAmbient()
        {
            var a = _d.Ambient;
            if (a == null) { Label("ambient layer missing"); return; }
            Label("running: " + string.Join(", ", a.Running.ToArray()) + (a.Blocked() ? "   (blocked: F10 / takeover off / level 0 / fullscreen)" : ""));
            foreach (var spec in AmbientLayer.Specs)
            {
                var name = spec.Name;
                BeginRow();
                Label(name);
                Button("start", () => Flash(a.Start(name) ? name + " started" : name + " already running"));
                Button("stop", () => a.Stop(name));
                EndRow();
            }
            BeginRow();
            Button("stop all", a.StopAll);
            Label($"speed x{AmbientLayer.DevSpeed:0}");
            Button("x1", () => AmbientLayer.DevSpeed = 1f);
            Button("x20", () => AmbientLayer.DevSpeed = 20f);
            Button("x200", () => AmbientLayer.DevSpeed = 200f);
            EndRow();
            Label("subliminal frame (one frame, blink and you miss it):");
            var names = new string[a.VariantCount];
            for (int i = 0; i < names.Length; i++) names[i] = a.VariantName(i);
            Choice(names, -1, i => a.Subliminal(i), 4);
        }

        private void DrawSound()
        {
            BeginRow();
            Toggle("sounds", Plugin.Sounds.Value, v => Plugin.Sounds.Value = v);
            Label($"volume {Plugin.Volume.Value:0.0}");
            Button("-", () => Plugin.Volume.Value = Mathf.Clamp01(Plugin.Volume.Value - 0.1f));
            Button("+", () => Plugin.Volume.Value = Mathf.Clamp01(Plugin.Volume.Value + 0.1f));
            Button("stop all", Sfx.StopAll);
            EndRow();
            var modes = (VoiceMode[])Enum.GetValues(typeof(VoiceMode));
            Label($"voice: {Plugin.Voice.Value}   speech engine: {Speech.Status}{(Speech.Available ? "" : " (unavailable)")}");
            Choice(Array.ConvertAll(modes, m => m.ToString()), Array.IndexOf(modes, Plugin.Voice.Value), i => Plugin.Voice.Value = modes[i]);
            BeginRow();
            Button("speak a line", () => Speech.Say(Lines.Generic.Next()));
            Button("speak a scream", () => Speech.Say(Lines.Scream.Next()));
            EndRow();
            Choice(SoundSynth.All, -1, i => Sfx.Play(SoundSynth.All[i], 1f, 0f), 4);
        }

        private void DrawMemory()
        {
            var t = _d.Takeover;
            var m = t.Memory;
            Label($"sessions {m.Sessions}   minutes {m.TotalMinutes:0}   last peak {m.LastPeak:0}   seen {m.Seen.Count}");
            BeginRow();
            Button("sessions -", () => m.Sessions = Math.Max(1, m.Sessions - 1));
            Button("sessions +", () => m.Sessions++);
            Button("peak -10", () => t.SetPeak(Math.Max(0f, m.LastPeak - 10f)));
            Button("peak +10", () => t.SetPeak(Math.Min(100f, m.LastPeak + 10f)));
            EndRow();
            BeginRow();
            Button("clear seen", () => m.Seen.Clear());
            Button("wipe memory", () =>
            {
                m.Sessions = 1; m.TotalMinutes = 0; m.Seen.Clear(); t.SetPeak(0f);
                t.SaveMemory();
                Flash("memory wiped");
            });
            Button("save", () => { t.SaveMemory(); Flash("saved"); });
            EndRow();

            var j = m.Judge;
            Label($"judge: keys {j.Keys}  backspaces {j.Backspaces}  panics {j.Panics}  nukes {j.Nukes}  survived {j.Survived}");
            Label($"top letter '{j.TopLetter()}'  longest idle {j.LongestIdle:0} min  grade {JudgeLines.Grade(j)}");
            if (_d.Judge != null) Label($"this session {_d.Judge.SessionMinutes:0} min, ignored for {_d.Judge.IgnoredMinutes:0} min");
            Label("achievements: " + (j.Achievements.Count == 0 ? "none" : string.Join(", ", j.Achievements)));
            BeginRow();
            Button("judge line", () => { var line = JudgeLines.Pick(j, new System.Random()); _d.Judge?.SayLocal(line ?? "nothing to judge yet"); });
            Button("panics +10", () => j.Panics += 10);
            Button("reset achievements", () => j.Achievements.Clear());
            EndRow();
            BeginRow();
            foreach (var a in Achievements.All) { var ach = a; Button(ach.Id, () => _d.Judge?.DevToast(ach)); }
            EndRow();
        }

        private void DrawSettings()
        {
            foreach (var group in Plugin.Cfg.Keys.GroupBy(k => k.Section))
            {
                Label("[" + group.Key + "]");
                foreach (var def in group) DrawEntry(def.Key, Plugin.Cfg[def]);
            }
        }

        private void DrawEntry(string name, ConfigEntryBase e)
        {
            var type = e.SettingType;
            object v = e.BoxedValue;
            BeginRow();
            if (type == typeof(bool)) Toggle(name, (bool)v, b => e.BoxedValue = b);
            else if (type == typeof(int))
            {
                var range = e.Description.AcceptableValues as AcceptableValueRange<int>;
                Label($"{name}: {v}");
                Button("-", () => e.BoxedValue = Math.Max(range?.MinValue ?? int.MinValue, (int)v - 1));
                Button("+", () => e.BoxedValue = Math.Min(range?.MaxValue ?? int.MaxValue, (int)v + 1));
            }
            else if (type == typeof(float))
            {
                var range = e.Description.AcceptableValues as AcceptableValueRange<float>;
                Label($"{name}: {(float)v:0.0#}");
                Button("-", () => e.BoxedValue = Math.Max(range?.MinValue ?? float.MinValue, (float)v - 0.1f));
                Button("+", () => e.BoxedValue = Math.Min(range?.MaxValue ?? float.MaxValue, (float)v + 0.1f));
            }
            else if (type == typeof(KeyCode))
            {
                Label($"{name}: {v}");
                Button("next", () =>
                {
                    var keys = Win32.SupportedKeys;
                    e.BoxedValue = keys[(Array.IndexOf(keys, (KeyCode)v) + 1) % keys.Length];
                });
            }
            else if (type.IsEnum)
            {
                Label($"{name}: {v}");
                Button("next", () =>
                {
                    var values = Enum.GetValues(type);
                    e.BoxedValue = values.GetValue((Array.IndexOf(values, v) + 1) % values.Length);
                });
            }
            else
            {
                Label($"{name}: '{v}'");
                if (type == typeof(string)) Button("clear", () => e.BoxedValue = "");
            }
            EndRow();
        }

        private static readonly (string name, LinePool pool)[] Pools =
            { ("Generic", Lines.Generic), ("Taunt", Lines.Taunt), ("Whisper", Lines.Whisper), ("Ransom", Lines.Ransom) };

        private void DrawParty()
        {
            bool inLobby;
            LobbyData lobby = default;
            try { lobby = LobbyData.Current; inLobby = lobby.IsValid; } catch { inLobby = false; }
            if (!inLobby) { Label("not in a lobby"); return; }

            ulong me = lobby.Me.user.id.m_SteamID;
            Label("target:");
            Item("everyone", () => _target = 0, _target == 0);
            foreach (var m in lobby.Members)
            {
                ulong id = m.user.id.m_SteamID;
                if (id == me) continue;
                bool modded = m[PartyProtocol.MemberKey] == PartyProtocol.MemberValue;
                string trig = m[PartyProtocol.TriggersMemberKey];
                Item($"{m.user.Name}{(modded ? (trig == "0" ? "  [mod, triggers off]" : "  [mod, triggers on]") : "  [no mod]")}", () => _target = id, _target == id);
            }
            Label("Their own settings decide; dropped triggers aren't reported back.");
            if (!string.IsNullOrEmpty(_d.Link.LastSend)) Label("last send: " + _d.Link.LastSend);

            BeginRow();
            Label("say:");
            foreach (var (name, pool) in Pools) Button(name, () => PartyShare.Say(_d.Refs, pool.Next()));
            EndRow();
            Label("party games (modded cats with triggers on): " + (_d.Party?.Status ?? "-"));
            BeginRow();
            Button("hot potato", () => { _d.Party?.StartPotato(); Flash(_d.Party?.Status); });
            Button("cat fight", () => { _d.Party?.StartFight(); Flash(_d.Party?.Status); });
            Button("hivemind", () =>
            {
                var ev = _d.Party?.StartHive(autonomous: false);
                if (ev != null) _d.Takeover.RunNow(ev.Spec.Name);
                Flash(_d.Party?.Status);
            });
            EndRow();
            Label("possession cues:");
            CueButtons(cue => _d.Link.Send(cue));
            Label("trigger an event:");
            BeginRow();
            int n = 0;
            foreach (var ev in Filtered(5))
            {
                string name = ev.Spec.Name;
                Button(name, () => { _d.Link.SendTrigger(name, _target); Flash(_d.Link.LastSend); });
                if (++n % 3 == 0) { EndRow(); BeginRow(); }
            }
            EndRow();
        }

        private void DrawSimulate()
        {
            Label("Pretend a modded friend (id 1) sent this: the real receive path and limits.");
            Label("last trigger: " + _d.Link.LastTrigger);
            Label("cues:");
            CueButtons(cue => _d.Link.SimulateReceive(PartyProtocol.Encode(cue)));
            Label("triggers:");
            BeginRow();
            int n = 0;
            foreach (var ev in Filtered(5))
            {
                string name = ev.Spec.Name;
                Button(name, () => { _d.Link.SimulateReceive(PartyProtocol.EncodeTrigger(name, 0)); Flash(_d.Link.LastTrigger); });
                if (++n % 3 == 0) { EndRow(); BeginRow(); }
            }
            EndRow();
        }

        private void CueButtons(Action<ModCue> act)
        {
            BeginRow();
            int n = 0;
            foreach (ModCue cue in Enum.GetValues(typeof(ModCue)))
            {
                var c = cue;
                Button(c.ToString(), () => act(c));
                if (++n % 4 == 0) { EndRow(); BeginRow(); }
            }
            EndRow();
        }
    }
}
#endif
