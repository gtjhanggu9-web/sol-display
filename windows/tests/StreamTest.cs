using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Security.Authentication;
using System.Text;
using System.Web.Script.Serialization;
using SolDisplay.Engine;
using SolDisplay.Net;
using SolDisplay.Streaming;

/// <summary>Streams a real display over TLS on loopback for a few seconds. Only the cursor is moved; no clicks or keys.</summary>
internal static class StreamTest
{
    [StructLayout(LayoutKind.Sequential)] private struct Pt { public int X, Y; }
    [DllImport("user32.dll")] private static extern bool GetCursorPos(out Pt p);
    [DllImport("user32.dll")] private static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] private static extern bool SetProcessDPIAware();

    private static int failed;
    private static void Check(string n, bool ok) { Console.WriteLine((ok ? "PASS " : "FAIL ") + n); if (!ok) failed++; }

    private static void Input(Channel c, double x, double y)
    {
        c.Send(MessageType.Input, Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(
            new Dictionary<string, object> { { "k", "move" }, { "x", x }, { "y", y } })));
    }

    private static int Main(string[] args)
    {
        SetProcessDPIAware();
        var outputs = ScreenCapture.ListOutputs();
        var target = args.Length > 0 ? outputs.First(delegate(DisplayOutput o) { return o.DeviceName == args[0]; }) : outputs[outputs.Count - 1];
        Console.WriteLine("streaming " + target);
        string dir = Path.Combine(Path.GetTempPath(), "sol-test-" + Guid.NewGuid().ToString("N"));
        Pt before; GetCursorPos(out before);
        try
        {
            var store = new DeviceStore(dir, null);
            string token = store.Trust("t", "Test", "test", false);
            using (var server = new SecureServer(PcIdentity.LoadOrCreate(dir), store, delegate { return null; },
                delegate(Channel ch, TrustedDevice d)
                {
                    new StreamSession(ch, target.DeviceName, 60, 12000000, delegate { return store.MayControlInput(d.Id); }).Run();
                }, null))
            {
                server.Start(IPAddress.Loopback, 0);
                var tcp = new TcpClient { NoDelay = true };
                tcp.Connect(IPAddress.Loopback, server.Port);
                tcp.ReceiveTimeout = 5000;
                var tls = new SslStream(tcp.GetStream(), false, delegate { return true; });
                tls.AuthenticateAsClient("pc", null, SslProtocols.Tls12, false);
                using (var c = new Channel(tcp, tls))
                {
                    c.ReceiveJson();
                    c.SendJson(new Dictionary<string, object> { { "t", "auth" }, { "id", "t" }, { "token", token } });
                    Check("ready", (string)c.ReceiveJson()["t"] == "ready");

                    SetCursorPos(before.X, before.Y);
                    Input(c, 0.5, 0.5);
                    System.Threading.Thread.Sleep(200);
                    Pt p; GetCursorPos(out p);
                    Check("input ignored while not permitted", !(p.X == target.Left + target.Width / 2 && p.Y == target.Top + target.Height / 2));
                    store.SetInputAllowed("t", true);

                    int frames = 0, w = 0, h = 0; long bytes = 0, lastSeq = 0; bool firstKey = false, ordered = true;
                    var clock = Stopwatch.StartNew();
                    while (clock.ElapsedMilliseconds < 5000)
                    {
                        // Cursor movement makes the screen change continuously.
                        double a = clock.ElapsedMilliseconds / 300.0;
                        Input(c, 0.5 + 0.2 * Math.Cos(a), 0.5 + 0.2 * Math.Sin(a));
                        Message m = c.Receive(8 * 1024 * 1024);
                        if (m.Type == MessageType.Control)
                        {
                            var j = Channel.ParseJson(m.Payload);
                            if ((string)j["t"] == "video") { w = (int)j["w"]; h = (int)j["h"]; }
                            continue;
                        }
                        long seq = 0;
                        for (int i = 1; i < 9; i++) seq = (seq << 8) | m.Payload[i];
                        if (frames == 0) firstKey = m.Payload[0] == 1;
                        ordered &= seq == lastSeq + 1;
                        lastSeq = seq; frames++; bytes += m.Payload.Length;
                        c.SendJson(new Dictionary<string, object> { { "t", "ack" }, { "n", seq } });
                    }
                    Console.WriteLine(w + "x" + h + ", " + (frames / 5.0).ToString("F1") + " fps, " + (bytes * 8 / 5000) + " kbit/s");
                    Check("display size announced", w == target.Width && h == target.Height);
                    Check("first frame is a key frame", firstKey);
                    Check("frames arrive in order", ordered && frames > 30);
                    Input(c, 0.25, 0.75);
                    System.Threading.Thread.Sleep(200);
                    GetCursorPos(out p);
                    Check("permitted input reaches the right display", Math.Abs(p.X - (target.Left + target.Width / 4)) <= 1 && Math.Abs(p.Y - (target.Top + target.Height * 3 / 4)) <= 1);
                }
            }
        }
        finally
        {
            SetCursorPos(before.X, before.Y);
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
        Console.WriteLine(failed == 0 ? "ALL PASS" : failed + " FAILED");
        return failed;
    }
}
