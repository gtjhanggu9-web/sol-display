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
///
/// Usage: DriverSetup install <folder> [log] [app.exe] | firewall <app.exe> [log] | remove - [log] | purge - [log] | status - [log]
/// With an app path, devices on the same local network may reach that app's two ports; nothing else is opened.
/// </summary>
internal static class DriverSetup
{
    private const string HardwareId = "Root\\MttVDD";
    private const string FriendlyName = "Sol Display Virtual Display";
    private const uint SpdrpFriendlyName = 12;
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
    private static List<DeviceMatch> Find(bool remove, ref bool reboot, bool ownedOnly = true)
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
                if (ownedOnly && (!SetupDiGetDeviceRegistryPropertyW(set, ref info, SpdrpFriendlyName, out type, data, (uint)data.Length, out size) ||
                    Encoding.Unicode.GetString(data, 0, (int)size).TrimEnd('\0') != FriendlyName)) continue;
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

    private const string RuleName = "Sol Display";

    /// <summary>Lets this program alone accept its own two ports, only from the local subnet. The firewall stays on.</summary>
    private static string AllowLocalNetwork(string app)
    {
        app = Path.GetFullPath(app);
        if (!File.Exists(app) || app.IndexOf('"') >= 0) throw new FileNotFoundException("Program missing", app);
        RemoveFirewallRules();
        foreach (string port in new[] { "TCP localport=47820", "UDP localport=47821" })
        {
            int code;
            RunTool("netsh.exe", "advfirewall firewall add rule name=\"" + RuleName + "\" dir=in action=allow program=\"" + app +
                "\" protocol=" + port + " remoteip=localsubnet profile=any", out code);
            if (code != 0) { RemoveFirewallRules(); return "firewall rule not added"; }
        }
        return "local network allowed";
    }

    private static void RemoveFirewallRules()
    {
        int code;
        RunTool("netsh.exe", "advfirewall firewall delete rule name=\"" + RuleName + "\"", out code);
    }

    private static string RunPnpUtil(string arguments)
    {
        int code;
        return RunTool("pnputil.exe", arguments, out code);
    }

    private static string RunTool(string tool, string arguments, out int code)
    {
        var psi = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, tool), arguments)
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };
        using (var p = Process.Start(psi))
        {
            string stdout = p.StandardOutput.ReadToEnd();
            code = p.WaitForExit(15000) ? p.ExitCode : -1;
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

    private static int ExitCodeForStatus(string status)
    {
        return status.StartsWith("OK ", StringComparison.Ordinal) ? 0 : 1;
    }

    private static string Install(string folder)
    {
        bool reboot = false;
        string inf = Path.Combine(Path.GetFullPath(folder), "MttVDD.inf");
        if (!File.Exists(inf)) throw new FileNotFoundException("Driver file missing", inf);

        // If already healthy and producing a real display, return immediately.
        var existing = Find(false, ref reboot, false);
        string active = FindActiveVirtualDisplay();
        var owned = Find(false, ref reboot);
        if (owned.Count == 1 && existing.Count == 1 && owned[0].Problem == 0)
            return active == null ? "OK already installed (display is idle)" : "OK already installed display=" + active;

        if (existing.Count > 0)
            throw new InvalidOperationException("An existing MttVDD device is present (" + Status() +
                "). Remove that device explicitly before installing a replacement.");

        Directory.CreateDirectory(ConfigFolder);
        string srcConfig = Path.Combine(folder, "vdd_settings.xml");
        string dstConfig = Path.Combine(ConfigFolder, "vdd_settings.xml");
        if (File.Exists(srcConfig))
        {
            // Keep existing custom configuration, including the backup from a newer driver if needed.
            if (File.Exists(dstConfig))
            {
                string old = File.ReadAllText(dstConfig);
                if (old.IndexOf("<iddcx>", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    if (!File.Exists(dstConfig + ".v26.bak"))
                        File.Copy(dstConfig, dstConfig + ".v26.bak");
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
        var info = new DevInfo { Size = Marshal.SizeOf(typeof(DevInfo)) };
        bool registered = false;
        try
        {
            Check(SetupDiCreateDeviceInfoW(set, "Display", ref displayClass, null, IntPtr.Zero, 1, ref info), "SetupDiCreateDeviceInfo");
            byte[] id = Encoding.Unicode.GetBytes(HardwareId + "\0\0");
            Check(SetupDiSetDeviceRegistryPropertyW(set, ref info, 1, id, (uint)id.Length), "Set hardware ID");
            Check(SetupDiCallClassInstaller(0x19, set, ref info), "Register device");
            registered = true;
            // FORCE binds the explicitly supplied INF even when a newer version is staged.
            // On a PC that has not trusted the publisher yet, Windows shows its own question naming
            // SignPath Foundation; the user decides there, and nothing is added to the trust stores for them.
            Check(UpdateDriverForPlugAndPlayDevicesW(IntPtr.Zero, HardwareId, inf, 1, out reboot),
                "Driver install");
            if (reboot) throw new InvalidOperationException("Windows requested a restart");
            byte[] name = Encoding.Unicode.GetBytes(FriendlyName + "\0");
            Check(SetupDiSetDeviceRegistryPropertyW(set, ref info, SpdrpFriendlyName, name, (uint)name.Length), "Mark Sol Display device");

            // Require both PnP health and an active display before reporting success.
            string status = null;
            for (int i = 0; i < 40; i++)
            {
                status = Status();
                if (ExitCodeForStatus(status) == 0) return status;
                Thread.Sleep(250);
            }
            throw new InvalidOperationException("Virtual display did not become active: " + status);
        }
        catch (Exception installError)
        {
            if (!registered) throw;
            bool removalNeedsRestart = false;
            try { Check(DiUninstallDevice(IntPtr.Zero, set, ref info, 0, out removalNeedsRestart), "Roll back device"); }
            catch (Exception removalError)
            {
                throw new InvalidOperationException(installError.Message + "; cleanup failed: " + removalError.Message);
            }
            if (removalNeedsRestart)
                throw new InvalidOperationException(installError.Message + "; cleanup requires a restart");
            throw;
        }
        finally { SetupDiDestroyDeviceInfoList(set); }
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
            {
                // The network rule does not depend on the driver, so a declined driver keeps it.
                string network = args.Length > 3 ? "; " + AllowLocalNetwork(args[3]) : "";
                message = Install(args[1]) + network;
            }
            else if (args.Length >= 2 && args[0] == "firewall")
                message = "OK " + AllowLocalNetwork(args[1]);
            else if (args.Length >= 1 && args[0] == "remove")
            {
                if (args.Length > 3 && args[3] == "firewall") RemoveFirewallRules();
                message = "removed " + Find(true, ref reboot).Count + (reboot ? " (restart required)" : "");
            }
            else if (args.Length >= 1 && args[0] == "purge")
                message = "removed " + Find(true, ref reboot).Count + ", packages " + CleanDriverStore(true) + (reboot ? " (restart required)" : "");
            else if (args.Length >= 1 && args[0] == "status")
            {
                message = Status();
                code = ExitCodeForStatus(message);
            }
            else { message = "usage: install <folder> [log] [app.exe] | firewall <app.exe> [log] | remove - [log] | purge - [log] | status - [log]"; code = 2; }
        }
        catch (Exception e) { message = "ERROR " + e.Message; code = 1; }
        Console.WriteLine(message);
        if (log != null) File.WriteAllText(log, message);
        return code;
    }
}
