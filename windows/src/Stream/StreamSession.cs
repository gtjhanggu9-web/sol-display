using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using SolDisplay.Engine;
using SolDisplay.Net;

namespace SolDisplay.Streaming
{
    /// <summary>Streams one display to one approved device and applies its input while permitted.</summary>
    public sealed class StreamSession
    {
        private const int MaxInFlight = 3;
        [DllImport("winmm.dll")] private static extern uint timeBeginPeriod(uint ms);
        [DllImport("winmm.dll")] private static extern uint timeEndPeriod(uint ms);
        private readonly Channel channel;
        private readonly string deviceName;
        private readonly Func<bool> mayControl;
        private readonly Func<bool, bool> mayAllowTier;
        private readonly int fps;
        private readonly object gate = new object();
        private readonly ManualResetEvent stop = new ManualResetEvent(false);
        private int bitrate, wantedBitrate, wantedFps;
        private bool keyFrameWanted = true, resend = true;
        private volatile bool isPremium;
        private volatile bool tierReceived;
        private volatile bool tierChanged;
        private volatile DisplayOutput currentOutput;
        private long sentSeq, ackedSeq;
        private Exception failure;
        private DisplayModeInfo originalMode;
        private bool changedMode;

        public long FramesSent { get { return Interlocked.Read(ref sentSeq); } }
        public long FramesAcknowledged { get { return Interlocked.Read(ref ackedSeq); } }

        public StreamSession(Channel channel, string displayName, int fps, int bitrate, Func<bool> mayControl)
            : this(channel, displayName, fps, bitrate, mayControl, null) { }

