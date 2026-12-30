using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;

namespace SolDisplay.Engine
{
    /// <summary>Copies one display with GDI. Slower than duplication but works with every graphics driver.</summary>
    internal sealed class GdiCapture : IDisposable
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct BitmapInfo
        {
            public int Size, Width, Height;
            public short Planes, Bits;
            public int Compression, ImageSize, XPels, YPels, Used, Important, Color;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct CursorInfo { public int Size, Flags; public IntPtr Cursor; public int X, Y; }

        [StructLayout(LayoutKind.Sequential)]
        private struct IconInfo { public int IsIcon, HotX, HotY; public IntPtr Mask, Color; }

        [DllImport("gdi32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr CreateDCW(string driver, string device, IntPtr port, IntPtr mode);
        [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")] private static extern bool DeleteDC(IntPtr dc);
        [DllImport("gdi32.dll")] private static extern IntPtr CreateDIBSection(IntPtr dc, ref BitmapInfo info, uint usage, out IntPtr bits, IntPtr section, uint offset);
        [DllImport("gdi32.dll")] private static extern IntPtr SelectObject(IntPtr dc, IntPtr obj);
        [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr obj);
        [DllImport("gdi32.dll", SetLastError = true)] private static extern bool BitBlt(IntPtr dst, int x, int y, int w, int h, IntPtr src, int sx, int sy, uint op);
        [DllImport("gdi32.dll")] private static extern bool GdiFlush();
        [DllImport("user32.dll")] private static extern bool GetCursorInfo(ref CursorInfo info);
        [DllImport("user32.dll")] private static extern bool GetIconInfo(IntPtr icon, out IconInfo info);
        [DllImport("user32.dll")] private static extern bool DrawIconEx(IntPtr dc, int x, int y, IntPtr icon, int w, int h, uint step, IntPtr brush, uint flags);
        [DllImport("msvcrt.dll", CallingConvention = CallingConvention.Cdecl)] private static extern int memcmp(IntPtr a, IntPtr b, UIntPtr n);

        private readonly DisplayOutput display;
        private readonly Stopwatch clock = Stopwatch.StartNew();
        private IntPtr screen;
        private readonly IntPtr[] dc = new IntPtr[2], bitmap = new IntPtr[2], old = new IntPtr[2], bits = new IntPtr[2];
        private int current;
        private bool first = true;
        private double next;

        public IntPtr Pixels { get { return bits[current]; } }

        public GdiCapture(DisplayOutput output)
        {
            display = output;
            screen = CreateDCW(null, output.DeviceName, IntPtr.Zero, IntPtr.Zero);
            if (screen == IntPtr.Zero) throw new InvalidOperationException("Display is not available");
            var info = new BitmapInfo { Size = 40, Width = output.Width, Height = -output.Height, Planes = 1, Bits = 32 };
            for (int i = 0; i < 2; i++)
            {
                dc[i] = CreateCompatibleDC(screen);
                bitmap[i] = CreateDIBSection(screen, ref info, 0, out bits[i], IntPtr.Zero, 0);
                if (bitmap[i] == IntPtr.Zero) { Dispose(); throw new OutOfMemoryException("Capture buffer"); }
                old[i] = SelectObject(dc[i], bitmap[i]);
            }
        }

        /// <summary>Returns true when the picture differs from the previous one.</summary>
        public bool TryGrab(uint timeoutMs)
        {
            double end = clock.Elapsed.TotalMilliseconds + timeoutMs;
            do
            {
                double now = clock.Elapsed.TotalMilliseconds;
                double wait = next - now;
                if (wait > 1) Thread.Sleep((int)Math.Min(wait, timeoutMs));
                next = Math.Max(next + 16.666, clock.Elapsed.TotalMilliseconds);
                int i = 1 - current;
                // Failure means the display vanished or the secure desktop is showing: recreate the capture.
                if (!BitBlt(dc[i], 0, 0, display.Width, display.Height, screen, 0, 0, 0x00CC0020))
                    throw new EngineException("BitBlt", unchecked((int)0x80070000) | Marshal.GetLastWin32Error());
                DrawCursor(dc[i]);
                GdiFlush();
                bool changed = first || memcmp(bits[0], bits[1], new UIntPtr((uint)(display.Width * display.Height * 4))) != 0;
                if (changed) { current = i; first = false; return true; }
            } while (clock.Elapsed.TotalMilliseconds < end);
            return false;
        }

        private void DrawCursor(IntPtr target)
        {
            var c = new CursorInfo { Size = Marshal.SizeOf(typeof(CursorInfo)) };
            if (!GetCursorInfo(ref c) || c.Flags != 1) return;
            int x = c.X - display.Left, y = c.Y - display.Top;
            if (x < -64 || y < -64 || x >= display.Width + 64 || y >= display.Height + 64) return;
            IconInfo info;
            if (!GetIconInfo(c.Cursor, out info)) return;
            DrawIconEx(target, x - info.HotX, y - info.HotY, c.Cursor, 0, 0, 0, IntPtr.Zero, 3);
            if (info.Mask != IntPtr.Zero) DeleteObject(info.Mask);
            if (info.Color != IntPtr.Zero) DeleteObject(info.Color);
        }

        public void Dispose()
        {
            for (int i = 0; i < 2; i++)
            {
                if (dc[i] != IntPtr.Zero) { SelectObject(dc[i], old[i]); DeleteDC(dc[i]); dc[i] = IntPtr.Zero; }
                if (bitmap[i] != IntPtr.Zero) { DeleteObject(bitmap[i]); bitmap[i] = IntPtr.Zero; }
            }
            if (screen != IntPtr.Zero) { DeleteDC(screen); screen = IntPtr.Zero; }
        }
    }
}
