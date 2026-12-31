using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;

namespace SolDisplay.Engine
{
    public sealed class DisplayTarget
    {
        public long Adapter;
        public uint TargetId;
        public string AdapterPath, MonitorName, SourceName;
        public uint Technology, StatusFlags;
        public bool Available, Active;
        /// <summary>The graphics driver can light this output with no monitor attached.</summary>
        public bool Forcible { get { return (StatusFlags & 2) != 0; } }

        public override string ToString()
        {
            return string.Format("{0:X}:{1} {2} tech={3} available={4} active={5} forcible={6} flags=0x{7:X} {8} [{9}]",
                Adapter, TargetId, SourceName, (int)Technology, Available, Active, Forcible, StatusFlags, MonitorName, AdapterPath);
        }
    }

    /// <summary>Reads the Windows display topology through the documented CCD API. Changes nothing.</summary>
    public static class DisplayTopology
    {
        private const uint Supplied = 0x20, Validate = 0x40, Apply = 0x80, SaveToDatabase = 0x200, AllowChanges = 0x400;
        private const uint DatabaseCurrent = 4;
        [StructLayout(LayoutKind.Sequential, Pack = 4)]
        internal struct Path
        {
            public long SourceAdapter; public uint SourceId, SourceMode, SourceStatus;
            public long TargetAdapter; public uint TargetId, TargetMode, Technology, Rotation, Scaling;
            public uint RefreshNum, RefreshDen, ScanLine; public int TargetAvailable; public uint TargetStatus;
            public uint Flags;
        }

        [StructLayout(LayoutKind.Sequential, Pack = 4, Size = 64)]
        internal struct Mode { public uint Type, Id; public long Adapter; public uint Width, Height, Format; public int X, Y; }

        [StructLayout(LayoutKind.Sequential, Pack = 4, CharSet = CharSet.Unicode)]
        private struct TargetName
        {
            public uint Type, Size; public long Adapter; public uint Id;
            public uint Flags, Technology; public ushort Manufacturer, Product; public uint Connector;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string Friendly;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DevicePath;
        }

        [StructLayout(LayoutKind.Sequential, Pack = 4, CharSet = CharSet.Unicode)]
        private struct SourceNameInfo
        {
            public uint Type, Size; public long Adapter; public uint Id;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Gdi;
        }

        [StructLayout(LayoutKind.Sequential, Pack = 4, CharSet = CharSet.Unicode)]
        private struct AdapterNameInfo
        {
            public uint Type, Size; public long Adapter; public uint Id;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DevicePath;
        }

        [DllImport("user32.dll")] private static extern int GetDisplayConfigBufferSizes(uint flags, out uint paths, out uint modes);
        [DllImport("user32.dll")]
        private static extern int QueryDisplayConfig(uint flags, ref uint paths, [Out] Path[] p, ref uint modes, [Out] Mode[] m, IntPtr topology);
        [DllImport("user32.dll")]
        private static extern int QueryDisplayConfig(uint flags, ref uint paths, [Out] Path[] p, ref uint modes, [Out] Mode[] m, out int topology);
        [DllImport("user32.dll")] private static extern int DisplayConfigGetDeviceInfo(ref TargetName info);
        [DllImport("user32.dll")] private static extern int DisplayConfigGetDeviceInfo(ref SourceNameInfo info);
        [DllImport("user32.dll")] private static extern int DisplayConfigGetDeviceInfo(ref AdapterNameInfo info);
        [DllImport("user32.dll")]
        private static extern int SetDisplayConfig(uint pathCount, Path[] paths, uint modeCount, Mode[] modes, uint flags);

        internal static Path[] Query(uint flags, out Mode[] modes)
        {
            while (true)
            {
                uint np, nm;
                Win32(GetDisplayConfigBufferSizes(flags, out np, out nm), "GetDisplayConfigBufferSizes");
                var paths = new Path[np];
                modes = new Mode[nm];
                int e;
                if (flags == DatabaseCurrent)
                {
                    int topology;
                    e = QueryDisplayConfig(flags, ref np, paths, ref nm, modes, out topology);
                }
                else e = QueryDisplayConfig(flags, ref np, paths, ref nm, modes, IntPtr.Zero);
                if (e == 122) continue; // topology changed between the two calls
                Win32(e, "QueryDisplayConfig");
                Array.Resize(ref paths, (int)np);
                Array.Resize(ref modes, (int)nm);
                return paths;
            }
        }

        private static void Win32(int error, string what)
        {
            if (error != 0) throw new EngineException(what, unchecked((int)0x80070000) | error);
        }

        private static bool IsTarget(Path path, DisplayTarget target)
        {
            return path.TargetAdapter == target.Adapter && path.TargetId == target.TargetId;
        }

