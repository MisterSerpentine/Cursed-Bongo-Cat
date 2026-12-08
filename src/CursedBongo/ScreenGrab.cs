using System;
using System.Runtime.InteropServices;
using CursedBongo.Core;
using UnityEngine;
using UnityEngine.UI;

namespace CursedBongo
{
    /// <summary>
    /// Snapshots part of the desktop into a texture for the screen effects. The pixels stay in memory, are never
    /// saved or sent anywhere, the copy buffer is wiped right away, and the texture is destroyed when the
    /// effect's fakes are cleared.
    /// </summary>
    public static class ScreenGrab
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct BITMAPINFOHEADER
        {
            public uint biSize; public int biWidth, biHeight; public ushort biPlanes, biBitCount;
            public uint biCompression, biSizeImage; public int biXPelsPerMeter, biYPelsPerMeter; public uint biClrUsed, biClrImportant;
        }

        [DllImport("user32.dll")] private static extern IntPtr GetDC(IntPtr h);
        [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr h, IntPtr dc);
        [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")] private static extern bool DeleteDC(IntPtr dc);
        [DllImport("gdi32.dll")] private static extern IntPtr CreateDIBSection(IntPtr dc, ref BITMAPINFOHEADER bmi, uint usage, out IntPtr bits, IntPtr section, uint offset);
        [DllImport("gdi32.dll")] private static extern IntPtr SelectObject(IntPtr dc, IntPtr obj);
        [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr obj);
        [DllImport("gdi32.dll")] private static extern bool BitBlt(IntPtr dst, int x, int y, int w, int h, IntPtr src, int sx, int sy, uint rop);

        private const uint SRCCOPY = 0x00CC0020;
        private static byte[] _buffer;

        /// <summary>Desktop pixels of r (desktop coordinates) as a texture, or null if capture failed.</summary>
        public static Texture2D Capture(IntRect r)
        {
            int w = r.Width, h = r.Height;
            if (w <= 0 || h <= 0) return null;
            IntPtr screen = IntPtr.Zero, mem = IntPtr.Zero, bmp = IntPtr.Zero, old = IntPtr.Zero;
            try
            {
                screen = GetDC(IntPtr.Zero);
                mem = CreateCompatibleDC(screen);
                // Positive height = bottom-up rows, which is exactly Unity's texture row order.
                var bi = new BITMAPINFOHEADER { biSize = (uint)Marshal.SizeOf(typeof(BITMAPINFOHEADER)), biWidth = w, biHeight = h, biPlanes = 1, biBitCount = 32 };
                bmp = CreateDIBSection(mem, ref bi, 0, out IntPtr bits, IntPtr.Zero, 0);
                if (bmp == IntPtr.Zero || bits == IntPtr.Zero) return null;
                old = SelectObject(mem, bmp);
                if (!BitBlt(mem, 0, 0, w, h, screen, r.Left, r.Top, SRCCOPY)) return null;

                int n = w * h * 4;
                if (_buffer == null || _buffer.Length != n) _buffer = new byte[n]; // reused: these are ~9 MB per monitor
                Marshal.Copy(bits, _buffer, 0, n);
                for (int i = 3; i < n; i += 4) _buffer[i] = 255; // GDI leaves alpha undefined
                var tex = new Texture2D(w, h, TextureFormat.BGRA32, false);
                tex.LoadRawTextureData(_buffer);
                Array.Clear(_buffer, 0, n); // don't keep desktop pixels around in the reused buffer
                tex.Apply(false, true); // upload and drop the CPU copy
                return tex;
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning($"screengrab: capture failed: {e.Message}");
                return null;
            }
            finally
            {
                if (old != IntPtr.Zero) SelectObject(mem, old);
                if (bmp != IntPtr.Zero) DeleteObject(bmp);
                if (mem != IntPtr.Zero) DeleteDC(mem);
                if (screen != IntPtr.Zero) ReleaseDC(IntPtr.Zero, screen);
            }
        }

        /// <summary>Shows the uv part of tex at a Unity rect on the fakes canvas.</summary>
        public static RawImage Show(Fakes f, Texture2D tex, Rect unityRect, Rect uv)
        {
            var rt = f.Panel(unityRect.center, unityRect.size, Color.white);
            UnityEngine.Object.DestroyImmediate(rt.GetComponent<Image>());
            var img = rt.gameObject.AddComponent<RawImage>();
            img.texture = tex;
            img.uvRect = uv;
            img.raycastTarget = false;
            return img;
        }
    }
}
