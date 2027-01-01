using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Threading;
using SolDisplay.Net;

/// <summary>Runs the real server on loopback and attacks it. Prints no secrets.</summary>
internal static class SecurityTests
{
    private static int failed;
    private static DateTimeOffset clock = DateTimeOffset.UtcNow;
    private static readonly DateTimeOffset Start = clock;
    private static ApprovalResult answer;
    private static ApprovalRequest asked;
    private static int approvals;

    private static void Check(string name, bool ok)
    {
        Console.WriteLine((ok ? "PASS " : "FAIL ") + name);
        if (!ok) failed++;
    }

    private static byte[] Rand(int n)
    {
        var b = new byte[n];
        using (var r = RandomNumberGenerator.Create()) r.GetBytes(b);
        return b;
    }

    private static Dictionary<string, object> D(params object[] kv)
    {
        var d = new Dictionary<string, object>();
        for (int i = 0; i < kv.Length; i += 2) d[(string)kv[i]] = kv[i + 1];
        return d;
    }

    private sealed class Phone : IDisposable
    {
        public Channel Channel;
        public byte[] Nonce, Fingerprint;

        public Phone(int port)
        {
            var tcp = new TcpClient();
            tcp.Connect(IPAddress.Loopback, port);
            tcp.ReceiveTimeout = 5000;
            var tls = new SslStream(tcp.GetStream(), false, delegate(object s, X509Certificate c, X509Chain ch, SslPolicyErrors e)
            {
                Fingerprint = PcIdentity.Fingerprint(c);
                return true;
            });
            tls.AuthenticateAsClient("pc", null, SslProtocols.Tls12, false);
            Channel = new Channel(tcp, tls);
            Nonce = Convert.FromBase64String((string)Channel.ReceiveJson()["nonce"]);
        }

        public Dictionary<string, object> Ask(Dictionary<string, object> m) { Channel.SendJson(m); return Channel.ReceiveJson(); }
        public void Dispose() { Channel.Dispose(); }
    }

    private static bool IsError(Dictionary<string, object> m, string code)
    {
        return (string)m["t"] == "error" && (string)m["code"] == code;
    }

    private static Dictionary<string, object> Qr(Phone p, byte[] secret, string id)
    {
        return D("t", "pairQr", "id", id, "name", "Test\u202Ephone", "platform", "android",
            "proof", Convert.ToBase64String(SecureServer.QrProof(secret, p.Nonce, id, p.Fingerprint)));
    }

    private static bool Refused(int port)
    {
        try { using (new Phone(port)) return false; }
        catch (IOException) { return true; }
        catch (SocketException) { return true; }
    }

