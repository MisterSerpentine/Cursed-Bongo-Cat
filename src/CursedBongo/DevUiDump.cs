#if DEBUG
using System.IO;
using System.Linq;
using System.Text;
using BepInEx;
using BongoCat;
using TMPro;
using UnityEngine;

namespace CursedBongo
{
    /// <summary>Dev-only: dumps the settings UI hierarchy to BepInEx\ui-dump.txt.</summary>
    public static class DevUiDump
    {
        public static void Dump()
        {
            var sb = new StringBuilder();
            var sm = SettingsManager.Instance;
            if (!sm) { Plugin.Log.LogWarning("dump: no SettingsManager"); return; }
            Transform root = sm.Snapping ? sm.Snapping.transform : sm.transform;
            while (root.parent) root = root.parent;
            sb.AppendLine($"SettingsManager at {Path(sm.transform)}");
            sb.AppendLine($"Snapping toggle at {Path(sm.Snapping.transform)}");
            foreach (var tabs in Object.FindObjectsByType<Tabs>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                sb.AppendLine($"Tabs at {Path(tabs.transform)}");
            var view = Object.FindObjectsByType<Tabs>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .FirstOrDefault(x => x.name == "TabButtons" && x.transform.parent && x.transform.parent.name == "SettingsView");
            Walk(view ? view.transform.parent : root, 0, sb);
            File.WriteAllText(System.IO.Path.Combine(Paths.BepInExRootPath, "ui-dump.txt"), sb.ToString());
            Plugin.Log.LogInfo("dump: wrote ui-dump.txt");
        }

        /// <summary>Saves the game's backbuffer (overlay UI included) to BepInEx/shot.png.</summary>
        public static System.Collections.IEnumerator Shot()
        {
            OnDemandRenderHelper.Instance?.ResumeRendering();
            yield return null;
            yield return null;
            yield return new WaitForEndOfFrame();
            var tex = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, Screen.width, Screen.height), 0, 0);
            tex.Apply();
            File.WriteAllBytes(System.IO.Path.Combine(Paths.BepInExRootPath, "shot.png"), tex.EncodeToPNG());
            Object.Destroy(tex);
            OnDemandRenderHelper.Instance?.TryPauseRendering();
            Plugin.Log.LogInfo("dbg: wrote shot.png");
        }

        public static void Scroll(float y)
        {
            foreach (var s in Object.FindObjectsByType<UnityEngine.UI.ScrollRect>(FindObjectsSortMode.None))
                if (s.name == "ScrollView" && s.transform.parent && s.transform.parent.name == "SettingsView") s.verticalNormalizedPosition = y;
        }

        public static void Click(string row)
        {
            foreach (var b in Object.FindObjectsByType<UnityEngine.UI.Button>(FindObjectsSortMode.None))
                if (b.name == row && b.transform.parent && b.transform.parent.name == "Cursed") { b.onClick.Invoke(); Plugin.Log.LogInfo($"dbg: clicked {row}"); return; }
            Plugin.Log.LogWarning($"dbg: no row {row}");
        }

        public static void OpenSettingsTab(int index)
        {
            var view = Object.FindObjectsByType<Tabs>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .FirstOrDefault(x => x.name == "TabButtons" && x.transform.parent && x.transform.parent.name == "SettingsView");
            if (view) view.NavigateTo(index);
        }

        private static string Path(Transform t) => t.parent ? Path(t.parent) + "/" + t.name : t.name;

        private static void Walk(Transform t, int depth, StringBuilder sb)
        {
            if (depth > 30) return;
            var comps = t.GetComponents<Component>().Where(c => c && !(c is Transform)).Select(c => c.GetType().Name);
            var rt = t as RectTransform;
            string size = rt ? $" {rt.rect.width:0}x{rt.rect.height:0}" : "";
            var txt = t.GetComponent<TMP_Text>();
            string text = txt ? $" \"{txt.text.Replace("\n", " ")}\"" : "";
            sb.AppendLine($"{new string(' ', depth * 2)}{t.name}{(t.gameObject.activeSelf ? "" : " (off)")}{size} [{string.Join(",", comps)}]{text}");
            foreach (Transform c in t) Walk(c, depth + 1, sb);
        }
    }
}
#endif
