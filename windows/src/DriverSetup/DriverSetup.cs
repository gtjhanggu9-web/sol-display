using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

/// <summary>
/// Installs, verifies, or removes the SignPath-signed Virtual Display Driver (MttVDD v24.12.24, MIT)
/// through the standard Windows PnP SetupAPI. Windows verifies the signature; nothing is bypassed.
/// Also removes incompatible v26+ driver packages whose INF DriverVer >= 21 fails IndirectKmd
/// validation (0xC0000182 / Code 31) on Windows 10 22H2.
///
/// Usage: DriverSetup install <folder> [log] | remove - [log] | purge - [log] | status - [log]
/// </summary>
internal static class DriverSetup
{
    private const string HardwareId = "Root\\MttVDD";
    private const string ConfigFolder = "C:\\VirtualDisplayDriver";
    private static Guid displayClass = new Guid("4D36E968-E325-11CE-BFC1-08002BE10318");

    [StructLayout(LayoutKind.Sequential)]
    private struct DevInfo { public int Size; public Guid Class; public uint DevInst; public IntPtr Reserved; }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DisplayDevice
    {
        public int Size;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Name;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Description;
        public int Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Id;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Key;
    }

    [DllImport("setupapi.dll", SetLastError = true)]
    private static extern IntPtr SetupDiCreateDeviceInfoList(ref Guid cls, IntPtr hwnd);
    [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool SetupDiCreateDeviceInfoW(IntPtr set, string name, ref Guid cls, string description, IntPtr hwnd, uint flags, ref DevInfo info);
    [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool SetupDiSetDeviceRegistryPropertyW(IntPtr set, ref DevInfo info, uint property, byte[] data, uint size);
    [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool SetupDiGetDeviceRegistryPropertyW(IntPtr set, ref DevInfo info, uint property, out uint type, byte[] data, uint size, out uint required);
    [DllImport("setupapi.dll", SetLastError = true)]
    private static extern bool SetupDiCallClassInstaller(uint function, IntPtr set, ref DevInfo info);
    [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern IntPtr SetupDiGetClassDevsW(ref Guid cls, IntPtr enumerator, IntPtr hwnd, uint flags);
    [DllImport("setupapi.dll", SetLastError = true)]
    private static extern bool SetupDiEnumDeviceInfo(IntPtr set, uint index, ref DevInfo info);
    [DllImport("setupapi.dll")]
    private static extern bool SetupDiDestroyDeviceInfoList(IntPtr set);
    [DllImport("newdev.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool UpdateDriverForPlugAndPlayDevicesW(IntPtr hwnd, string hardwareId, string inf, uint flags, out bool reboot);
    [DllImport("newdev.dll", SetLastError = true)]
    private static extern bool DiUninstallDevice(IntPtr hwnd, IntPtr set, ref DevInfo info, uint flags, out bool reboot);
    [DllImport("cfgmgr32.dll")]
    private static extern uint CM_Get_DevNode_Status(out uint status, out uint problem, uint devInst, uint flags);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool EnumDisplayDevicesW(string device, uint index, ref DisplayDevice info, uint flags);

    private static void Check(bool ok, string what)
    {
        if (!ok)
        {
            int e = Marshal.GetLastWin32Error();
            throw new Win32Exception(e, what + ": 0x" + e.ToString("X8") + " " + new Win32Exception(e).Message);
        }
    }

    private sealed class DeviceMatch { public uint Problem; public uint Status; }

    /// <summary>Finds our MttVDD PnP devices, optionally removing them.</summary>
    private static List<DeviceMatch> Find(bool remove, ref bool reboot)
    {
        var matches = new List<DeviceMatch>();
        IntPtr set = SetupDiGetClassDevsW(ref displayClass, IntPtr.Zero, IntPtr.Zero, 0);
        Check(set != new IntPtr(-1), "SetupDiGetClassDevs");
        try
        {
            var info = new DevInfo { Size = Marshal.SizeOf(typeof(DevInfo)) };
            for (uint i = 0; SetupDiEnumDeviceInfo(set, i, ref info); i++)
            {
                var data = new byte[2048];
                uint type, size;
                if (!SetupDiGetDeviceRegistryPropertyW(set, ref info, 1, out type, data, (uint)data.Length, out size)) continue;
                string ids = Encoding.Unicode.GetString(data, 0, (int)size);
                if (Array.FindIndex(ids.Split('\0'), delegate(string s) { return s.Equals(HardwareId, StringComparison.OrdinalIgnoreCase); }) < 0) continue;
                uint st = 0, prob = 0;
                CM_Get_DevNode_Status(out st, out prob, info.DevInst, 0);
                matches.Add(new DeviceMatch { Status = st, Problem = prob });
                if (!remove) continue;
                bool r;
                Check(DiUninstallDevice(IntPtr.Zero, set, ref info, 0, out r), "DiUninstallDevice");
                reboot |= r;
            }
        }
        finally { SetupDiDestroyDeviceInfoList(set); }
        return matches;
    }

    /// <summary>Returns the Windows GDI display name (e.g. \\.\DISPLAY3) if MttVDD is actively attached to desktop.</summary>
    private static string FindActiveVirtualDisplay()
    {
        var d = new DisplayDevice { Size = Marshal.SizeOf(typeof(DisplayDevice)) };
        for (uint i = 0; EnumDisplayDevicesW(null, i, ref d, 0); i++)
        {
            bool attached = (d.Flags & 1) != 0;
            if (attached && d.Id != null && d.Id.IndexOf("MttVDD", StringComparison.OrdinalIgnoreCase) >= 0)
                return d.Name;
        }
        return null;
    }

    private static string RunPnpUtil(string arguments)
    {
        var psi = new ProcessStartInfo("pnputil.exe", arguments)
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };
        using (var p = Process.Start(psi))
        {
            string stdout = p.StandardOutput.ReadToEnd();
            p.WaitForExit(15000);
            return stdout;
        }
    }

    /// <summary>Removes incompatible MttVDD packages (e.g. DriverVer >= 21 on Win10) or all MttVDD packages on purge.</summary>
    private static int CleanDriverStore(bool removeAll)
    {
        string output = RunPnpUtil("/enum-drivers");
        var blocks = Regex.Split(output, @"\r?\n\r?\n");
        int removed = 0;
        foreach (string block in blocks)
        {
            if (block.IndexOf("mttvdd.inf", StringComparison.OrdinalIgnoreCase) < 0) continue;
            var oem = Regex.Match(block, @"(oem\d+\.inf)", RegexOptions.IgnoreCase);
            if (!oem.Success) continue;
            bool shouldRemove = removeAll;
            if (!shouldRemove)
            {
                // Detect INF DriverVer major >= 21 (e.g. 26.12.3.103), which triggers IndirectKmd 0xC0000182 on Win10.
                var ver = Regex.Match(block, @"\b(\d+)\.\d+\.\d+\.\d+\b");
                int major;
                if (ver.Success && int.TryParse(ver.Groups[1].Value, out major) && major >= 21)
                    shouldRemove = true;
            }
            if (shouldRemove)
            {
                RunPnpUtil("/delete-driver " + oem.Groups[1].Value + " /uninstall /force");
                removed++;
            }
        }
        return removed;
    }

    private static string Status()
    {
        bool reboot = false;
        var devs = Find(false, ref reboot);
        string active = FindActiveVirtualDisplay();
        if (devs.Count == 0) return "NOT_INSTALLED";
        uint prob = devs[0].Problem;
        if (prob != 0) return "ERROR_PNP problem=" + prob;
        if (active != null) return "OK display=" + active;
        return "INSTALLED_NO_DISPLAY";
    }

    private static string Install(string folder)
    {
        bool reboot = false;
        string inf = Path.Combine(Path.GetFullPath(folder), "MttVDD.inf");
        if (!File.Exists(inf)) throw new FileNotFoundException("Driver file missing", inf);

        // If already healthy and producing a real display, return immediately.
        var existing = Find(false, ref reboot);
        string active = FindActiveVirtualDisplay();
        if (existing.Count > 0 && existing[0].Problem == 0 && active != null)
            return "OK already installed display=" + active;

        // Clean up any broken instance or incompatible v26+ DriverStore package first.
        if (existing.Count > 0) Find(true, ref reboot);
        CleanDriverStore(false);

        Directory.CreateDirectory(ConfigFolder);
        string srcConfig = Path.Combine(folder, "vdd_settings.xml");
        string dstConfig = Path.Combine(ConfigFolder, "vdd_settings.xml");
        if (File.Exists(srcConfig))
        {
            // Replace v26 XML (which uses <iddcx>/<colour> tags incompatible with v24) while backing up custom user XML.
            if (File.Exists(dstConfig))
            {
                string old = File.ReadAllText(dstConfig);
                if (old.IndexOf("<iddcx>", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    File.Copy(dstConfig, dstConfig + ".v26.bak", true);
                    File.Copy(srcConfig, dstConfig, true);
                }
            }
            else
            {
                File.Copy(srcConfig, dstConfig, false);
            }
        }

        IntPtr set = SetupDiCreateDeviceInfoList(ref displayClass, IntPtr.Zero);
        Check(set != new IntPtr(-1), "SetupDiCreateDeviceInfoList");
        try
        {
            var info = new DevInfo { Size = Marshal.SizeOf(typeof(DevInfo)) };
            Check(SetupDiCreateDeviceInfoW(set, "Display", ref displayClass, null, IntPtr.Zero, 1, ref info), "SetupDiCreateDeviceInfo");
            byte[] id = Encoding.Unicode.GetBytes(HardwareId + "\0\0");
            Check(SetupDiSetDeviceRegistryPropertyW(set, ref info, 1, id, (uint)id.Length), "Set hardware ID");
            Check(SetupDiCallClassInstaller(0x19, set, ref info), "Register device");
        }
        finally { SetupDiDestroyDeviceInfoList(set); }

        // INSTALLFLAG_FORCE = 1 ensures Windows picks our verified v24.12.24 INF rather than a newer broken version.
        if (!UpdateDriverForPlugAndPlayDevicesW(IntPtr.Zero, HardwareId, inf, 1, out reboot))
        {
            int e = Marshal.GetLastWin32Error();
            bool ignored = false;
            Find(true, ref ignored);
            throw new Win32Exception(e, "Driver install: 0x" + e.ToString("X8") + " " + new Win32Exception(e).Message);
        }

        // Verify both PnP health (no Code 31) AND actual extended monitor creation.
        for (int i = 0; i < 40; i++)
        {
            Thread.Sleep(250);
            active = FindActiveVirtualDisplay();
            if (active != null) break;
        }
        var post = Find(false, ref reboot);
        if (post.Count == 0) throw new InvalidOperationException("Virtual display device disappeared after installation");
        if (post[0].Problem != 0)
            throw new InvalidOperationException("Virtual display device reported PnP Code " + post[0].Problem + (reboot ? " (restart required)" : ""));
        if (active == null)
            return "WARN installed_no_display" + (reboot ? " (restart required)" : "");
        return "OK installed display=" + active + (reboot ? " (restart required)" : "");
    }

    private static int Main(string[] args)
    {
        string log = args.Length > 2 ? args[2] : null;
        string message;
        int code = 0;
        try
        {
            bool reboot = false;
            if (args.Length >= 2 && args[0] == "install")
                message = Install(args[1]);
            else if (args.Length >= 1 && args[0] == "remove")
                message = "removed " + Find(true, ref reboot).Count + (reboot ? " (restart required)" : "");
            else if (args.Length >= 1 && args[0] == "purge")
                message = "removed " + Find(true, ref reboot).Count + ", packages " + CleanDriverStore(true) + (reboot ? " (restart required)" : "");
            else if (args.Length >= 1 && args[0] == "status")
                message = Status();
            else { message = "usage: install <folder> [log] | remove - [log] | purge - [log] | status - [log]"; code = 2; }
        }
        catch (Exception e) { message = "ERROR " + e.Message; code = 1; }
        Console.WriteLine(message);
        if (log != null) File.WriteAllText(log, message);
        return code;
    }
}
