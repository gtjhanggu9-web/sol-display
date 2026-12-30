using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace SolDisplay.Net
{
    /// <summary>
    /// Tells phones on the local network that this PC runs the program. Reveals only the PC name and port;
    /// it grants nothing, and pairing still verifies the PC's certificate.
    /// </summary>
    public sealed class DiscoveryResponder : IDisposable
    {
        public const int DefaultPort = 47821;
        public const int QuestionSize = 256;
        private static readonly byte[] Magic = Encoding.ASCII.GetBytes("SOLD1?");
        private readonly UdpClient socket;
        private readonly int servicePort;
        private volatile bool stopped;

        public int Port { get { return ((IPEndPoint)socket.Client.LocalEndPoint).Port; } }

        private DiscoveryResponder(UdpClient socket, int servicePort)
        {
            this.socket = socket; this.servicePort = servicePort;
            new Thread(Loop) { IsBackground = true, Name = "discovery" }.Start();
        }

        /// <summary>Returns null when the port is taken; connecting by address keeps working.</summary>
        public static DiscoveryResponder TryStart(IPAddress address, int port, int servicePort)
        {
            try { return new DiscoveryResponder(new UdpClient(new IPEndPoint(address, port)), servicePort); }
            catch (SocketException) { return null; }
        }

        /// <summary>Private and link-local senders only, so the PC never answers the internet.</summary>
        public static bool IsLocal(IPAddress a)
        {
            if (a.AddressFamily != AddressFamily.InterNetwork) return false;
            byte[] b = a.GetAddressBytes();
            return b[0] == 10 || b[0] == 127 || (b[0] == 172 && b[1] >= 16 && b[1] < 32) || (b[0] == 192 && b[1] == 168) || (b[0] == 169 && b[1] == 254);
        }

        /// <summary>The answer to a question, or null when it must be ignored. Never longer than the question.</summary>
        public static byte[] Answer(byte[] question, string pcName, int servicePort)
        {
            if (question.Length != QuestionSize) return null;
            for (int i = 0; i < Magic.Length; i++) if (question[i] != Magic[i]) return null;
            byte[] reply = Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(new Dictionary<string, object>
            {
                { "name", pcName }, { "port", servicePort }, { "n", Convert.ToBase64String(question, Magic.Length, 16) }
            }));
            return reply.Length <= QuestionSize ? reply : null;
        }

        private void Loop()
        {
            while (!stopped)
            {
                try
                {
                    var from = new IPEndPoint(IPAddress.Any, 0);
                    byte[] question = socket.Receive(ref from);
                    if (!IsLocal(from.Address)) continue;
                    byte[] reply = Answer(question, Environment.MachineName, servicePort);
                    if (reply != null) socket.Send(reply, reply.Length, from);
                }
                catch (SocketException) { if (stopped) return; Thread.Sleep(50); }
                catch (ObjectDisposedException) { return; }
            }
        }

        public void Dispose() { stopped = true; socket.Close(); }
    }
}
