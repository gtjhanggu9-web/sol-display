using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace SolDisplay.Net
{
    public enum MessageType : byte { Control = 1, Input = 2, Video = 3 }

    public sealed class Message
    {
        public MessageType Type;
        public byte[] Payload;
    }

    /// <summary>Length-prefixed messages over TLS: [u32 big-endian size][u8 type][payload].</summary>
    public sealed class Channel : IDisposable
    {
        public const int MaxControl = 16 * 1024;
        private readonly Stream stream;
        private readonly TcpClient client;
        private readonly object writeGate = new object();

        public Channel(TcpClient client, Stream stream) { this.client = client; this.stream = stream; }

        public void Send(MessageType type, byte[] payload)
        {
            var packet = new byte[5 + payload.Length];
            int n = payload.Length;
            packet[0] = (byte)(n >> 24); packet[1] = (byte)(n >> 16); packet[2] = (byte)(n >> 8); packet[3] = (byte)n;
            packet[4] = (byte)type;
            Buffer.BlockCopy(payload, 0, packet, 5, n);
            lock (writeGate) stream.Write(packet, 0, packet.Length);
        }

        public void SendJson(object o) { Send(MessageType.Control, Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(o))); }

        public Message Receive(int maxPayload)
        {
            byte[] head = ReadExact(5);
            long n = ((long)head[0] << 24) | ((long)head[1] << 16) | ((long)head[2] << 8) | head[3];
            if (n > maxPayload) throw new InvalidDataException("Message too large");
            return new Message { Type = (MessageType)head[4], Payload = ReadExact((int)n) };
        }

        public Dictionary<string, object> ReceiveJson()
        {
            Message m = Receive(MaxControl);
            if (m.Type != MessageType.Control) throw new InvalidDataException("Control message expected");
            return ParseJson(m.Payload);
        }

        public static Dictionary<string, object> ParseJson(byte[] payload)
        {
            try
            {
                var s = new JavaScriptSerializer { RecursionLimit = 8, MaxJsonLength = MaxControl };
                var d = s.DeserializeObject(Encoding.UTF8.GetString(payload)) as Dictionary<string, object>;
                if (d != null) return d;
            }
            catch (ArgumentException) { }
            catch (InvalidOperationException) { }
            throw new InvalidDataException("Malformed message");
        }

        private byte[] ReadExact(int n)
        {
            var b = new byte[n];
            int got = 0;
            while (got < n)
            {
                int r = stream.Read(b, got, n - got);
                if (r <= 0) throw new EndOfStreamException();
                got += r;
            }
            return b;
        }

        public void SetTimeout(int milliseconds) { client.ReceiveTimeout = milliseconds; client.SendTimeout = 10000; }

        public void Dispose() { client.Close(); }
    }

    public sealed class ApprovalRequest
    {
        public string DeviceName, Platform, Address;
        /// <summary>Six digits to compare with the phone, or null after a QR scan.</summary>
        public string Code;
    }

    public sealed class ApprovalResult
    {
        public bool Approved;
        public bool AllowInput;
    }

    public sealed class QrTicket
    {
        public byte[] Secret;
        public DateTimeOffset Expires;
    }

    /// <summary>Accepts TLS connections and hands over only devices the PC user has approved.</summary>
    public sealed class SecureServer : IDisposable
    {
        public const int ProtocolVersion = 1;
        private const int MaxPending = 8, MaxFailures = 5;
        private static readonly TimeSpan BlockTime = TimeSpan.FromSeconds(60);

        private readonly X509Certificate2 identity;
        private readonly byte[] fingerprint;
        private readonly DeviceStore store;
        private readonly Func<ApprovalRequest, ApprovalResult> approve;
        private readonly Action<Channel, TrustedDevice> serve;
        private readonly Func<DateTimeOffset> now;
        private readonly object gate = new object();
        private readonly Dictionary<string, List<DateTimeOffset>> failures = new Dictionary<string, List<DateTimeOffset>>();
        private readonly List<KeyValuePair<string, Channel>> live = new List<KeyValuePair<string, Channel>>();
        private readonly SemaphoreSlim approvalSlot = new SemaphoreSlim(1, 1);
        private TcpListener listener;
        private QrTicket ticket;
        private int pending;
        private volatile bool stopped;

        public int Port { get; private set; }
        public int HandshakeTimeoutMs = 10000;
        /// <summary>Receives event names only; never secrets, tokens or screen content.</summary>
        public Action<string> Log = delegate { };

        public SecureServer(X509Certificate2 identity, DeviceStore store,
            Func<ApprovalRequest, ApprovalResult> approve, Action<Channel, TrustedDevice> serve, Func<DateTimeOffset> clock)
        {
            this.identity = identity; this.store = store; this.approve = approve; this.serve = serve;
            fingerprint = PcIdentity.Fingerprint(identity);
            now = clock ?? delegate { return DateTimeOffset.UtcNow; };
        }

        public void Start(IPAddress address, int port)
        {
            listener = new TcpListener(address, port);
            listener.Start(16);
            Port = ((IPEndPoint)listener.LocalEndpoint).Port;
            new Thread(AcceptLoop) { IsBackground = true, Name = "accept" }.Start();
        }

        /// <summary>Creates a one-use QR secret valid for two minutes; an earlier one stops working.</summary>
        public QrTicket NewQrTicket()
        {
            lock (gate) return ticket = new QrTicket { Secret = CryptoUtil.Random(16), Expires = now().AddMinutes(2) };
        }

        /// <summary>Removes trust and drops the device's open connections immediately.</summary>
        public void Revoke(string deviceId)
        {
            store.Remove(deviceId);
            List<Channel> drop;
            lock (gate) drop = live.Where(delegate(KeyValuePair<string, Channel> p) { return p.Key == deviceId; })
                .Select(delegate(KeyValuePair<string, Channel> p) { return p.Value; }).ToList();
            foreach (var c in drop) c.Dispose();
        }

        private void AcceptLoop()
        {
            while (!stopped)
            {
                TcpClient client;
                try { client = listener.AcceptTcpClient(); }
                catch (SocketException) { if (stopped) return; continue; }
                catch (ObjectDisposedException) { return; }
                catch (InvalidOperationException) { return; }
                string address = ((IPEndPoint)client.Client.RemoteEndPoint).Address.ToString();
                if (IsBlocked(address)) { client.Close(); continue; }
                if (Interlocked.Increment(ref pending) > MaxPending)
                {
                    Interlocked.Decrement(ref pending);
                    client.Close();
                    continue;
                }
                new Thread(delegate() { Handle(client, address); }) { IsBackground = true, Name = "client" }.Start();
            }
        }

        private bool IsBlocked(string address)
        {
            lock (gate)
            {
                List<DateTimeOffset> f;
                if (!failures.TryGetValue(address, out f)) return false;
                f.RemoveAll(delegate(DateTimeOffset t) { return now() - t > BlockTime; });
                if (f.Count == 0) failures.Remove(address);
                return f.Count >= MaxFailures;
            }
        }

        private void AddFailure(string address)
        {
            lock (gate)
            {
                List<DateTimeOffset> f;
                if (!failures.TryGetValue(address, out f)) failures[address] = f = new List<DateTimeOffset>();
                f.Add(now());
            }
        }

        private void Handle(TcpClient client, string address)
        {
            bool counted = true;
            Channel channel = null;
            Timer deadline = null;
            try
            {
                client.NoDelay = true;
                client.ReceiveTimeout = client.SendTimeout = HandshakeTimeoutMs;
                // Overall deadline: per-read timeouts alone would let a slow client hold a slot forever.
                deadline = new Timer(delegate { client.Close(); }, null, HandshakeTimeoutMs, Timeout.Infinite);
                var tls = new SslStream(client.GetStream(), false);
                tls.AuthenticateAsServer(identity, false, SslProtocols.Tls12, false);
                channel = new Channel(client, tls);

                TrustedDevice device = Authenticate(channel, address, deadline);
                deadline.Dispose();
                Interlocked.Decrement(ref pending);
                counted = false;
                if (device == null) return;

                var entry = new KeyValuePair<string, Channel>(device.Id, channel);
                lock (gate) live.Add(entry);
                try
                {
                    // Trust may have been revoked between authentication and registration.
                    if (!store.List().Any(delegate(TrustedDevice d) { return d.Id == device.Id; })) return;
                    channel.SetTimeout(15000);
                    channel.SendJson(new Dictionary<string, object> { { "t", "ready" }, { "input", device.AllowInput } });
                    Log("connected");
                    serve(channel, device);
                }
                finally { lock (gate) live.Remove(entry); }
            }
            catch (IOException) { Log("connection closed"); }
            catch (AuthenticationException) { Log("tls handshake failed"); }
            catch (ObjectDisposedException) { Log("connection closed"); }
            catch (SocketException) { Log("connection closed"); }
            catch (InvalidDataException) { AddFailure(address); Log("invalid message"); }
            catch (InvalidOperationException) { Log("connection closed"); }
            finally
            {
                if (deadline != null) deadline.Dispose();
                if (counted) Interlocked.Decrement(ref pending);
                if (channel != null) channel.Dispose();
                client.Close();
            }
        }

        private static string Text(Dictionary<string, object> m, string key, int max)
        {
            object v;
            string s = m.TryGetValue(key, out v) ? v as string : null;
            if (string.IsNullOrEmpty(s) || s.Length > max) throw new InvalidDataException("Invalid " + key);
            return s;
        }

        /// <summary>Device names are shown in the approval prompt, so control and bidi characters are removed.</summary>
        private static string SafeName(string s)
        {
            var clean = new string(s.Where(delegate(char c)
            {
                return !char.IsControl(c) && char.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.Format;
            }).ToArray()).Trim();
            return clean.Length == 0 ? "?" : clean;
        }

        private TrustedDevice Authenticate(Channel channel, string address, Timer deadline)
        {
            byte[] nonce = CryptoUtil.Random(32);
            channel.SendJson(new Dictionary<string, object>
            {
                { "t", "hello" }, { "proto", ProtocolVersion }, { "minProto", 1 },
                { "name", Environment.MachineName }, { "nonce", Convert.ToBase64String(nonce) }
            });
            var m = channel.ReceiveJson();
            string kind = Text(m, "t", 16);
            string id = Text(m, "id", 64);

            if (kind == "auth")
            {
                var known = store.Authenticate(id, Text(m, "token", 64));
                if (known == null) Reject(channel, address, "unauthorized");
                return known;
            }

            var request = new ApprovalRequest
            {
                DeviceName = SafeName(Text(m, "name", 64)), Platform = SafeName(Text(m, "platform", 16)), Address = address
            };
            if (kind == "pairQr")
            {
                byte[] proof = CryptoUtil.FromBase64(Text(m, "proof", 64), 32);
                if (!ConsumeTicket(proof, nonce, id)) { Reject(channel, address, "qr_invalid"); return null; }
            }
            else if (kind == "pairCode")
            {
                // The phone commits to its nonce first, so a man in the middle cannot search for matching codes.
                byte[] commit = CryptoUtil.FromBase64(Text(m, "commit", 64), 32);
                if (commit == null) throw new InvalidDataException("Invalid commit");
                byte[] mine = CryptoUtil.Random(32);
                channel.SendJson(new Dictionary<string, object> { { "t", "reveal" }, { "nonce", Convert.ToBase64String(mine) } });
                var open = channel.ReceiveJson();
                byte[] theirs = CryptoUtil.FromBase64(Text(open, "nonce", 64), 32);
                if (theirs == null || !CryptoUtil.FixedEquals(CryptoUtil.Sha256(theirs), commit))
                {
                    Reject(channel, address, "commit_mismatch");
                    return null;
                }
                request.Code = PairingCode(fingerprint, theirs, mine);
            }
            else throw new InvalidDataException("Unknown request");

            if (!approvalSlot.Wait(0)) { channel.SendJson(Error("busy")); return null; }
            ApprovalResult result;
            try
            {
                deadline.Change(90000, Timeout.Infinite); // time for a person to answer
                result = approve(request);
            }
            finally { approvalSlot.Release(); }
            if (result == null || !result.Approved) { Reject(channel, address, "denied"); return null; }

            string token = store.Trust(id, request.DeviceName, request.Platform, result.AllowInput);
            channel.SendJson(new Dictionary<string, object> { { "t", "paired" }, { "token", token } });
            return store.Authenticate(id, token);
        }

        private bool ConsumeTicket(byte[] proof, byte[] nonce, string id)
        {
            lock (gate)
            {
                if (ticket == null || proof == null) return false;
                if (now() >= ticket.Expires) { ticket = null; return false; }
                if (!CryptoUtil.FixedEquals(QrProof(ticket.Secret, nonce, id, fingerprint), proof)) return false;
                ticket = null;
                return true;
            }
        }

        public static byte[] QrProof(byte[] secret, byte[] nonce, string id, byte[] fingerprint)
        {
            using (var h = new HMACSHA256(secret))
                return h.ComputeHash(Encoding.UTF8.GetBytes("sol-pair-v1").Concat(nonce).Concat(fingerprint)
                    .Concat(Encoding.UTF8.GetBytes(id)).ToArray());
        }

        public static string PairingCode(byte[] fingerprint, byte[] phoneNonce, byte[] pcNonce)
        {
            byte[] h = CryptoUtil.Sha256(Encoding.UTF8.GetBytes("sol-code-v1"), fingerprint, phoneNonce, pcNonce);
            uint n = ((uint)h[0] << 24) | ((uint)h[1] << 16) | ((uint)h[2] << 8) | h[3];
            return (n % 1000000).ToString("D6");
        }

        private static Dictionary<string, object> Error(string code)
        {
            return new Dictionary<string, object> { { "t", "error" }, { "code", code } };
        }

        private void Reject(Channel channel, string address, string code)
        {
            AddFailure(address);
            Log("rejected: " + code);
            channel.SendJson(Error(code));
        }

        public void Dispose()
        {
            stopped = true;
            if (listener != null) listener.Stop();
            List<Channel> drop;
            lock (gate) drop = live.Select(delegate(KeyValuePair<string, Channel> p) { return p.Value; }).ToList();
            foreach (var c in drop) c.Dispose();
        }
    }
}
