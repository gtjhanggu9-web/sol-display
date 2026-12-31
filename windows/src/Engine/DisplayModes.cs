using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace SolDisplay.Engine
{
    public sealed class DisplayModeInfo
    {
        public int Width, Height, Frequency;
        public override string ToString() { return Width + "x" + Height + "@" + Frequency + "Hz"; }
    }

    /// <summary>Lists supported modes and safely changes/restores resolution on an extended monitor.</summary>
    public static class DisplayModes
    {
        private const int EnumCurrentSettings = -1;
        private const uint CdsTest = 0x00000002;
        private const uint DmPelsWidth = 0x00080000;
        private const uint DmPelsHeight = 0x00100000;
        private const uint DmDisplayFrequency = 0x00400000;

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct DevMode
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string DeviceName;
            public ushort SpecVersion, DriverVersion, Size, DriverExtra;
            public uint Fields;
            public int PosX, PosY;
            public uint DisplayOrientation, DisplayFixedOutput;
            public short Color, Duplex, YResolution, TTOption, Collate;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string FormName;
            public ushort LogPixels;
            public uint BitsPerPel, PelsWidth, PelsHeight, DisplayFlags, DisplayFrequency;
            public uint IcmMethod, IcmIntent, MediaType, DitherType, Reserved1, Reserved2, PanningWidth, PanningHeight;
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern bool EnumDisplaySettingsW(string deviceName, int modeNum, ref DevMode devMode);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int ChangeDisplaySettingsExW(string deviceName, ref DevMode devMode, IntPtr hwnd, uint flags, IntPtr lParam);

        public static DisplayModeInfo GetCurrent(string deviceName)
        {
            var dm = new DevMode { Size = (ushort)Marshal.SizeOf(typeof(DevMode)) };
            if (!EnumDisplaySettingsW(deviceName, EnumCurrentSettings, ref dm)) return null;
            return new DisplayModeInfo { Width = (int)dm.PelsWidth, Height = (int)dm.PelsHeight, Frequency = (int)dm.DisplayFrequency };
        }

        public static List<DisplayModeInfo> ListSupported(string deviceName)
        {
            var list = new List<DisplayModeInfo>();
            var seen = new HashSet<string>();
            var dm = new DevMode { Size = (ushort)Marshal.SizeOf(typeof(DevMode)) };
            for (int i = 0; EnumDisplaySettingsW(deviceName, i, ref dm); i++)
            {
                if (dm.BitsPerPel < 32 || dm.PelsWidth < 800 || dm.PelsHeight < 600) continue;
                int hz = (int)dm.DisplayFrequency;
                if (hz < 30 || hz > 120) continue;
                string key = dm.PelsWidth + "x" + dm.PelsHeight + "@" + hz;
                if (seen.Add(key))
                    list.Add(new DisplayModeInfo { Width = (int)dm.PelsWidth, Height = (int)dm.PelsHeight, Frequency = hz });
            }
            list.Sort(delegate(DisplayModeInfo a, DisplayModeInfo b)
            {
                int c = (b.Width * b.Height).CompareTo(a.Width * a.Height);
                return c != 0 ? c : b.Frequency.CompareTo(a.Frequency);
            });
            return list;
        }

        /// <summary>Validates and applies a resolution if supported by the display driver.</summary>
        public static bool TryApply(string deviceName, int width, int height, int frequency)
        {
            var dm = new DevMode { Size = (ushort)Marshal.SizeOf(typeof(DevMode)) };
            if (!EnumDisplaySettingsW(deviceName, EnumCurrentSettings, ref dm)) return false;
            dm.PelsWidth = (uint)width;
            dm.PelsHeight = (uint)height;
            dm.Fields = DmPelsWidth | DmPelsHeight;
            if (frequency >= 30)
            {
                dm.DisplayFrequency = (uint)frequency;
                dm.Fields |= DmDisplayFrequency;
            }
            if (ChangeDisplaySettingsExW(deviceName, ref dm, IntPtr.Zero, CdsTest, IntPtr.Zero) != 0)
                return false;
            // Temporary change: the monitor only exists for the session, and Windows refuses to store modes for it.
            return ChangeDisplaySettingsExW(deviceName, ref dm, IntPtr.Zero, 0, IntPtr.Zero) == 0;
        }
    }
}
