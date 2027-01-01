using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Security.Authentication;
using System.Threading;
using System.Windows.Forms;
using SolDisplay.Engine;
using SolDisplay.Net;
using SolDisplay.Streaming;
using Message = SolDisplay.Net.Message;

/// <summary>Creates a real extra monitor and streams it over TLS. Never moves the user's mouse or focus.</summary>
internal static class ExtendStreamTest
{
    private sealed class Probe : Form
    {
        public Probe() { DoubleBuffered = true; }
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams { get { var p = base.CreateParams; p.ExStyle |= 0x08000000 | 0x80; return p; } }
    }

    [DllImport("user32.dll")] private static extern bool SetProcessDPIAware();
    private static int failed;
    private static void Check(string n, bool ok) { Console.WriteLine((ok ? "PASS " : "FAIL ") + n); if (!ok) failed++; }

    private static void MapChecks()
    {
        // Three 1920x1080 monitors side by side; SendInput maps 0..65535 back with x * width / 65536.
        var d = new DisplayOutput { Left = 3840, Top = 0, Width = 1920, Height = 1080 };
        bool ok = true;
        foreach (double p in new[] { 0.0, 0.1, 0.25, 0.5, 0.75, 0.999, 1.0 })
        {
            int ax, ay;
            InputInjector.Map(d, p, p, 0, 0, 5760, 1080, out ax, out ay);
            int x = (int)((long)ax * 5760 / 65536), y = (int)((long)ay * 1080 / 65536);
            ok &= x == 3840 + Math.Min(1919, (int)Math.Floor(p * 1920)) && y == Math.Min(1079, (int)Math.Floor(p * 1080));
        }
        Check("touch coordinates map to the extended monitor exactly", ok);
    }

