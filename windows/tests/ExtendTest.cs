using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using SolDisplay.Engine;

/// <summary>
/// Creates a real extra monitor, moves a window onto it, captures only that monitor and removes it again.
/// Also checks that no other window moved. Prints no window titles or screen contents.
/// </summary>
internal static class ExtendTest
{
    private sealed class Probe : Form
    {
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams
        {
            get { var p = base.CreateParams; p.ExStyle |= 0x08000000 | 0x80; return p; } // never takes focus, no taskbar button
        }
    }

    [StructLayout(LayoutKind.Sequential)] private struct Rect { public int L, T, R, B; }
    private delegate bool EnumFn(IntPtr h, IntPtr l);
    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumFn f, IntPtr l);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr h, out Rect r);
    [DllImport("user32.dll")] private static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    // The desktop itself always grows with the monitors, so it is left out of the comparison.
    [DllImport("user32.dll")] private static extern IntPtr GetShellWindow();

    private static int failed;
    private static void Check(string n, bool ok) { Console.WriteLine((ok ? "PASS " : "FAIL ") + n); if (!ok) failed++; }

    private static Dictionary<IntPtr, Rect> Windows()
    {
        var d = new Dictionary<IntPtr, Rect>();
        EnumWindows(delegate(IntPtr h, IntPtr l) { Rect r; if (h != GetShellWindow() && IsWindowVisible(h) && GetWindowRect(h, out r)) d[h] = r; return true; }, IntPtr.Zero);
        return d;
    }

    private static int Moved(Dictionary<IntPtr, Rect> a, Dictionary<IntPtr, Rect> b)
    {
        return a.Count(delegate(KeyValuePair<IntPtr, Rect> p) { return b.ContainsKey(p.Key) && !b[p.Key].Equals(p.Value); });
    }

    private static void Pump(int ms)
    {
        var end = Environment.TickCount + ms;
        while (Environment.TickCount - end < 0) { Application.DoEvents(); Thread.Sleep(5); }
    }

    private static string Layout()
    {
        return string.Join("; ", ScreenCapture.ListOutputs().Select(delegate(DisplayOutput o) { return o.ToString(); }).ToArray());
    }

    [STAThread]
    private static int Main()
    {
        SetProcessDPIAware();
        string before = Layout();
        Console.WriteLine("before: " + before);
        var output = ForcedDisplay.FindOutput();
        if (output == null) { Console.WriteLine("SKIP no output can be forced on this PC"); return 2; }
        Console.WriteLine("using: " + output);
        var windows = Windows();
        IntPtr focus = GetForegroundWindow();
        try
        {
            using (var extra = new ForcedDisplay(output, 1920, 1080))
            {
                Pump(1500);
                Console.WriteLine("after:  " + Layout());
                var d = ScreenCapture.ListOutputs().FirstOrDefault(delegate(DisplayOutput o) { return o.DeviceName == extra.DeviceName; });
                Check("Windows reports a new independent display", d != null && before.IndexOf(extra.DeviceName, StringComparison.Ordinal) < 0);
                if (d == null) return 1;
                Check("new display extends the desktop instead of duplicating it",
                    !ScreenCapture.ListOutputs().Any(delegate(DisplayOutput o) { return o.DeviceName != d.DeviceName && o.Left == d.Left && o.Top == d.Top; }));
                Check("no other window moved", Moved(windows, Windows()) == 0);

                using (var w = new Probe { FormBorderStyle = FormBorderStyle.None, StartPosition = FormStartPosition.Manual, BackColor = Color.Magenta, TopMost = true })
                using (var cap = new ScreenCapture(d.DeviceName))
                {
                    w.Bounds = new Rectangle(20, 20, 200, 120);
                    w.Show();
                    Pump(300);
                    Check("window starts on another display", Screen.FromControl(w).DeviceName != d.DeviceName);
                    w.Bounds = new Rectangle(d.Left + 200, d.Top + 200, 600, 400);
                    Check("window moved onto the new display", Screen.FromControl(w).DeviceName == d.DeviceName);
                    var nv12 = new byte[cap.Width * cap.Height * 3 / 2];
                    bool seen = false;
                    for (int i = 0; i < 40 && !seen; i++)
                    {
                        w.Invalidate();
                        Pump(50);
                        if (!cap.TryCapture(nv12, 50)) continue;
                        int uv = cap.Width * cap.Height + 200 * cap.Width + 500;
                        seen = nv12[uv] > 180 && nv12[uv + 1] > 180;
                    }
                    Check("window is visible in this display's own picture", seen);
                    int frames = 0;
                    var clock = System.Diagnostics.Stopwatch.StartNew();
                    while (clock.ElapsedMilliseconds < 3000)
                    {
                        w.Left = d.Left + 200 + (int)(clock.ElapsedMilliseconds / 4 % 600);
                        Application.DoEvents();
                        if (cap.TryCapture(nv12, 30)) frames++;
                    }
                    Console.WriteLine("captured from new display: " + (frames / 3.0).ToString("F1") + " fps, fallback " + cap.UsesFallback);
                }
                Check("focus unchanged", GetForegroundWindow() == focus);
            }
        }
        catch (EngineException e) { Console.WriteLine("FAIL " + e.Message); failed++; }
        catch (InvalidOperationException e) { Console.WriteLine("FAIL " + e.Message); failed++; }
        Pump(2000);
        Check("original layout restored", Layout() == before);
        Check("other windows are where they were", Moved(windows, Windows()) == 0);
        Console.WriteLine(failed == 0 ? "ALL PASS" : failed + " FAILED");
        return failed;
    }
}
