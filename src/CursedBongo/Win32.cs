using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace CursedBongo
{
    /// <summary>Global hotkey and cursor reads that work while Bongo Cat is not focused.</summary>
    public static class Win32
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct POINT { public int X, Y; }

        [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int vKey);
        [DllImport("user32.dll")] private static extern bool GetCursorPos(out POINT p);
        [DllImport("user32.dll")] private static extern bool ScreenToClient(IntPtr hWnd, ref POINT p);
        [DllImport("user32.dll")] private static extern IntPtr GetActiveWindow();
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr FindWindow(string cls, string title);
        [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindowsProc cb, IntPtr lParam);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hWnd);
        [DllImport("kernel32.dll")] private static extern uint GetCurrentProcessId();
        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();

        private static IntPtr _hwnd;
        private static bool _warnedKey;
        private static IntPtr _lastFg;
        private static string _lastFgName;

        /// <summary>Process name of the focused window (e.g. "Discord"), or null.</summary>
        public static string ForegroundProcessName()
        {
            try
            {
                var fg = GetForegroundWindow();
                if (fg == _lastFg) return _lastFgName;
                _lastFg = fg;
                GetWindowThreadProcessId(fg, out uint pid);
                _lastFgName = System.Diagnostics.Process.GetProcessById((int)pid).ProcessName;
            }
            catch { _lastFgName = null; }
            return _lastFgName;
        }

        public static bool IsKeyDown(KeyCode key)
        {
            int vk = ToVirtualKey(key);
            if (vk == 0)
            {
                if (!_warnedKey) { Plugin.Log.LogWarning($"CursedBongo: hotkey {key} not supported, use F1-F12 or A-Z"); _warnedKey = true; }
                return false;
            }
            return (GetAsyncKeyState(vk) & 0x8000) != 0;
        }

        /// <summary>Every key the hotkey settings accept, in menu order.</summary>
        public static readonly KeyCode[] SupportedKeys = BuildSupported();

        private static KeyCode[] BuildSupported()
        {
            var list = new System.Collections.Generic.List<KeyCode>();
            for (var k = KeyCode.F1; k <= KeyCode.F12; k++) list.Add(k);
            for (var k = KeyCode.A; k <= KeyCode.Z; k++) list.Add(k);
            return list.ToArray();
        }

        public static bool IsVkDown(int vk) => (GetAsyncKeyState(vk) & 0x8000) != 0;

        public static int ToVirtualKey(KeyCode key)
        {
            if (key >= KeyCode.F1 && key <= KeyCode.F12) return 0x70 + (key - KeyCode.F1);
            if (key >= KeyCode.A && key <= KeyCode.Z) return 0x41 + (key - KeyCode.A);
            return 0;
        }

        /// <summary>Cursor in Unity screen pixels (origin bottom-left of the game window).</summary>
        public static Vector2 CursorUnityPos()
        {
            if (!GetCursorPos(out var p)) return Input.mousePosition;
            var hwnd = MainWindow();
            if (hwnd == IntPtr.Zero || !ScreenToClient(hwnd, ref p)) return Input.mousePosition;
            return new Vector2(p.X, Screen.height - p.Y);
        }

        public static IntPtr MainWindow()
        {
            if (_hwnd != IntPtr.Zero) return _hwnd;
            uint me = GetCurrentProcessId();
            EnumWindows((h, _) =>
            {
                GetWindowThreadProcessId(h, out uint pid);
                if (pid == me && IsWindowVisible(h)) { _hwnd = h; return false; }
                return true;
            }, IntPtr.Zero);
            return _hwnd;
        }
    }
}
