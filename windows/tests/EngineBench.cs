using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using SolDisplay.Engine;

/// <summary>Measures capture and encode time. Frames stay in memory and are never written to disk.</summary>
internal static class EngineBench
{
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool SetProcessDPIAware();

    private static string Stats(List<double> v)
    {
        if (v.Count == 0) return "no samples";
        v.Sort();
        return string.Format("avg {0:F2} ms, p50 {1:F2}, p95 {2:F2}, max {3:F2}",
            v.Average(), v[v.Count / 2], v[(int)(v.Count * 0.95)], v[v.Count - 1]);
    }

    [MTAThread]
    private static int Main(string[] args)
    {
        SetProcessDPIAware();
        bool preferHardware = !args.Contains("--software");
        var outputs = ScreenCapture.ListOutputs();
        foreach (var o in outputs) Console.WriteLine("output: " + o);
        if (outputs.Count == 0) { Console.WriteLine("FAIL no display"); return 1; }

        using (var cap = new ScreenCapture(outputs[0].DeviceName))
        using (var enc = new H264Encoder(cap.Width, cap.Height, 60, 12000000, preferHardware))
        {
            Console.WriteLine("encoder initialized: " + enc.EncoderName + " hw=" + enc.IsHardware);
            Console.Out.Flush();
            var nv12 = new byte[cap.Width * cap.Height * 3 / 2];
            var clock = Stopwatch.StartNew();
            int captured = 0;
            var capMs = new List<double>();
            while (clock.ElapsedMilliseconds < 3000)
            {
                double t = clock.Elapsed.TotalMilliseconds;
                if (cap.TryCapture(nv12, 100)) { captured++; capMs.Add(clock.Elapsed.TotalMilliseconds - t); }
            }
            Console.WriteLine("captured " + captured + " changed frames in 3 s; incl. wait: " + Stats(capMs));
            if (captured == 0) { Console.WriteLine("FAIL nothing captured"); return 1; }
            int lo = 255, hi = 0;
            for (int i = 0; i < cap.Width * cap.Height; i += 97) { lo = Math.Min(lo, nv12[i]); hi = Math.Max(hi, nv12[i]); }
            Console.WriteLine("luma range " + lo + ".." + hi);

            var encMs = new List<double>();
            long bytes = 0; int keys = 0, nulls = 0, forcedKeyAt = -1;
            bool first = false;
            for (int i = 0; i < 180; i++)
            {
                // Moving bar gives the encoder real motion on top of the captured screen.
                int bar = (i * 12) % (cap.Height - 40);
                for (int y = bar; y < bar + 40; y++)
                    for (int x = 0; x < cap.Width; x++) nv12[y * cap.Width + x] = (byte)(16 + ((x + i * 7) & 127));
                if (i == 100) enc.RequestKeyFrame();
                double t = clock.Elapsed.TotalMilliseconds;
                EncodedFrame f;
                try { f = enc.Encode(nv12, i * 16667L); }
                catch (Exception ex) { Console.WriteLine("Encode failed at i=" + i + ": " + ex.GetType().FullName + " " + ex.Message); return 1; }
                encMs.Add(clock.Elapsed.TotalMilliseconds - t);
                if (f == null) { nulls++; continue; }
                bytes += f.Data.Length;
                if (f.KeyFrame)
                {
                    keys++;
                    if (i == 0) first = H264Encoder.ContainsNal(f.Data, 7) && H264Encoder.ContainsNal(f.Data, 8);
                    if (i >= 100 && forcedKeyAt < 0) forcedKeyAt = i;
                }
            }
            Console.WriteLine("encoder: " + enc.EncoderName + " (hardware=" + enc.IsHardware + ")");
            Console.WriteLine("encode " + cap.Width + "x" + cap.Height + ": " + Stats(encMs));
            Console.WriteLine("buffered frames " + nulls + ", key frames " + keys + ", first has SPS/PPS " + first
                + ", forced key at " + forcedKeyAt + ", " + (bytes * 8 / 3 / 1000) + " kbit/s, bitrate change " + enc.SetBitrate(6000000));
            bool ok = nulls == 0 && first && forcedKeyAt == 100;
            Console.WriteLine(ok ? "PASS" : "FAIL");
            return ok ? 0 : 1;
        }
    }
}
