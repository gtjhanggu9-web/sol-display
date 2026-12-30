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
        var output = ForcedDisplay.FindOutput();
        if (output == null) { Console.WriteLine("SKIP no output can be forced on this PC"); return 2; }
        string dir = Path.Combine(Path.GetTempPath(), "sol-test-" + Guid.NewGuid().ToString("N"));
        try
        {
            using (var extra = new ForcedDisplay(output, 1920, 1080))
            using (var w = new Probe { FormBorderStyle = FormBorderStyle.None, StartPosition = FormStartPosition.Manual, BackColor = Color.SteelBlue })
            {
                Thread.Sleep(1000);
                var d = ScreenCapture.ListOutputs().First(delegate(DisplayOutput o) { return o.DeviceName == extra.DeviceName; });
                w.Bounds = new Rectangle(d.Left + 100, d.Top + 100, 800, 600);
                w.Show();
                var store = new DeviceStore(dir, null);
                string token = store.Trust("t", "Test", "test", false);
                using (var server = new SecureServer(PcIdentity.LoadOrCreate(dir), store, delegate { return null; },
                    delegate(Channel ch, TrustedDevice t) { new StreamSession(ch, d.DeviceName, 60, 12000000, delegate { return false; }).Run(); }, null))
                {
                    server.Start(IPAddress.Loopback, 0);
                    int frames = 0, w0 = 0, h0 = 0; long bytes = 0, last = 0; bool firstKey = false, ordered = true;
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
                                while (!stop.WaitOne(0))
                                {
                                    Message m = c.Receive(8 * 1024 * 1024);
                                    if (m.Type == MessageType.Control)
                                    {
                                        var j = Channel.ParseJson(m.Payload);
                                        if ((string)j["t"] == "video") { w0 = (int)j["w"]; h0 = (int)j["h"]; }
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
                        catch (Exception e) { error = e; }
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
                    if (error != null) Console.WriteLine("client: " + error.GetType().Name);
                    Check("extended monitor is streamed at its own size", w0 == d.Width && h0 == d.Height);
                    Check("stream starts with a key frame and stays in order", firstKey && ordered && frames > seconds * 10 && error == null);
                }
            }
        }
        finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
        Check("extra monitor removed afterwards", ScreenCapture.ListOutputs().Count == 2 || ForcedDisplay.FindOutput() != null);
        Console.WriteLine(failed == 0 ? "ALL PASS" : failed + " FAILED");
        return failed;
    }
}