    [STAThread]
    private static int Main(string[] args)
    {
        SetProcessDPIAware();
        MapChecks();
        int seconds = args.Length > 0 ? int.Parse(args[0]) : 6;
        bool useDriver = args.Contains("--virtual");
        bool free = args.Contains("--free");
        var output = useDriver ? VirtualDisplay.Find() : ForcedDisplay.FindOutput();
        if (output == null) { Console.WriteLine("Requested independent display output is unavailable"); return 2; }
        var physicalBefore = ScreenCapture.ListOutputs().Where(o => o.DeviceName != output.SourceName).Select(o => o.ToString()).ToArray();
        string dir = Path.Combine(Path.GetTempPath(), "sol-test-" + Guid.NewGuid().ToString("N"));
        try
        {
            if (useDriver)
            {
                VirtualDisplay.Detach(output);
                Check("virtual target stays available while detached", VirtualDisplay.Find() != null && !VirtualDisplay.Find().Active);
            }
            using (var extra = useDriver ? null : new ForcedDisplay(output, 1920, 1080))
            using (var w = new Probe { FormBorderStyle = FormBorderStyle.None, StartPosition = FormStartPosition.Manual, BackColor = Color.SteelBlue })
            {
                string display = useDriver ? VirtualDisplay.Attach(output) : extra.DeviceName;
                Check("Windows uses an independent display source", DisplayTopology.IsIndependent(output));
                if (useDriver)
                {
                    Check("change virtual display to 1280x720",
                        DisplayModes.TryApply(display, 1280, 720, 60) && DisplayModes.GetCurrent(display).Width == 1280);
                    Check("change virtual display to 1920x1080",
                        DisplayModes.TryApply(display, 1920, 1080, 60) && DisplayModes.GetCurrent(display).Width == 1920);
                }
                var d = ScreenCapture.ListOutputs().First(o => o.DeviceName == display);
                var physical = ScreenCapture.ListOutputs().First(o => o.DeviceName != display);
                w.Bounds = new Rectangle(physical.Left + 10, physical.Top + 10, 400, 200);
                w.Show();
                w.Location = new Point(d.Left + 100, d.Top + 100);
                Check("test window moved from physical desktop to the extended display",
                    Screen.FromHandle(w.Handle).DeviceName == display);
                using (var one = new ScreenCapture(display))
                using (var two = new ScreenCapture(display))
                {
                    var buffer = new byte[one.Width * one.Height * 3 / 2];
                    bool a = false, b = false;
                    for (int i = 0; i < 100 && !(a && b); i++)
                    {
                        w.BackColor = (i & 1) == 0 ? Color.SteelBlue : Color.Orange;
                        w.Refresh();
                        a |= one.TryCapture(buffer, 20);
                        b |= two.TryCapture(buffer, 20);
                    }
                    Check("two devices can watch the same display", a && b && two.UsesFallback);
                }
                var store = new DeviceStore(dir, null);
                string token = store.Trust("t", "Test", "test", false);
                using (var server = new SecureServer(PcIdentity.LoadOrCreate(dir), store, delegate { return null; },
                    delegate(Channel ch, TrustedDevice t) {
                        new StreamSession(ch, d.DeviceName, 60, 12000000, delegate { return false; },
                            delegate { return true; }).Run();
                    }, null))
                {
                    server.Start(IPAddress.Loopback, 0);
                    int frames = 0, w0 = 0, h0 = 0; long bytes = 0, last = 0; bool firstKey = false, ordered = true;
                    string encoder = "";
                    bool hardware = false;
                    double roundTripMs = -1;
                    Exception error = null;
                    var stop = new ManualResetEvent(false);
                    var client = new Thread(delegate()
                    {
                        try
                        {
                            var tcp = new TcpClient { NoDelay = true };
                            tcp.Connect(IPAddress.Loopback, server.Port);
                            tcp.ReceiveTimeout = 5000;
                            var tls = new SslStream(tcp.GetStream(), false, delegate { return true; });
                            tls.AuthenticateAsClient("pc", null, SslProtocols.Tls12, false);
                            using (var c = new Channel(tcp, tls))
                            {
                                c.ReceiveJson();
                                c.SendJson(new Dictionary<string, object> { { "t", "auth" }, { "id", "t" }, { "token", token } });
                                c.ReceiveJson();
                                c.SendJson(new Dictionary<string, object> { { "t", "tier" }, { "premium", !free } });
                                var ping = Stopwatch.StartNew();
                                c.SendJson(new Dictionary<string, object> { { "t", "ping" }, { "ts", 1 } });
                                while (!stop.WaitOne(0))
                                {
                                    Message m = c.Receive(8 * 1024 * 1024);
                                    if (m.Type == MessageType.Control)
                                    {
                                        var j = Channel.ParseJson(m.Payload);
                                        if ((string)j["t"] == "video")
                                        {
                                            w0 = (int)j["w"]; h0 = (int)j["h"];
                                            encoder = (string)j["enc"];
                                            hardware = (bool)j["hw"];
                                        }
                                        if ((string)j["t"] == "pong") roundTripMs = ping.Elapsed.TotalMilliseconds;
                                        continue;
                                    }
                                    long seq = 0;
                                    for (int i = 1; i < 9; i++) seq = (seq << 8) | m.Payload[i];
                                    if (frames == 0) firstKey = m.Payload[0] == 1;
                                    ordered &= seq == last + 1;
                                    last = seq; frames++; bytes += m.Payload.Length;
                                    c.SendJson(new Dictionary<string, object> { { "t", "ack" }, { "n", seq } });
                                }
                            }
                        }
                        catch (Exception e) { if (!stop.WaitOne(0)) error = e; }
                    }) { IsBackground = true };
                    client.Start();
                    var clock = Stopwatch.StartNew();
                    TimeSpan cpu = Process.GetCurrentProcess().TotalProcessorTime;
                    while (clock.ElapsedMilliseconds < seconds * 1000)
                    {
                        w.Left = d.Left + 100 + (int)(clock.ElapsedMilliseconds / 3 % 900);
                        Application.DoEvents();
                        Thread.Sleep(5);
                    }
                    stop.Set();
                    w.Left += 1; Application.DoEvents(); // one more change so the client leaves its read
                    client.Join(6000);
                    double used = (Process.GetCurrentProcess().TotalProcessorTime - cpu).TotalSeconds / clock.Elapsed.TotalSeconds / Environment.ProcessorCount * 100;
                    Console.WriteLine(w0 + "x" + h0 + ", " + (frames / (double)seconds).ToString("F1") + " fps, " + (bytes * 8 / seconds / 1000) + " kbit/s, CPU " + used.ToString("F0") + "%");
                    Console.WriteLine("H.264 encoder: " + encoder + " hardware=" + hardware + ", loopback control RTT=" + roundTripMs.ToString("F2") + " ms");
                    if (error != null) Console.WriteLine("client: " + error.GetType().Name);
                    Check(free ? "Free stream respects 1280x720 and 30 fps limits" : "extended monitor is streamed at its own size",
                        free ? w0 == 1280 && h0 == 720 && frames <= seconds * 30 + 2 : w0 == d.Width && h0 == d.Height);
                    Check("stream starts with a key frame and stays in order", firstKey && ordered && frames > seconds * 10 && error == null);
                }
            }
        }
        finally
        {
            if (useDriver) VirtualDisplay.Detach(output);
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
        if (useDriver)
            Check("saved Windows layout keeps the virtual monitor off after a restart", !DisplayTopology.IsActiveInSavedLayout(output));
        Check("physical monitor layout preserved and extra monitor removed",
            physicalBefore.SequenceEqual(ScreenCapture.ListOutputs().Select(o => o.ToString())));
        Console.WriteLine(failed == 0 ? "ALL PASS" : failed + " FAILED");
        return failed;
    }
}
