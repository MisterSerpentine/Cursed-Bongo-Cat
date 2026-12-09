using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CursedBongo
{
    /// <summary>A progress bar that lies.</summary>
    public sealed class FakeProgress
    {
        public RectTransform Root;
        public Image Fill;
        public TMP_Text Percent;

        public void Set(float t01)
        {
            t01 = Mathf.Clamp01(t01);
            if (Fill) Fill.rectTransform.anchorMax = new Vector2(t01, 1f);
            if (Percent) Percent.text = Mathf.RoundToInt(t01 * 100f) + "%";
        }
    }

    /// <summary>
    /// Drawn-only fakes (popups, progress bars, blue screens, a fake cursor) on the cat's own overlay canvas.
    /// Nothing here touches the real desktop; Clear() removes all of it.
    /// </summary>
    public sealed class Fakes
    {
        private readonly Canvas _canvas;
        private readonly TMP_FontAsset _font;
        private readonly List<Object> _made = new List<Object>();
        private Sprite _cursorSprite;

        public Fakes(GameRefs r)
        {
            var go = new GameObject("CursedFakes", typeof(RectTransform));
            Object.DontDestroyOnLoad(go);
            go.hideFlags = HideFlags.HideAndDontSave;
            go.layer = 5; // UI
            _canvas = go.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 32000;
            go.AddComponent<GraphicRaycaster>();
            _font = r.SpeechText ? r.SpeechText.font : TMP_Settings.defaultFontAsset;
        }

        public RectTransform CanvasRect => (RectTransform)_canvas.transform;

        private RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = 5;
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent ? parent : _canvas.transform, false);
            if (!parent)
            {
                // Anchor root-level fakes to the window's bottom-left, so a window resize (stretch/unstretch)
                // never re-lays them out: their world position stays their screen position.
                rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.zero;
                _made.Add(go);
            }
            return rt;
        }

        public TMP_Text Text(RectTransform parent, string s, float size, Color c, TextAlignmentOptions align = TextAlignmentOptions.Center)
        {
            var rt = NewRect("Text", parent);
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            // offsetMin/offsetMax setters are stripped: with stretched anchors, sizeDelta is the inset.
            rt.sizeDelta = new Vector2(-16f, -8f); rt.anchoredPosition = Vector2.zero;
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            if (_font) t.font = _font;
            t.text = s; t.fontSize = size; t.color = c; t.alignment = align;
            t.raycastTarget = false;
            return t;
        }

        /// <summary>A coloured rectangle centred at a Unity position. Root-level panels are tracked for Clear().</summary>
        public RectTransform Panel(Vector3 unityPos, Vector2 size, Color bg, RectTransform parent = null, bool raycast = false)
        {
            var rt = NewRect("Panel", parent);
            rt.sizeDelta = size;
            if (parent) rt.anchoredPosition = unityPos; else rt.position = unityPos;
            var img = rt.gameObject.AddComponent<Image>();
            img.color = bg;
            img.raycastTarget = raycast;
            return rt;
        }

        /// <summary>A fake Windows error dialog. The child named "Button" has a Button.</summary>
        public RectTransform ErrorPopup(string title, string body, string button, Vector3 at)
        {
            var root = Panel(at, new Vector2(460f, 190f), new Color(0.94f, 0.94f, 0.94f), raycast: true);
            var bar = Panel(new Vector2(0f, 78f), new Vector2(460f, 34f), new Color(0.15f, 0.35f, 0.75f), root);
            Text(bar, title, 18f, Color.white, TextAlignmentOptions.Left);
            var bodyRt = Panel(new Vector2(0f, 10f), new Vector2(440f, 90f), new Color(0, 0, 0, 0), root);
            Text(bodyRt, "<b>(X)</b>  " + body, 17f, Color.black, TextAlignmentOptions.Left);
            var btn = Panel(new Vector2(150f, -65f), new Vector2(110f, 36f), new Color(0.85f, 0.85f, 0.85f), root, raycast: true);
            btn.name = "Button";
            btn.gameObject.AddComponent<Button>();
            Text(btn, button, 17f, Color.black);
            return root;
        }

        /// <summary>
        /// A Windows-style window: title bar and a close button ("TitleBar/Close", has a Button). <paramref name="content"/>
        /// is the body under the title bar.
        /// </summary>
        public RectTransform Window(string title, Vector2 size, Vector3 at, Color body, out RectTransform content)
        {
            var root = Panel(at, size, body, raycast: true);
            const float bar = 34f;
            var titleBar = Panel(new Vector2(0f, size.y / 2f - bar / 2f), new Vector2(size.x, bar), new Color(1f, 1f, 1f), root);
            titleBar.name = "TitleBar";
            Text(titleBar, title, 16f, new Color(0.1f, 0.1f, 0.1f), TextAlignmentOptions.Left);
            var close = Panel(new Vector2(size.x / 2f - 23f, 0f), new Vector2(46f, bar), new Color(0.9f, 0.9f, 0.9f), titleBar, raycast: true);
            close.name = "Close";
            close.gameObject.AddComponent<Button>();
            Text(close, "X", 16f, new Color(0.15f, 0.15f, 0.15f));
            content = Panel(new Vector2(0f, -bar / 2f), new Vector2(size.x, size.y - bar), new Color(0, 0, 0, 0), root);
            return root;
        }

        /// <summary>A Windows notification card (360x96). Has a Button on the root.</summary>
        public RectTransform Toast(string title, string body, Vector3 at)
        {
            var root = Panel(at, new Vector2(360f, 96f), new Color(0.13f, 0.13f, 0.15f, 0.97f), raycast: true);
            root.gameObject.AddComponent<Button>();
            var head = Panel(new Vector2(0f, 26f), new Vector2(360f, 32f), new Color(0, 0, 0, 0), root);
            Text(head, "<b>" + title + "</b>", 16f, Color.white, TextAlignmentOptions.Left);
            var text = Panel(new Vector2(0f, -14f), new Vector2(360f, 56f), new Color(0, 0, 0, 0), root);
            Text(text, body, 14f, new Color(0.82f, 0.82f, 0.85f), TextAlignmentOptions.TopLeft);
            return root;
        }

        /// <summary>A ring of 8 fading dots. The caller spins it (rt.localRotation = Quaternion.Euler(0, 0, -300 * t)).</summary>
        public RectTransform Spinner(RectTransform parent, Vector2 at, float radius, Color c)
        {
            var ring = parent ? NewRect("Spinner", parent) : NewRect("Spinner", null);
            ring.sizeDelta = new Vector2(radius * 2f, radius * 2f);
            if (parent) ring.anchoredPosition = at; else ring.position = at;
            float dot = Mathf.Max(4f, radius * 0.35f);
            for (int i = 0; i < 8; i++)
            {
                float a = i * (float)System.Math.PI / 4f;
                var col = new Color(c.r, c.g, c.b, c.a * (1f - i / 9f));
                Panel(new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius, new Vector2(dot, dot), col, ring);
            }
            return ring;
        }

        /// <summary>Makes a fake clickable: adds (or reuses) a Button and makes its graphic a raycast target.</summary>
        public static Button OnClick(RectTransform rt, System.Action a)
        {
            var g = rt.GetComponent<Graphic>();
            if (g) g.raycastTarget = true;
            var b = rt.GetComponent<Button>();
            if (!b) b = rt.gameObject.AddComponent<Button>();
            b.onClick.AddListener(() => a());
            return b;
        }

        public FakeProgress Progress(string label, Vector3 at)
        {
            var p = new FakeProgress();
            p.Root = Panel(at, new Vector2(520f, 120f), new Color(0.12f, 0.12f, 0.12f, 0.95f));
            var labelRt = Panel(new Vector2(0f, 28f), new Vector2(500f, 40f), new Color(0, 0, 0, 0), p.Root);
            Text(labelRt, label, 18f, Color.white);
            var track = Panel(new Vector2(0f, -22f), new Vector2(480f, 26f), new Color(0.3f, 0.3f, 0.3f), p.Root);
            var fill = NewRect("Fill", track);
            fill.anchorMin = Vector2.zero; fill.anchorMax = new Vector2(0f, 1f);
            fill.sizeDelta = Vector2.zero; fill.anchoredPosition = Vector2.zero;
            p.Fill = fill.gameObject.AddComponent<Image>();
            p.Fill.color = new Color(0.2f, 0.8f, 0.3f);
            p.Fill.raycastTarget = false;
            p.Percent = Text(track, "0%", 16f, Color.white);
            p.Set(0f);
            return p;
        }

        /// <summary>A panel exactly covering a monitor (rect in Unity coordinates).</summary>
        public RectTransform FullScreen(Rect monitorUnityRect, Color bg) => Panel(monitorUnityRect.center, monitorUnityRect.size, bg);

        /// <summary>A white arrow cursor; its pivot is the tip.</summary>
        public RectTransform FakeCursor()
        {
            if (!_cursorSprite) _cursorSprite = MakeCursorSprite();
            var rt = NewRect("FakeCursor", null);
            rt.pivot = new Vector2(0f, 1f);
            rt.sizeDelta = new Vector2(24f, 36f);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = _cursorSprite;
            img.raycastTarget = false;
            return rt;
        }

        public void Track(Object o) => _made.Add(o);

        /// <summary>Draw fakes behind the game's own UI (so the live cat stays on top), or in front (default).</summary>
        public void SetBehindGame(bool behind) => _canvas.sortingOrder = behind ? -1000 : 32000;

        public void Clear()
        {
            SetBehindGame(false);
            foreach (var o in _made) if (o) Object.Destroy(o);
            _made.Clear();
        }

        private static Sprite MakeCursorSprite()
        {
            // Classic arrow, 12x19: '#' outline, '.' fill.
            string[] rows =
            {
                "#           ", "##          ", "#.#         ", "#..#        ", "#...#       ", "#....#      ",
                "#.....#     ", "#......#    ", "#.......#   ", "#........#  ", "#.........# ", "#......#####",
                "#...#..#    ", "#..# #..#   ", "#.#  #..#   ", "##    #..#  ", "#     #..#  ", "       #..# ", "        ##  ",
            };
            int w = 12, h = rows.Length;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    char ch = x < rows[y].Length ? rows[y][x] : ' ';
                    px[(h - 1 - y) * w + x] = ch == '#' ? new Color32(0, 0, 0, 255) : ch == '.' ? new Color32(255, 255, 255, 255) : new Color32(0, 0, 0, 0);
                }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0f, 1f), 1f);
        }
    }
}