        public static bool IsIndependent(DisplayTarget target)
        {
            Mode[] modes;
            var active = Query(2, out modes);
            var path = active.FirstOrDefault(p => IsTarget(p, target));
            return (path.Flags & 1) != 0 && active.Count(p =>
                p.SourceAdapter == path.SourceAdapter && p.SourceId == path.SourceId) == 1;
        }

        /// <summary>True when Windows would bring this output back by itself, for example after a restart.</summary>
        public static bool IsActiveInSavedLayout(DisplayTarget target)
        {
            Mode[] modes;
            return Query(DatabaseCurrent, out modes).Any(p => IsTarget(p, target) && (p.Flags & 1) != 0);
        }

        internal static void Attach(DisplayTarget target, int width, int height)
        {
            Mode[] modes, ignored;
            var active = Query(2, out modes).ToList();
            if (active.Any(p => IsTarget(p, target)))
            {
                if (!IsIndependent(target)) throw new InvalidOperationException("Display is cloned");
                return;
            }

            var candidates = Query(1, out ignored).Where(p => IsTarget(p, target) && p.TargetAvailable != 0 &&
                !active.Any(a => a.SourceAdapter == p.SourceAdapter && a.SourceId == p.SourceId));
            var candidate = candidates.FirstOrDefault();
            if (candidate.TargetAvailable == 0)
                throw new InvalidOperationException("No independent display source is available");

            int right = modes.Where(m => m.Type == 1).Max(m => m.X + (int)m.Width);
            candidate.Flags = 1;
            candidate.SourceMode = (uint)modes.Length;
            candidate.TargetMode = uint.MaxValue;
            active.Add(candidate);
            Array.Resize(ref modes, modes.Length + 1);
            modes[modes.Length - 1] = new Mode
            {
                Type = 1, Id = candidate.SourceId, Adapter = candidate.SourceAdapter,
                Width = (uint)width, Height = (uint)height, Format = 4, X = right, Y = 0
            };
            ApplyPaths(active.ToArray(), modes, "Attach independent display", 0);
        }

        internal static void Detach(DisplayTarget target)
        {
            Mode[] modes;
            var active = Query(2, out modes);
            var keep = active.Where(p => !IsTarget(p, target)).ToArray();
            if (keep.Length == active.Length) return;
            if (keep.Length == 0) throw new InvalidOperationException("Cannot detach the last active display");
            // Saved, so Windows does not bring the unused monitor back after a restart.
            ApplyPaths(keep, modes, "Detach independent display", SaveToDatabase);
        }

        private static void ApplyPaths(Path[] paths, Mode[] modes, string operation, uint extra)
        {
            Win32(SetDisplayConfig((uint)paths.Length, paths, (uint)modes.Length, modes, Supplied | Validate | AllowChanges), operation + " (validate)");
            Win32(SetDisplayConfig((uint)paths.Length, paths, (uint)modes.Length, modes, Supplied | Apply | AllowChanges | extra), operation);
        }

        /// <summary>Lists every output of every graphics adapter, connected or not.</summary>
        public static List<DisplayTarget> List()
        {
            Mode[] modes;
            var found = new Dictionary<string, DisplayTarget>();
            foreach (Path p in Query(1, out modes))
            {
                string key = p.TargetAdapter + ":" + p.TargetId;
                bool active = (p.Flags & 1) != 0;
                DisplayTarget t;
                if (!found.TryGetValue(key, out t))
                {
                    t = new DisplayTarget { Adapter = p.TargetAdapter, TargetId = p.TargetId };
                    found[key] = t;
                    var tn = new TargetName { Type = 2, Size = (uint)Marshal.SizeOf(typeof(TargetName)), Adapter = p.TargetAdapter, Id = p.TargetId };
                    if (DisplayConfigGetDeviceInfo(ref tn) == 0) t.MonitorName = tn.Friendly;
                    var an = new AdapterNameInfo { Type = 4, Size = (uint)Marshal.SizeOf(typeof(AdapterNameInfo)), Adapter = p.TargetAdapter };
                    if (DisplayConfigGetDeviceInfo(ref an) == 0) t.AdapterPath = an.DevicePath;
                }
                t.Technology = p.Technology;
                t.Available |= p.TargetAvailable != 0;
                t.StatusFlags |= p.TargetStatus;
                if (active)
                {
                    t.Active = true;
                    var sn = new SourceNameInfo { Type = 1, Size = (uint)Marshal.SizeOf(typeof(SourceNameInfo)), Adapter = p.SourceAdapter, Id = p.SourceId };
                    if (DisplayConfigGetDeviceInfo(ref sn) == 0) t.SourceName = sn.Gdi;
                }
            }
            return new List<DisplayTarget>(found.Values);
        }
    }
}