    private static int Main()
    {
        string dir = Path.Combine(Path.GetTempPath(), "sol-test-" + Guid.NewGuid().ToString("N"));
        Func<DateTimeOffset> now = delegate { return clock; };
        try
        {
            // Version 7+ codes also need alignment patterns on the timing lines, or scanners cannot read them.
            var qr = QrCode.Encode(new string('a', 134));
            Check("QR alignment patterns complete", qr.GetLength(0) == 49 && qr[24, 4] && qr[24, 6] && !qr[24, 5] && !qr[23, 6] && qr[4, 24] && qr[6, 24] && !qr[5, 24] && !qr[6, 23]);
            var cert = PcIdentity.LoadOrCreate(dir);
            var again = PcIdentity.LoadOrCreate(dir);
            Check("PC identity is stable across restarts", cert.Thumbprint == again.Thumbprint);
            var store = new DeviceStore(dir, now);
            var served = new AutoResetEvent(false);
            var log = new StringBuilder();
            using (var server = new SecureServer(cert, store,
                delegate(ApprovalRequest r) { asked = r; approvals++; return answer; },
                delegate(Channel c, TrustedDevice d) { served.Set(); while (true) c.Receive(4096); }, now))
            {
                server.Log = delegate(string s) { lock (log) log.AppendLine(s); };
                server.HandshakeTimeoutMs = 1500;
                server.Start(IPAddress.Loopback, 0);
                string token;

                // Each group moves the clock on so the failure limit is tested on its own below.
                byte[] secret = server.NewQrTicket().Secret;
                using (var p = new Phone(server.Port)) Check("wrong QR secret rejected", IsError(p.Ask(Qr(p, Rand(16), "a")), "qr_invalid"));
                Check("no prompt for a wrong QR secret", approvals == 0);

                answer = new ApprovalResult { Approved = false };
                using (var p = new Phone(server.Port)) Check("denied on PC stays denied", IsError(p.Ask(Qr(p, secret, "a")), "denied"));
                Check("denied device is not stored", store.List().Count == 0);

                answer = new ApprovalResult { Approved = true, AllowInput = false };
                using (var p = new Phone(server.Port)) Check("QR secret cannot be reused", IsError(p.Ask(Qr(p, secret, "a")), "qr_invalid"));

                secret = server.NewQrTicket().Secret;
                clock = clock.AddMinutes(3);
                using (var p = new Phone(server.Port)) Check("expired QR rejected", IsError(p.Ask(Qr(p, secret, "a")), "qr_invalid"));

                secret = server.NewQrTicket().Secret;
                clock = clock.AddSeconds(61);
                Dictionary<string, object> captured;
                using (var p = new Phone(server.Port))
                {
                    captured = Qr(p, secret, "a");
                    var r = p.Ask(captured);
                    Check("approved QR pairing issues a token", (string)r["t"] == "paired");
                    token = (string)r["token"];
                    var ready = p.Channel.ReceiveJson();
                    Check("input stays off unless allowed", (string)ready["t"] == "ready" && !(bool)ready["input"] && !store.MayControlInput("a"));
                }
                Check("bidi characters removed from device name", asked.DeviceName == "Testphone");
                server.NewQrTicket();
                using (var p = new Phone(server.Port)) Check("replayed pairing message rejected", IsError(p.Ask(captured), "qr_invalid"));

                string raw = Encoding.UTF8.GetString(File.ReadAllBytes(Path.Combine(dir, "devices.bin")));
                Check("device file is encrypted", !raw.Contains("TokenHash") && !raw.Contains(token));

                using (var p = new Phone(server.Port)) Check("valid token connects", (string)p.Ask(D("t", "auth", "id", "a", "token", token))["t"] == "ready");
                using (var p = new Phone(server.Port)) Check("forged token rejected", IsError(p.Ask(D("t", "auth", "id", "a", "token", Convert.ToBase64String(Rand(32)))), "unauthorized"));
                using (var p = new Phone(server.Port)) Check("token of another device rejected", IsError(p.Ask(D("t", "auth", "id", "b", "token", token)), "unauthorized"));

                clock = clock.AddSeconds(61);
                using (var p = new Phone(server.Port))
                {
                    byte[] mine = Rand(32);
                    var r = p.Ask(D("t", "pairCode", "id", "c", "name", "Tab", "platform", "ios",
                        "commit", Convert.ToBase64String(CommitOf(mine))));
                    string code = SecureServer.PairingCode(p.Fingerprint, mine, Convert.FromBase64String((string)r["nonce"]));
                    var done = p.Ask(D("t", "open", "nonce", Convert.ToBase64String(mine)));
                    Check("code pairing shows the same code on both sides", (string)done["t"] == "paired" && asked.Code == code);
                    Check("a different certificate gives a different code", SecureServer.PairingCode(Rand(32), mine, Convert.FromBase64String((string)r["nonce"])) != code);
                }
                using (var p = new Phone(server.Port))
                {
                    p.Ask(D("t", "pairCode", "id", "d", "name", "X", "platform", "ios", "commit", Convert.ToBase64String(CommitOf(Rand(32)))));
                    Check("changed nonce after commit rejected", IsError(p.Ask(D("t", "open", "nonce", Convert.ToBase64String(Rand(32)))), "commit_mismatch"));
                }

                served.Reset();
                using (var p = new Phone(server.Port))
                {
                    p.Ask(D("t", "auth", "id", "a", "token", token));
                    served.WaitOne(3000);
                    server.Revoke("a");
                    bool closed = false;
                    try { p.Channel.Receive(4096); } catch (IOException) { closed = true; }
                    Check("revoking drops the live connection", closed);
                }
                using (var p = new Phone(server.Port)) Check("revoked token rejected", IsError(p.Ask(D("t", "auth", "id", "a", "token", token)), "unauthorized"));

                clock = clock.AddSeconds(61);
                string expiring = store.Trust("e", "E", "android", true);
                clock = clock.AddDays(31);
                using (var p = new Phone(server.Port)) Check("token expires after 30 idle days", IsError(p.Ask(D("t", "auth", "id", "e", "token", expiring)), "unauthorized"));

                clock = clock.AddSeconds(61);
                using (var p = new Phone(server.Port))
                {
                    bool closed = false;
                    try { p.Channel.Send(MessageType.Control, new byte[Channel.MaxControl + 1]); p.Channel.ReceiveJson(); }
                    catch (IOException) { closed = true; }
                    Check("oversized message closes the connection", closed);
                }
                using (var p = new Phone(server.Port))
                {
                    var t = DateTime.UtcNow;
                    bool closed = false;
                    try { p.Channel.Receive(4096); } catch (IOException) { closed = true; }
                    Check("silent client is dropped at the deadline", closed && (DateTime.UtcNow - t).TotalSeconds < 4);
                }

                clock = clock.AddSeconds(61);
                for (int i = 0; i < 5; i++)
                    using (var p = new Phone(server.Port)) p.Ask(D("t", "auth", "id", "a", "token", Convert.ToBase64String(Rand(32))));
                Check("address blocked after five failures", Refused(server.Port));
                Check("still blocked on later attempts", Refused(server.Port) && Refused(server.Port));
                clock = clock.AddSeconds(61);
                Check("block ends after a minute", !Refused(server.Port));

                bool plain = false;
                using (var tcp = new TcpClient())
                {
                    tcp.Connect(IPAddress.Loopback, server.Port);
                    tcp.ReceiveTimeout = 4000;
                    var s = tcp.GetStream();
                    byte[] hello = Encoding.ASCII.GetBytes("GET / HTTP/1.1\r\n\r\n");
                    s.Write(hello, 0, hello.Length);
                    var buffer = new byte[256];
                    int total = 0, n;
                    try { while ((n = s.Read(buffer, 0, 256)) > 0) total += n; } catch (IOException) { }
                    plain = !Encoding.ASCII.GetString(buffer).Contains("nonce") && total < 64;
                }
                Check("unencrypted client gets no data", plain);
                lock (log) Check("log contains no token", !log.ToString().Contains(token) && !log.ToString().Contains(expiring));
            }
        }
        finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
        Console.WriteLine(failed == 0 ? "ALL PASS" : failed + " FAILED");
        return failed;
    }

    private static byte[] CommitOf(byte[] b) { using (var h = SHA256.Create()) return h.ComputeHash(b); }
}
