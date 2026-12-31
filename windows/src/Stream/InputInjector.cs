using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using SolDisplay.Engine;

namespace SolDisplay.Streaming
{
    /// <summary>Turns validated phone input into Windows mouse and keyboard events on one display.</summary>
    public sealed class InputInjector
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct MouseInput { public int X, Y, Data; public uint Flags, Time; public IntPtr Extra; }
        [StructLayout(LayoutKind.Sequential)]
        private struct KeyInput { public ushort Vk, Scan; public uint Flags, Time; public IntPtr Extra; }
        [StructLayout(LayoutKind.Explicit)]
        private struct Union { [FieldOffset(0)] public MouseInput Mouse; [FieldOffset(0)] public KeyInput Key; }
        [StructLayout(LayoutKind.Sequential)]
        private struct Input { public uint Type; public Union U; }

        [DllImport("user32.dll", SetLastError = true)]
        private static extern uint SendInput(uint count, Input[] inputs, int size);
        [DllImport("user32.dll")]
        private static extern int GetSystemMetrics(int index);

        private DisplayOutput display;
        private readonly HashSet<ushort> keysDown = new HashSet<ushort>();
        private readonly HashSet<int> buttonsDown = new HashSet<int>();
        private static readonly uint[] Down = { 0x0002, 0x0008, 0x0020 };
        private static readonly uint[] Up = { 0x0004, 0x0010, 0x0040 };

        public InputInjector(DisplayOutput display) { this.display = display; }
        public void UpdateDisplay(DisplayOutput output) { display = output; }

        private static double Number(Dictionary<string, object> m, string key, double min, double max)
        {
            object v;
            if (!m.TryGetValue(key, out v) || !(v is int || v is decimal || v is double || v is long))
                throw new InvalidDataException("Invalid " + key);
            double d = Convert.ToDouble(v);
            if (double.IsNaN(d) || d < min || d > max) throw new InvalidDataException("Invalid " + key);
            return d;
        }

        /// <summary>Maps 0..1 display coordinates to SendInput's 0..65535 virtual-desktop space.</summary>
        public static void Map(DisplayOutput d, double x, double y, int vx, int vy, int vw, int vh, out int ax, out int ay)
        {
            double px = d.Left + Math.Min(d.Width - 1, Math.Floor(x * d.Width));
            double py = d.Top + Math.Min(d.Height - 1, Math.Floor(y * d.Height));
            ax = (int)Math.Ceiling((px - vx) * 65536.0 / vw);
            ay = (int)Math.Ceiling((py - vy) * 65536.0 / vh);
        }

        public void Handle(Dictionary<string, object> m)
        {
            object kind;
            m.TryGetValue("k", out kind);
            switch (kind as string)
            {
                case "move": Move(m); break;
                case "rel":
                    Mouse((int)Number(m, "dx", -4000, 4000), (int)Number(m, "dy", -4000, 4000), 0, 0x0001);
                    break;
                case "down":
                case "up":
                    int b = (int)Number(m, "b", 0, 2);
                    bool down = (string)kind == "down";
                    if (!down && !buttonsDown.Contains(b)) break;
                    if (m.ContainsKey("x")) Move(m);
                    if (down) buttonsDown.Add(b); else buttonsDown.Remove(b);
                    Mouse(0, 0, 0, down ? Down[b] : Up[b]);
                    break;
                case "wheel":
                    int dy = (int)Number(m, "dy", -2400, 2400), dx = (int)Number(m, "dx", -2400, 2400);
                    if (dy != 0) Mouse(0, 0, dy, 0x0800);
                    if (dx != 0) Mouse(0, 0, dx, 0x1000);
                    break;
                case "key":
                    ushort vk = (ushort)Number(m, "vk", 1, 254);
                    object d;
                    bool press = m.TryGetValue("d", out d) && d is bool && (bool)d;
                    if (press) keysDown.Add(vk); else keysDown.Remove(vk);
                    Key(vk, 0, (press ? 0u : 2u) | (IsExtended(vk) ? 1u : 0u));
                    break;
                case "text":
                    object t;
                    string s = m.TryGetValue("s", out t) ? t as string : null;
                    if (string.IsNullOrEmpty(s) || s.Length > 512) throw new InvalidDataException("Invalid text");
                    foreach (char c in s)
                    {
                        if (c == '\n') { Key(13, 0, 0); Key(13, 0, 2); continue; }
                        Key(0, c, 4); Key(0, c, 6);
                    }
                    break;
                default: throw new InvalidDataException("Unknown input");
            }
        }

        private static bool IsExtended(ushort vk)
        {
            return (vk >= 0x21 && vk <= 0x28) || vk == 0x2D || vk == 0x2E || vk == 0x5B || vk == 0x5C || vk == 0xA3 || vk == 0xA5;
        }

        private void Move(Dictionary<string, object> m)
        {
            int ax, ay;
            Map(display, Number(m, "x", 0, 1), Number(m, "y", 0, 1), GetSystemMetrics(76), GetSystemMetrics(77),
                GetSystemMetrics(78), GetSystemMetrics(79), out ax, out ay);
            Mouse(ax, ay, 0, 0x0001 | 0x8000 | 0x4000);
        }

        private static void Mouse(int x, int y, int data, uint flags)
        {
            var i = new Input { Type = 0 };
            i.U.Mouse = new MouseInput { X = x, Y = y, Data = data, Flags = flags };
            SendInput(1, new[] { i }, Marshal.SizeOf(typeof(Input)));
        }

        private static void Key(ushort vk, ushort scan, uint flags)
        {
            var i = new Input { Type = 1 };
            i.U.Key = new KeyInput { Vk = vk, Scan = scan, Flags = flags };
            SendInput(1, new[] { i }, Marshal.SizeOf(typeof(Input)));
        }

        /// <summary>Releases anything still held, so a dropped connection cannot leave a key or button stuck.</summary>
        public void ReleaseAll()
        {
            foreach (ushort vk in keysDown) Key(vk, 0, 2u | (IsExtended(vk) ? 1u : 0u));
            foreach (int b in buttonsDown) Mouse(0, 0, 0, Up[b]);
            keysDown.Clear();
            buttonsDown.Clear();
        }
    }
}