        public StreamSession(Channel channel, string displayName, int fps, int bitrate, Func<bool> mayControl, Func<bool, bool> mayAllowTier)
        {
            this.channel = channel; deviceName = displayName; this.fps = wantedFps = fps; this.mayControl = mayControl;
            this.mayAllowTier = mayAllowTier;
            isPremium = tierReceived = mayAllowTier == null;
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
                        object kind;
                        d.TryGetValue("k", out kind);
                        if (!tierReceived || (!isPremium && !IsDirectTouch(d, kind as string))) continue;
                        var output = currentOutput ?? FindDisplay();
                        if (input == null) input = new InputInjector(output);
                        else input.UpdateDisplay(output);
                        input.Handle(d);
                    }
                    else if (m.Type == MessageType.Control)
                    {
                        bool hadPremium = isPremium;
                        HandleControl(d);
                        if (input != null && hadPremium && !isPremium) input.ReleaseAll();
                    }
                    else throw new InvalidDataException("Unexpected message");
                }
            }
            finally
            {
                stop.Set();
                if (input != null) input.ReleaseAll();
                if (video.Join(3000)) stop.Dispose();
                if (changedMode && originalMode != null)
                {
                    try { DisplayModes.TryApply(deviceName, originalMode.Width, originalMode.Height, originalMode.Frequency); } catch { }
                }
                if (failure != null) Trace.WriteLine("video stopped: " + failure.GetType().Name);
            }
        }

        private static bool IsDirectTouch(Dictionary<string, object> input, string kind)
        {
            if (kind == "move") return true;
            object button;
            return (kind == "up" || (kind == "down" && input.ContainsKey("x"))) &&
                input.TryGetValue("b", out button) && button is int && (int)button == 0;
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
                    if (d.TryGetValue("v", out v) && (v is int || v is long))
                    {
                        int req = Convert.ToInt32(v);
                        int cap = isPremium ? 60000000 : 5000000;
                        lock (gate) wantedBitrate = Math.Max(500000, Math.Min(cap, req));
                    }
                    break;
                case "fps":
                    if (d.TryGetValue("v", out v) && (v is int || v is long))
                    {
                        int cap = isPremium ? 60 : 30;
                        lock (gate) wantedFps = Math.Max(15, Math.Min(cap, Convert.ToInt32(v)));
                    }
                    break;
                case "tier":
                    if (d.TryGetValue("premium", out v) && v is bool)
                    {
                        bool nextTier = (bool)v;
                        if (mayAllowTier != null && !mayAllowTier(nextTier))
                        {
                            channel.SendJson(new Dictionary<string, object> { { "t", "error" }, { "code", "multi_device_premium" } });
                            stop.Set();
                            throw new IOException("Multi-device requires Premium");
                        }
                        if (nextTier != isPremium)
                        {
                            isPremium = nextTier;
                            lock (gate)
                            {
                                if (!isPremium)
                                {
                                    wantedFps = Math.Min(wantedFps, 30);
                                    wantedBitrate = Math.Min(wantedBitrate, 5000000);
                                }
                            }
                            tierChanged = true;
                        }
                        tierReceived = true;
                    }
                    break;
                case "resolution":
                    object rw, rh, rf;
                    if (d.TryGetValue("w", out rw) && d.TryGetValue("h", out rh) && (rw is int || rw is long) && (rh is int || rh is long))
                    {
                        int tw = Convert.ToInt32(rw), th = Convert.ToInt32(rh);
                        int tf = d.TryGetValue("fps", out rf) && (rf is int || rf is long) ? Convert.ToInt32(rf) : 60;
                        if (!tierReceived || (!isPremium && (Math.Max(tw, th) > 1280 || Math.Min(tw, th) > 720 || tf > 30))) break;
                        if (Math.Min(tw, th) >= 600 && Math.Min(tw, th) <= 2160 && Math.Max(tw, th) <= 3840)
                        {
                            if (!changedMode) originalMode = DisplayModes.GetCurrent(deviceName);
                            if (DisplayModes.TryApply(deviceName, tw, th, tf)) changedMode = true;
                        }
                    }
                    break;
                default: throw new InvalidDataException("Unknown control message");
            }
        }

        private void VideoLoop()
        {
            // The default 15.6 ms timer cannot pace 60 frames per second.
            timeBeginPeriod(1);
            try
            {
                while (!tierReceived) if (stop.WaitOne(20)) return;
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
            catch (IOException e) { failure = e; channel.Dispose(); }
            catch (ObjectDisposedException e) { failure = e; }
            catch (Exception e) { failure = e; channel.Dispose(); }
            finally { timeEndPeriod(1); }
        }

        private static void DownscaleNv12(byte[] src, int sw, int sh, byte[] dst, int dw, int dh)
        {
            for (int y = 0; y < dh; y++)
            {
                int sy = y * sh / dh;
                int sRow = sy * sw, dRow = y * dw;
                for (int x = 0; x < dw; x++)
                    dst[dRow + x] = src[sRow + (x * sw / dw)];
            }
            int sUvBase = sw * sh, dUvBase = dw * dh;
            int sh2 = sh >> 1, dh2 = dh >> 1, sw2 = sw >> 1, dw2 = dw >> 1;
            for (int y = 0; y < dh2; y++)
            {
                int sy = y * sh2 / dh2;
                int sRow = sUvBase + sy * sw, dRow = dUvBase + y * dw;
                for (int x = 0; x < dw2; x++)
                {
                    int sx = (x * sw2 / dw2) << 1;
                    int dx = x << 1;
                    dst[dRow + dx] = src[sRow + sx];
                    dst[dRow + dx + 1] = src[sRow + sx + 1];
                }
            }
        }

        private void StreamUntilDisplayChanges()
        {
            tierChanged = false;
            bool premiumSnapshot = isPremium;
            using (var capture = new ScreenCapture(deviceName))
            {
                currentOutput = capture.Output;
                int outW = capture.Width, outH = capture.Height;
                int limitWidth = outW >= outH ? 1280 : 720;
                int limitHeight = outW >= outH ? 720 : 1280;
                if (!premiumSnapshot && (outW > limitWidth || outH > limitHeight))
                {
                    double scale = Math.Min((double)limitWidth / outW, (double)limitHeight / outH);
                    outW = Math.Max(2, ((int)(outW * scale)) & ~1);
                    outH = Math.Max(2, ((int)(outH * scale)) & ~1);
                }
                int initFps = premiumSnapshot ? fps : Math.Min(fps, 30);
                int initBitrate = premiumSnapshot ? bitrate : Math.Min(bitrate, 5000000);
                using (var encoder = new H264Encoder(outW, outH, initFps, initBitrate))
                {
                    var modeList = new List<Dictionary<string, object>>();
                    foreach (var m in DisplayModes.ListSupported(deviceName))
                        modeList.Add(new Dictionary<string, object> { { "w", m.Width }, { "h", m.Height }, { "fps", m.Frequency } });
                    channel.SendJson(new Dictionary<string, object>
                    {
                        { "t", "video" }, { "w", outW }, { "h", outH }, { "fps", initFps },
                        { "codec", "h264" }, { "hw", encoder.IsHardware }, { "enc", encoder.EncoderName ?? "" },
                        { "modes", modeList }
                    });
                    lock (gate) keyFrameWanted = resend = true;
                    var srcNv12 = new byte[capture.Width * capture.Height * 3 / 2];
                    bool needScale = outW != capture.Width || outH != capture.Height;
                    var encNv12 = needScale ? new byte[outW * outH * 3 / 2] : srcNv12;
                    var clock = Stopwatch.StartNew();
                    double next = 0;
                    long nextTopologyCheck = 0;
                    bool have = false, dirty = false;
                    while (!stop.WaitOne(0) && !tierChanged)
                    {
                        if (clock.ElapsedMilliseconds >= nextTopologyCheck)
                        {
                            var output = FindDisplay();
                            if (output.Width != capture.Output.Width || output.Height != capture.Output.Height ||
                                output.Rotation != capture.Output.Rotation) return;
                            currentOutput = output;
                            nextTopologyCheck = clock.ElapsedMilliseconds + 500;
                        }
                        if (capture.TryCapture(srcNv12, 12)) have = dirty = true;
                        bool key, again; int rate, curFps;
                        lock (gate)
                        {
                            if (sentSeq - ackedSeq >= MaxInFlight) continue;
                            key = keyFrameWanted; again = resend; rate = wantedBitrate; curFps = wantedFps;
                        }
                        if (!premiumSnapshot) { curFps = Math.Min(curFps, 30); rate = Math.Min(rate, 5000000); }
                        double interval = 1000.0 / Math.Max(15, curFps);
                        double wait = next - clock.Elapsed.TotalMilliseconds;
                        if (!have || !(dirty || again)) continue;
                        if (wait > 1) { Thread.Sleep((int)wait); }
                        if (rate != bitrate) { encoder.SetBitrate(rate); bitrate = rate; }
                        if (key) encoder.RequestKeyFrame();
                        if (needScale) DownscaleNv12(srcNv12, capture.Width, capture.Height, encNv12, outW, outH);
                        long ts = clock.ElapsedTicks * 1000000 / Stopwatch.Frequency;
                        EncodedFrame f = encoder.Encode(encNv12, ts);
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
}
