using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;

namespace SolDisplay.Engine
{
    /// <summary>
    /// Adds a real extra Windows monitor on an unused analog output, using the documented forced-output feature.
    /// Needs no driver, administrator or restart, but only works on PCs whose graphics adapter has such an output.
    /// Windows remembers a forced output across restarts, so Dispose always switches it off again.
    /// </summary>
    public sealed class ForcedDisplay : IDisposable
    {
        private const uint Supplied = 0x20, Validate = 0x40, Apply = 0x80, AllowChanges = 0x400;
        private const uint NoMode = 0xFFFFFFFF;

        [DllImport("user32.dll")]
        private static extern int SetDisplayConfig(uint pathCount, DisplayTopology.Path[] paths, uint modeCount, DisplayTopology.Mode[] modes, uint flags);

        [StructLayout(LayoutKind.Sequential, Pack = 4)]
        private struct Persistence { public uint Type, Size; public long Adapter; public uint Id, On; }

        [DllImport("user32.dll")]
        private static extern int DisplayConfigSetDeviceInfo(ref Persistence request);

        /// <summary>Turns the forced signal of an output on or off. Also used to clean up after a crash.</summary>
        public static void Force(long adapter, uint target, bool on)
        {
            var p = new Persistence { Type = 5, Size = 24, Adapter = adapter, Id = target, On = on ? 1u : 0u };
            int e = DisplayConfigSetDeviceInfo(ref p);
            if (e != 0) throw new EngineException(on ? "Force output on" : "Force output off", unchecked((int)0x80070000) | e);
        }

        private readonly long adapter;
        private readonly uint target;
        private bool forced;

        public string DeviceName { get; private set; }

        public static DisplayTarget FindOutput()
        {
            return DisplayTopology.List().FirstOrDefault(delegate(DisplayTarget t) { return t.Forcible && !t.Active && !t.Available; });
        }

        public ForcedDisplay(DisplayTarget output, int width, int height)
        {
            adapter = output.Adapter;
            target = output.TargetId;
            Force(adapter, target, true);
            forced = true;
            try
            {
                // Windows treats this like plugging in a monitor and may extend the desktop by itself.
                DisplayTarget now = null;
                for (int i = 0; i < 20; i++)
                {
                    Thread.Sleep(150);
                    now = DisplayTopology.List().FirstOrDefault(IsOurs);
                    if (now != null && now.Active) break;
                }
                if (now == null || !now.Available) throw new InvalidOperationException("The output did not turn on");
                if (!now.Active)
                {
                    AddPath(width, height);
                    now = DisplayTopology.List().FirstOrDefault(IsOurs);
                }
                if (now == null || !now.Active || now.SourceName == null)
                    throw new InvalidOperationException("Windows did not activate the extra monitor");
                DeviceName = now.SourceName;
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        private void AddPath(int width, int height)
        {
            DisplayTopology.Mode[] modes, ignored;
            var paths = DisplayTopology.Query(2, out modes).ToList();
            var candidate = DisplayTopology.Query(1, out ignored).Where(delegate(DisplayTopology.Path p)
            {
                return p.TargetAdapter == adapter && p.TargetId == target
                    && !paths.Any(delegate(DisplayTopology.Path a) { return a.SourceAdapter == p.SourceAdapter && a.SourceId == p.SourceId; });
            }).Take(1).ToList();
            if (candidate.Count == 0) throw new InvalidOperationException("No free display source for this output");

            // Place the new monitor to the right of everything, so existing windows stay where they are.
            int right = modes.Where(delegate(DisplayTopology.Mode m) { return m.Type == 1; })
                .Max(delegate(DisplayTopology.Mode m) { return m.X + (int)m.Width; });
            var added = candidate[0];
            added.Flags = 1;
            added.SourceMode = (uint)modes.Length;
            added.TargetMode = NoMode;
            paths.Add(added);
            var allModes = modes.Concat(new[]
            {
                new DisplayTopology.Mode { Type = 1, Id = added.SourceId, Adapter = added.SourceAdapter, Width = (uint)width, Height = (uint)height, Format = 4, X = right, Y = 0 }
            }).ToArray();
            Set(paths.ToArray(), allModes, Validate | Supplied | AllowChanges, "Validate extra monitor");
            Set(paths.ToArray(), allModes, Apply | Supplied | AllowChanges, "Add extra monitor");
        }
        private bool IsOurs(DisplayTarget t) { return t.Adapter == adapter && t.TargetId == target; }

        private static void Set(DisplayTopology.Path[] p, DisplayTopology.Mode[] m, uint flags, string what)
        {
            int e = SetDisplayConfig((uint)p.Length, p, (uint)m.Length, m, flags);
            if (e != 0) throw new EngineException(what, unchecked((int)0x80070000) | e);
        }

        public void Dispose()
        {
            if (!forced) return;
            forced = false;
            try
            {
                // Re-read instead of restoring an old snapshot: the user may have rearranged monitors meanwhile.
                DisplayTopology.Mode[] modes;
                var all = DisplayTopology.Query(2, out modes);
                var keep = all.Where(delegate(DisplayTopology.Path p) { return !(p.TargetAdapter == adapter && p.TargetId == target); }).ToArray();
                if (keep.Length > 0 && keep.Length < all.Length) Set(keep, modes, Apply | Supplied | AllowChanges, "Remove extra monitor");
            }
            finally { Force(adapter, target, false); }
        }
    }
}