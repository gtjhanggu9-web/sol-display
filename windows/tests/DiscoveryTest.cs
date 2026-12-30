using System;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using SolDisplay.Net;

/// <summary>Checks discovery answers. "serve seconds" answers on loopback for the phone app's own test.</summary>
internal static class DiscoveryTest
{
    private static int failed;
    private static void Check(string n, bool ok) { Console.WriteLine((ok ? "PASS " : "FAIL ") + n); if (!ok) failed++; }

    private static int Main(string[] args)
    {
        if (args.Length == 2 && args[0] == "serve")
        {
            using (var s = DiscoveryResponder.TryStart(IPAddress.Loopback, DiscoveryResponder.DefaultPort, 47820))
            {
                if (s == null) return 1;
                Thread.Sleep(int.Parse(args[1]) * 1000);
            }
            return 0;
        }
        var q = new byte[DiscoveryResponder.QuestionSize];
        Encoding.ASCII.GetBytes("SOLD1?").CopyTo(q, 0);
        for (int i = 0; i < 16; i++) q[6 + i] = (byte)(i * 13);
        byte[] a = DiscoveryResponder.Answer(q, "PC", 47820);
        Check("answers a valid question and echoes its nonce", a != null && Encoding.UTF8.GetString(a).Contains(Convert.ToBase64String(q, 6, 16)));
        Check("answer is never larger than the question", a.Length <= q.Length && DiscoveryResponder.Answer(q, new string('x', 300), 1) == null);
        Check("ignores a short question", DiscoveryResponder.Answer(new byte[20], "PC", 1) == null);
        q[0] = 0;
        Check("ignores unrelated traffic", DiscoveryResponder.Answer(q, "PC", 1) == null);
        Check("local senders only", DiscoveryResponder.IsLocal(IPAddress.Parse("192.168.0.5")) && DiscoveryResponder.IsLocal(IPAddress.Parse("172.31.0.1"))
            && !DiscoveryResponder.IsLocal(IPAddress.Parse("8.8.8.8")) && !DiscoveryResponder.IsLocal(IPAddress.Parse("172.32.0.1")));
        using (var s = DiscoveryResponder.TryStart(IPAddress.Loopback, 0, 5555))
        using (var c = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0)))
        {
            q[0] = (byte)'S';
            c.Client.ReceiveTimeout = 2000;
            c.Send(q, q.Length, new IPEndPoint(IPAddress.Loopback, s.Port));
            var from = new IPEndPoint(IPAddress.Any, 0);
            Check("works over the network", Encoding.UTF8.GetString(c.Receive(ref from)).Contains("5555"));
        }
        Console.WriteLine(failed == 0 ? "ALL PASS" : failed + " FAILED");
        return failed;
    }
}
