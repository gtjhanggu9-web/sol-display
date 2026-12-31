using System;
using System.Linq;
using Microsoft.Win32;

namespace SolDisplay.Engine
{
    public static class VirtualDisplay
    {
        private const string OwnerName = "Sol Display Virtual Display";

        public static DisplayTarget Find(bool solDisplayOnly = false)
        {
            return DisplayTopology.List().FirstOrDefault(target =>
                target.Available && IsMttVdd(target.AdapterPath, solDisplayOnly));
        }

        private static bool IsMttVdd(string adapterPath, bool solDisplayOnly)
        {
            const string rootDisplay = @"\\?\ROOT#DISPLAY#";
            if (adapterPath == null || !adapterPath.StartsWith(rootDisplay, StringComparison.OrdinalIgnoreCase))
                return false;
            int instanceEnd = adapterPath.IndexOf('#', rootDisplay.Length);
            if (instanceEnd < 0) return false;
            string instance = adapterPath.Substring(rootDisplay.Length, instanceEnd - rootDisplay.Length);
            using (var key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum\ROOT\DISPLAY\" + instance))
            {
                var hardwareIds = key == null ? null : key.GetValue("HardwareID") as string[];
                return hardwareIds != null && hardwareIds.Contains(@"Root\MttVDD", StringComparer.OrdinalIgnoreCase) &&
                    (!solDisplayOnly || string.Equals(key.GetValue("FriendlyName") as string, OwnerName, StringComparison.Ordinal));
            }
        }

        public static string ActiveDeviceName(bool solDisplayOnly = false)
        {
            var target = Find(solDisplayOnly);
            return target != null && target.Active && DisplayTopology.IsIndependent(target) ? target.SourceName : null;
        }

        public static string Attach(DisplayTarget target)
        {
            DisplayTopology.Attach(target, 1920, 1080);
            var active = DisplayTopology.List().FirstOrDefault(t => t.Adapter == target.Adapter && t.TargetId == target.TargetId);
            if (active == null || active.SourceName == null || !DisplayTopology.IsIndependent(active))
                throw new InvalidOperationException("Windows did not activate an independent virtual display");
            return active.SourceName;
        }

        public static void Detach(DisplayTarget target)
        {
            DisplayTopology.Detach(target);
        }
    }
}
