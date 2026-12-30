using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Web.Script.Serialization;

namespace SolDisplay.Net
{
    internal static class CryptoUtil
    {
        public static byte[] Random(int n)
        {
            var b = new byte[n];
            using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(b);
            return b;
        }

        public static byte[] Sha256(params byte[][] parts)
        {
            using (var h = SHA256.Create())
            {
                foreach (var p in parts) h.TransformBlock(p, 0, p.Length, null, 0);
                h.TransformFinalBlock(new byte[0], 0, 0);
                return h.Hash;
            }
        }

        public static bool FixedEquals(byte[] a, byte[] b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            int diff = 0;
            for (int i = 0; i < a.Length; i++) diff |= a[i] ^ b[i];
            return diff == 0;
        }

        public static byte[] FromBase64(string s, int expectedLength)
        {
            if (s == null || s.Length > 128) return null;
            try
            {
                var b = Convert.FromBase64String(s);
                return b.Length == expectedLength ? b : null;
            }
            catch (FormatException) { return null; }
        }

        /// <summary>Writes a file readable only by this Windows user (DPAPI), replacing it atomically.</summary>
        public static void WriteProtected(string path, byte[] data)
        {
            byte[] sealedData = ProtectedData.Protect(data, null, DataProtectionScope.CurrentUser);
            string temp = path + ".tmp";
            File.WriteAllBytes(temp, sealedData);
            if (File.Exists(path)) File.Replace(temp, path, null); else File.Move(temp, path);
        }

        public static byte[] ReadProtected(string path)
        {
            return ProtectedData.Unprotect(File.ReadAllBytes(path), null, DataProtectionScope.CurrentUser);
        }
    }

    /// <summary>This PC's TLS identity. The key is made on first run and never leaves the PC.</summary>
    public static class PcIdentity
    {
        public static X509Certificate2 LoadOrCreate(string folder)
        {
            Directory.CreateDirectory(folder);
            string path = Path.Combine(folder, "identity.bin");
            if (!File.Exists(path))
            {
                using (var key = new RSACng(2048))
                {
                    var request = new CertificateRequest("CN=Sol Display PC", key, HashAlgorithmName.SHA256,
                        RSASignaturePadding.Pkcs1);
                    using (var cert = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1),
                        DateTimeOffset.UtcNow.AddYears(20)))
                    {
                        byte[] pfx = cert.Export(X509ContentType.Pfx);
                        CryptoUtil.WriteProtected(path, pfx);
                        Array.Clear(pfx, 0, pfx.Length);
                    }
                }
            }
            byte[] stored = CryptoUtil.ReadProtected(path);
            try { return new X509Certificate2(stored, (string)null, X509KeyStorageFlags.UserKeySet); }
            finally { Array.Clear(stored, 0, stored.Length); }
        }

        public static byte[] Fingerprint(X509Certificate cert) { return CryptoUtil.Sha256(cert.GetRawCertData()); }
    }

    public sealed class TrustedDevice
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string Platform { get; set; }
        /// <summary>SHA-256 of the access token; the token itself is stored only on the phone.</summary>
        public string TokenHash { get; set; }
        public long ExpiresUnix { get; set; }
        public long LastSeenUnix { get; set; }
        public bool AllowInput { get; set; }
    }

    public sealed class DeviceStore
    {
        public static readonly TimeSpan IdleLifetime = TimeSpan.FromDays(30);
        private readonly string path;
        private readonly Func<DateTimeOffset> now;
        private readonly object gate = new object();
        private readonly List<TrustedDevice> devices;

        public DeviceStore(string folder, Func<DateTimeOffset> clock)
        {
            Directory.CreateDirectory(folder);
            path = Path.Combine(folder, "devices.bin");
            now = clock ?? delegate { return DateTimeOffset.UtcNow; };
            devices = File.Exists(path)
                ? new JavaScriptSerializer().Deserialize<List<TrustedDevice>>(Encoding.UTF8.GetString(CryptoUtil.ReadProtected(path)))
                : new List<TrustedDevice>();
        }

        private void Save()
        {
            CryptoUtil.WriteProtected(path, Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(devices)));
        }

        /// <summary>Trusts a device and returns its new token. Any earlier token for it stops working.</summary>
        public string Trust(string id, string name, string platform, bool allowInput)
        {
            byte[] token = CryptoUtil.Random(32);
            lock (gate)
            {
                devices.RemoveAll(delegate(TrustedDevice d) { return d.Id == id; });
                devices.Add(new TrustedDevice
                {
                    Id = id, Name = name, Platform = platform, AllowInput = allowInput,
                    TokenHash = Convert.ToBase64String(CryptoUtil.Sha256(token)),
                    LastSeenUnix = now().ToUnixTimeSeconds(),
                    ExpiresUnix = now().Add(IdleLifetime).ToUnixTimeSeconds()
                });
                Save();
            }
            return Convert.ToBase64String(token);
        }

        /// <summary>Returns the device when the token is valid and unexpired, and renews its lifetime.</summary>
        public TrustedDevice Authenticate(string id, string token)
        {
            byte[] raw = CryptoUtil.FromBase64(token, 32);
            if (raw == null) return null;
            lock (gate)
            {
                var d = devices.FirstOrDefault(delegate(TrustedDevice x) { return x.Id == id; });
                if (d == null || !CryptoUtil.FixedEquals(CryptoUtil.Sha256(raw), Convert.FromBase64String(d.TokenHash))) return null;
                if (now().ToUnixTimeSeconds() >= d.ExpiresUnix) return null;
                d.LastSeenUnix = now().ToUnixTimeSeconds();
                d.ExpiresUnix = now().Add(IdleLifetime).ToUnixTimeSeconds();
                Save();
                return d;
            }
        }

        public bool MayControlInput(string id)
        {
            lock (gate)
            {
                var d = devices.FirstOrDefault(delegate(TrustedDevice x) { return x.Id == id; });
                return d != null && d.AllowInput;
            }
        }

        public void SetInputAllowed(string id, bool allowed)
        {
            lock (gate)
            {
                foreach (var d in devices) if (d.Id == id) d.AllowInput = allowed;
                Save();
            }
        }

        public bool Remove(string id)
        {
            lock (gate)
            {
                bool removed = devices.RemoveAll(delegate(TrustedDevice d) { return d.Id == id; }) > 0;
                if (removed) Save();
                return removed;
            }
        }

        public List<TrustedDevice> List() { lock (gate) return new List<TrustedDevice>(devices); }
    }
}
