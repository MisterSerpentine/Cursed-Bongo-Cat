#if DEBUG
using System.IO;
using BepInEx;

namespace CursedBongo
{
    /// <summary>Dev-only (Debug builds): reads and deletes BepInEx\cursed-debug.txt so tests can drive the mod without keystrokes.</summary>
    public static class DebugCommands
    {
        private static readonly string PathTxt = Path.Combine(Paths.BepInExRootPath, "cursed-debug.txt");

        public static string Take()
        {
            try
            {
                if (!File.Exists(PathTxt)) return null;
                string cmd = File.ReadAllText(PathTxt).Trim();
                File.Delete(PathTxt);
                Plugin.Log.LogInfo($"dbg: command '{cmd}'");
                return cmd;
            }
            catch { return null; }
        }
    }
}
#endif
