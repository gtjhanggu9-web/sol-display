using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

/// <summary>
/// Installs or removes the signed virtual display device through the standard Windows setup API.
/// Windows verifies the signature and may ask the user to trust the publisher; nothing is bypassed.
/// Usage: DriverSetup install [folder] | remove   (administrator required). Result goes to the log path in arg 3.
/// </summary>
internal static class DriverSetup
{
    private const string HardwareId = "Root\\MttVDD";
    private const string ConfigFolder = "C:\\VirtualDisplayDriver";
    private static Guid displayClass = new Guid("4D36E968-E325-11CE-BFC1-08002BE10318");

    [StructLayout(LayoutKind.Sequential)]
    private struct DevInfo { public int Size; public Guid Class; public uint DevInst; public IntPtr Reserved; }

    [DllImport("setupapi.dll", SetLastError = true)]
    private static extern IntPtr SetupDiCreateDeviceInfoList(ref Guid cls, IntPtr hwnd);
    [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool SetupDiCreateDeviceInfoW(IntPtr set, string name, ref Guid cls, string description, IntPtr hwnd, uint flags, ref DevInfo info);
    [DllImport("setupapi.dll", SetLastError = true)]
    private static extern bool SetupDiSetDeviceRegistryPropertyW(IntPtr set, ref DevInfo info, uint property, byte[] data, uint size);
    [DllImport("setupapi.dll", SetLastError = true)]
    private static extern bool SetupDiGetDeviceRegistryPropertyW(IntPtr set, ref DevInfo info, uint property, out uint type, byte[] data, uint size, out uint required);
    [DllImport("setupapi.dll", SetLastError = true)]
    private static extern bool SetupDiCallClassInstaller(uint function, IntPtr set, ref DevInfo info);
    [DllImport("setupapi.dll", SetLastError = true)]
    private static extern IntPtr SetupDiGetClassDevsW(ref Guid cls, IntPtr enumerator, IntPtr hwnd, uint flags);
    [DllImport("setupapi.dll", SetLastError = true)]
    private static extern bool SetupDiEnumDeviceInfo(IntPtr set, uint index, ref DevInfo info);
    [DllImport("setupapi.dll")]
    private static extern bool SetupDiDestroyDeviceInfoList(IntPtr set);
    [DllImport("newdev.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool UpdateDriverForPlugAndPlayDevicesW(IntPtr hwnd, string hardwareId, string inf, uint flags, out bool reboot);
    [DllImport("newdev.dll", SetLastError = true)]
    private static extern bool DiUninstallDevice(IntPtr hwnd, IntPtr set, ref DevInfo info, uint flags, out bool reboot);

    private static void Check(bool ok, string what)
    {
        if (!ok)
        {
            int e = Marshal.GetLastWin32Error();
            throw new Win32Exception(e, what + ": 0x" + e.ToString("X8") + " " + new Win32Exception(e).Message);
        }
    }

    /// <summary>Counts our devices, removing them when asked. Matches only our exact hardware ID.</summary>
    private static int Find(bool remove, ref bool reboot)
    {
        IntPtr set = SetupDiGetClassDevsW(ref displayClass, IntPtr.Zero, IntPtr.Zero, 0);
        Check(set != new IntPtr(-1), "SetupDiGetClassDevs");
        int found = 0;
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
                found++;
                if (!remove) continue;
                bool r;
                Check(DiUninstallDevice(IntPtr.Zero, set, ref info, 0, out r), "DiUninstallDevice");
                reboot |= r;
            }
        }
        finally { SetupDiDestroyDeviceInfoList(set); }
        return found;
    }

    private static string Install(string folder)
    {
        bool reboot = false;
        string inf = Path.Combine(Path.GetFullPath(folder), "MttVDD.inf");
        if (!File.Exists(inf)) throw new FileNotFoundException("Driver file missing", inf);
        if (Find(false, ref reboot) > 0) return "already installed";
        Directory.CreateDirectory(ConfigFolder);
        string config = Path.Combine(ConfigFolder, "vdd_settings.xml");
        if (!File.Exists(config)) File.Copy(Path.Combine(folder, "vdd_settings.xml"), config);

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

        if (!UpdateDriverForPlugAndPlayDevicesW(IntPtr.Zero, HardwareId, inf, 1, out reboot))
        {
            int e = Marshal.GetLastWin32Error();
            bool ignored = false;
            Find(true, ref ignored); // leave no half-installed device behind
            throw new Win32Exception(e, "Driver install: 0x" + e.ToString("X8") + " " + new Win32Exception(e).Message);
        }
        return "installed" + (reboot ? " (restart required)" : "");
    }

    private static int Main(string[] args)
    {
        string log = args.Length > 2 ? args[2] : null;
        string message;
        int code = 0;
        try
        {
            bool reboot = false;
            if (args.Length >= 2 && args[0] == "install") message = Install(args[1]);
            else if (args.Length >= 1 && args[0] == "remove") message = "removed " + Find(true, ref reboot) + (reboot ? " (restart required)" : "");
            else { message = "usage: install <folder> [log] | remove - [log]"; code = 2; }
        }
        catch (Exception e) { message = "ERROR " + e.Message; code = 1; }
        Console.WriteLine(message);
        if (log != null) File.WriteAllText(log, message);
        return code;
    }
}
