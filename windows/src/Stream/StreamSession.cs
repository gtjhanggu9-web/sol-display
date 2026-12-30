using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using SolDisplay.Engine;
using SolDisplay.Net;

namespace SolDisplay.Streaming
{
    /// <summary>Streams one display to one approved device and applies its input while permitted.</summary>
    public sealed class StreamSession
    {
        private const int MaxInFlight = 3;
        private readonly Channel channel;
        private readonly string deviceName;
        private readonly Func<bool> mayControl;
        private readonly int fps;
        private readonly object gate = new object();
        private readonly ManualResetEvent stop = new ManualResetEvent(false);
        private int bitrate, wantedBitrate;
        private bool keyFrameWanted = true, resend = true;
        private long sentSeq, ackedSeq;
        private Exception failure;

        public long FramesSent { get { return Interlocked.Read(ref sentSeq); } }

        public StreamSession(Channel channel, string displayName, int fps, int bitrate, Func<bool> mayControl)
        {
            this.channel = channel; deviceName = displayName; this.fps = fps; this.mayControl = mayControl;
            this.bitrate = wantedBitrate = bitrate;
        }

        /// <summary>Runs until the device disconnects or access is revoked.</summary>
        public void Run()
        {
            var video = new Thread(VideoLoop) { IsBackground = true, Name = "video", Priority = ThreadPriority.AboveNormal };
            video.SetApartmentState(ApartmentState.MTA);
            InputInjector input = null;
            video.Start();
            try
            {
                while (true)
                {
                    Message m = channel.Receive(Channel.MaxControl);
                    var d = Channel.ParseJson(m.Payload);
                    if (m.Type == MessageType.Input)
                    {
                        // Checked for every event, so switching input off on the PC takes effect at once.
                        if (!mayControl())
                        {
                            if (input != null) { input.ReleaseAll(); input = null; }
                            continue;
                        }
                        if (input == null) input = new InputInjector(FindDisplay());
                        input.Handle(d);
                    }
                    else if (m.Type == MessageType.Control) HandleControl(d);
                    else throw new InvalidDataException("Unexpected message");
                }
            }
            finally
            {
                stop.Set();
                if (input != null) input.ReleaseAll();
                video.Join(3000);
                if (failure != null) Trace.WriteLine("video stopped: " + failure.GetType().Name);
            }
        }

        private DisplayOutput FindDisplay()
        {
            foreach (var o in ScreenCapture.ListOutputs()) if (o.DeviceName == deviceName) return o;
            throw new InvalidOperationException("Display is not available");
        }

        private void HandleControl(Dictionary<string, object> d)
        {
            object t, v;
            d.TryGetValue("t", out t);
            switch (t as string)
            {
                case "ack":
                    if (d.TryGetValue("n", out v) && (v is int || v is long))
                    {
                        long n = Convert.ToInt64(v);
                        lock (gate) if (n > ackedSeq && n <= sentSeq) ackedSeq = n;
                    }
                    break;
                case "ping":
                    d.TryGetValue("ts", out v);
                    channel.SendJson(new Dictionary<string, object> { { "t", "pong" }, { "ts", v is int || v is long ? v : 0 } });
                    break;
                case "key": lock (gate) { keyFrameWanted = true; resend = true; } break;
                case "bitrate":
                    if (d.TryGetValue("v", out v) && v is int) lock (gate) wantedBitrate = Math.Max(500000, Math.Min(60000000, (int)v));
                    break;
                default: throw new InvalidDataException("Unknown control message");
            }
        }

        private void VideoLoop()
        {
            try
            {
                while (!stop.WaitOne(0))
                {
                    try { StreamUntilDisplayChanges(); }
                    catch (EngineException)
                    {
                        // Display mode change, UAC or lock screen: capture must be created again.
                        if (stop.WaitOne(300)) return;
                    }
                    catch (InvalidOperationException) { if (stop.WaitOne(500)) return; }
                }
            }
            catch (IOException e) { failure = e; }
            catch (ObjectDisposedException e) { failure = e; }
            catch (Exception e) { failure = e; channel.Dispose(); }
        }

        private void StreamUntilDisplayChanges()
        {
            using (var capture = new ScreenCapture(deviceName))
            using (var encoder = new H264Encoder(capture.Width, capture.Height, fps, bitrate))
            {
                channel.SendJson(new Dictionary<string, object>
                {
                    { "t", "video" }, { "w", capture.Width }, { "h", capture.Height }, { "fps", fps }, { "codec", "h264" }
                });
                lock (gate) keyFrameWanted = resend = true;
                var nv12 = new byte[capture.Width * capture.Height * 3 / 2];
                var clock = Stopwatch.StartNew();
                double interval = 1000.0 / fps, next = 0;
                bool have = false, dirty = false;
                while (!stop.WaitOne(0))
                {
                    if (capture.TryCapture(nv12, 15)) have = dirty = true;
                    bool key, again; int rate;
                    lock (gate)
                    {
                        // Do not queue behind a slow network: newest screen content wins.
                        if (sentSeq - ackedSeq >= MaxInFlight) continue;
                        key = keyFrameWanted; again = resend; rate = wantedBitrate;
                    }
                    double wait = next - clock.Elapsed.TotalMilliseconds;
                    if (!have || !(dirty || again)) continue;
                    if (wait > 1) { Thread.Sleep((int)wait); }
                    if (rate != bitrate) { encoder.SetBitrate(rate); bitrate = rate; }
                    if (key) encoder.RequestKeyFrame();
                    long ts = clock.ElapsedTicks * 1000000 / Stopwatch.Frequency;
                    EncodedFrame f = encoder.Encode(nv12, ts);
                    next = Math.Max(next + interval, clock.Elapsed.TotalMilliseconds);
                    dirty = false;
                    if (f == null) continue;
                    long seq;
                    lock (gate)
                    {
                        if (key && f.KeyFrame) keyFrameWanted = false;
                        resend = keyFrameWanted;
                        seq = ++sentSeq;
                    }
                    var packet = new byte[17 + f.Data.Length];
                    packet[0] = (byte)(f.KeyFrame ? 1 : 0);
                    for (int i = 0; i < 8; i++)
                    {
                        packet[1 + i] = (byte)(seq >> (56 - i * 8));
                        packet[9 + i] = (byte)(f.TimestampUs >> (56 - i * 8));
                    }
                    Buffer.BlockCopy(f.Data, 0, packet, 17, f.Data.Length);
                    channel.Send(MessageType.Video, packet);
                }
            }
        }
    }
}
