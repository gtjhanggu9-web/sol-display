using System;
using System.IO;
using System.Net;
using System.Threading;
using SolDisplay.Engine;
using SolDisplay.Net;
using SolDisplay.Streaming;

/// <summary>
/// Test-only host for the emulator. Listens on loopback only and approves pairing automatically
/// without input control. Never shipped.
/// </summary>
internal static class DevHost
{
    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern bool SetProcessDPIAware();

    private static void Main(string[] args)
    {
        SetProcessDPIAware();
        int seconds = int.Parse(args[0]);
        var outputs = ScreenCapture.ListOutputs();
        string display = args.Length > 1 ? args[1] : outputs[outputs.Count - 1].DeviceName;
        string dir = Path.Combine(Path.GetTempPath(), "sol-dev-" + Guid.NewGuid().ToString("N"));
        try
        {
            var store = new DeviceStore(dir, null);
            using (var server = new SecureServer(PcIdentity.LoadOrCreate(dir), store,
                delegate(ApprovalRequest r)
                {
                    Console.WriteLine("pairing request, code shown: " + (r.Code != null));
                    return new ApprovalResult { Approved = true, AllowInput = false };
                },
                delegate(Channel c, TrustedDevice d)
                {
                    var s = new StreamSession(c, display, 60, 12000000, delegate { return store.MayControlInput(d.Id); });
                    try { s.Run(); }
                    finally { Console.WriteLine("session ended, frames sent: " + s.FramesSent); }
                }, null))
            {
                server.Log = Console.WriteLine;
                server.Start(IPAddress.Loopback, 47820);
                Console.WriteLine("listening, display " + display);
                Thread.Sleep(seconds * 1000);
            }
        }
        finally { Directory.Delete(dir, true); }
    }
}
