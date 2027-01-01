using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

namespace SolDisplay.Engine
{
    public sealed class DisplayOutput
    {
        public int AdapterIndex;
        public int OutputIndex;
        public string AdapterName;
        public string DeviceName;
        public int Left, Top, Width, Height;
        public int Rotation;

        public override string ToString()
        {
            return DeviceName + " " + Width + "x" + Height + " @(" + Left + "," + Top + ") on " + AdapterName;
        }
    }

    /// <summary>Captures one Windows display with DXGI Desktop Duplication and converts it to NV12.</summary>
    public sealed unsafe class ScreenCapture : IDisposable
    {
        private const int WaitTimeout = unchecked((int)0x887A0027);
        private const int NotFound = unchecked((int)0x887A0002);
        private const int AlreadyDuplicated = unchecked((int)0x80070057);
        private const int NoDuplicationLeft = unchecked((int)0x887A0022);

        private static readonly Guid IidFactory1 = new Guid("770aae78-f26f-4dba-a829-253c83d1b387");
        private static readonly Guid IidOutput1 = new Guid("00cddea8-939b-4b83-a340-a685226666cc");
        private static readonly Guid IidTexture2D = new Guid("6f15aaf2-d208-4e89-9ab4-489535d34f9c");

        [DllImport("dxgi.dll")]
        private static extern int CreateDXGIFactory1(ref Guid riid, out IntPtr factory);

        [DllImport("d3d11.dll")]
        private static extern int D3D11CreateDevice(IntPtr adapter, int driverType, IntPtr software, uint flags,
            IntPtr levels, uint levelCount, uint sdkVersion, out IntPtr device, out int level, out IntPtr context);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct AdapterDesc
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Description;
            public uint VendorId, DeviceId, SubSysId, Revision;
            public UIntPtr VideoMemory, SystemMemory, SharedMemory;
            public long Luid;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct OutputDesc
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string DeviceName;
            public int Left, Top, Right, Bottom;
            public int Attached;
            public int Rotation;
            public IntPtr Monitor;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct FrameInfo
        {
            public long LastPresentTime, LastMouseUpdateTime;
            public uint AccumulatedFrames;
            public int RectsCoalesced, ProtectedContentMaskedOut;
            public int PointerX, PointerY, PointerVisible;
            public uint TotalMetadataBufferSize, PointerShapeBufferSize;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Texture2DDesc
        {
            public uint Width, Height, MipLevels, ArraySize, Format, SampleCount, SampleQuality;
            public uint Usage, BindFlags, CpuAccessFlags, MiscFlags;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Mapped
        {
            public IntPtr Data;
            public uint RowPitch, DepthPitch;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct PointerShapeInfo
        {
            public uint Type, Width, Height, Pitch;
            public int HotX, HotY;
        }

        private delegate int EnumFn(IntPtr self, uint index, out IntPtr child);
        private delegate int AdapterDescFn(IntPtr self, out AdapterDesc desc);
        private delegate int OutputDescFn(IntPtr self, out OutputDesc desc);
        private delegate int DuplicateFn(IntPtr self, IntPtr device, out IntPtr duplication);
        private delegate int AcquireFn(IntPtr self, uint timeoutMs, out FrameInfo info, out IntPtr resource);
        private delegate int ShapeFn(IntPtr self, uint size, IntPtr buffer, out uint required, out PointerShapeInfo info);
        private delegate int ReleaseFrameFn(IntPtr self);
        private delegate int CreateTextureFn(IntPtr self, ref Texture2DDesc desc, IntPtr initial, out IntPtr texture);
        private delegate void TextureDescFn(IntPtr self, out Texture2DDesc desc);
        private delegate int MapFn(IntPtr self, IntPtr res, uint sub, uint type, uint flags, out Mapped mapped);
        private delegate void UnmapFn(IntPtr self, IntPtr res, uint sub);
        private delegate void CopyFn(IntPtr self, IntPtr dst, IntPtr src);

        private IntPtr device, context, duplication, staging;
        private uint stagingW, stagingH;
        private byte[] cursor;
        private PointerShapeInfo cursorInfo;
        private int cursorX, cursorY;
        private bool cursorVisible;
        private bool haveFrame;
        private readonly System.Diagnostics.Stopwatch age = System.Diagnostics.Stopwatch.StartNew();
        private GdiCapture gdi;

        /// <summary>True when the graphics driver delivers no duplication frames and GDI is used instead.</summary>
        public bool UsesFallback { get { return gdi != null; } }

        public DisplayOutput Output { get; private set; }
        /// <summary>Encoded size: H.264 4:2:0 needs even dimensions.</summary>
        public int Width { get; private set; }
        public int Height { get; private set; }

        public static List<DisplayOutput> ListOutputs()
        {
            var list = new List<DisplayOutput>();
            Walk(delegate(DisplayOutput o, IntPtr adapter, IntPtr output) { list.Add(o); return false; });
            return list;
        }

        private static void Walk(Func<DisplayOutput, IntPtr, IntPtr, bool> visit)
        {
            Guid iid = IidFactory1;
            IntPtr factory;
            Com.Check(CreateDXGIFactory1(ref iid, out factory), "CreateDXGIFactory1");
            try
            {
                for (uint a = 0; ; a++)
                {
                    IntPtr adapter;
                    int hr = Com.Fn<EnumFn>(factory, 12)(factory, a, out adapter);
                    if (hr == NotFound) return;
                    Com.Check(hr, "EnumAdapters1");
                    try
                    {
                        AdapterDesc ad;
                        Com.Check(Com.Fn<AdapterDescFn>(adapter, 8)(adapter, out ad), "Adapter.GetDesc");
                        for (uint o = 0; ; o++)
                        {
                            IntPtr output;
                            hr = Com.Fn<EnumFn>(adapter, 7)(adapter, o, out output);
                            if (hr == NotFound) break;
                            Com.Check(hr, "EnumOutputs");
                            try
                            {
                                OutputDesc od;
                                Com.Check(Com.Fn<OutputDescFn>(output, 7)(output, out od), "Output.GetDesc");
                                if (od.Attached == 0) continue;
                                var info = new DisplayOutput
                                {
                                    AdapterIndex = (int)a, OutputIndex = (int)o,
                                    AdapterName = ad.Description, DeviceName = od.DeviceName,
                                    Left = od.Left, Top = od.Top,
                                    Width = od.Right - od.Left, Height = od.Bottom - od.Top,
                                    Rotation = od.Rotation
                                };
                                if (visit(info, adapter, output)) return;
                            }
                            finally { Com.Release(ref output); }
                        }
                    }
                    finally { Com.Release(ref adapter); }
                }
            }
            finally { Com.Release(ref factory); }
        }

        public ScreenCapture(string deviceName)
        {
            try
            {
                Walk(delegate(DisplayOutput o, IntPtr adapter, IntPtr output)
                {
                    if (!string.Equals(o.DeviceName, deviceName, StringComparison.OrdinalIgnoreCase)) return false;
                    Output = o;
                    int level;
                    // Driver type UNKNOWN (0) is required when an adapter is given; 0x20 = BGRA support.
                    Com.Check(D3D11CreateDevice(adapter, 0, IntPtr.Zero, 0x20, IntPtr.Zero, 0, 7,
                        out device, out level, out context), "D3D11CreateDevice");
                    IntPtr output1 = Com.Query(output, IidOutput1, "IDXGIOutput1");
                    try
                    {
                        int hr = Com.Fn<DuplicateFn>(output1, 22)(output1, device, out duplication);
                        // Windows duplicates a display only once per process, so a second device watching it uses GDI.
                        if (hr == AlreadyDuplicated || hr == NoDuplicationLeft) gdi = new GdiCapture(Output);
                        else Com.Check(hr, "DuplicateOutput");
                    }
                    finally { Com.Release(ref output1); }
                    return true;
                });
                if (Output == null) throw new InvalidOperationException("Display not found: " + deviceName);
                Width = Output.Width & ~1;
                Height = Output.Height & ~1;
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        /// <summary>
        /// Waits for a change and writes the current screen as NV12. Returns false when nothing changed.
        /// Throws EngineException when the desktop switched (mode change, lock screen); recreate the capture.
        /// </summary>
        public bool TryCapture(byte[] nv12, uint timeoutMs)
        {
            if (nv12.Length < Width * Height * 3 / 2) throw new ArgumentException("nv12 buffer too small");
            if (gdi != null) return CaptureWithGdi(nv12, timeoutMs);
            FrameInfo info;
            IntPtr resource;
            int hr = Com.Fn<AcquireFn>(duplication, 8)(duplication, timeoutMs, out info, out resource);
            if (hr == WaitTimeout)
            {
                // Duplication always delivers one full frame first. Some older drivers never do on forced outputs.
                if (!haveFrame && age.ElapsedMilliseconds > 500) gdi = new GdiCapture(Output);
                return false;
            }
            Com.Check(hr, "AcquireNextFrame");
            bool changed;
            try
            {
                changed = info.LastPresentTime != 0 || info.LastMouseUpdateTime != 0;
                if (info.LastMouseUpdateTime != 0)
                {
                    cursorVisible = info.PointerVisible != 0;
                    cursorX = info.PointerX;
                    cursorY = info.PointerY;
                }
                if (info.PointerShapeBufferSize > 0) ReadPointerShape(info.PointerShapeBufferSize);
                if (info.LastPresentTime != 0 || !haveFrame)
                {
                    IntPtr texture = Com.Query(resource, IidTexture2D, "ID3D11Texture2D");
                    try
                    {
                        EnsureStaging(texture);
                        Com.Fn<CopyFn>(context, 47)(context, staging, texture);
                        haveFrame = true;
                    }
                    finally { Com.Release(ref texture); }
                }
            }
            finally
            {
                Com.Release(ref resource);
                Com.Fn<ReleaseFrameFn>(duplication, 14)(duplication);
            }
            if (!changed) return false;
            Convert(nv12);
            return true;
        }

        private void EnsureStaging(IntPtr source)
        {
            Texture2DDesc d;
            Com.Fn<TextureDescFn>(source, 10)(source, out d);
            if (staging != IntPtr.Zero && d.Width == stagingW && d.Height == stagingH) return;
            if (d.Format != 87) throw new NotSupportedException("Unsupported desktop pixel format " + d.Format);
            Com.Release(ref staging);
            d.MipLevels = 1; d.ArraySize = 1; d.SampleCount = 1; d.SampleQuality = 0;
            d.Usage = 3; d.BindFlags = 0; d.CpuAccessFlags = 0x20000; d.MiscFlags = 0;
            Com.Check(Com.Fn<CreateTextureFn>(device, 5)(device, ref d, IntPtr.Zero, out staging), "CreateTexture2D");
            stagingW = d.Width; stagingH = d.Height;
        }

        private void ReadPointerShape(uint size)
        {
            var buffer = new byte[size];
            fixed (byte* p = buffer)
            {
                uint required;
                PointerShapeInfo info;
                if (Com.Fn<ShapeFn>(duplication, 11)(duplication, size, (IntPtr)p, out required, out info) >= 0)
                {
                    cursor = buffer;
                    cursorInfo = info;
                }
            }
        }

        private bool CaptureWithGdi(byte[] nv12, uint timeoutMs)
        {
            if (!gdi.TryGrab(timeoutMs)) return false;
            ConvertPixels((byte*)gdi.Pixels, Output.Width * 4, Output.Width, Output.Height, 1, nv12);
            return true;
        }

        private void Convert(byte[] nv12)
        {
            Mapped m;
            Com.Check(Com.Fn<MapFn>(context, 14)(context, staging, 0, 1, 0, out m), "Map");
            try
            {
                // The duplicated surface is unrotated; map output pixels back to it for portrait displays.
                ConvertPixels((byte*)m.Data, (int)m.RowPitch, (int)stagingW, (int)stagingH, Output.Rotation, nv12);
            }
            finally { Com.Fn<UnmapFn>(context, 15)(context, staging, 0); }
            if (cursorVisible && cursor != null) DrawCursor(nv12);
        }

        private void ConvertPixels(byte* src, int pitch, int sw, int sh, int rot, byte[] nv12)
        {
            int w = Width, h = Height;
            int blocks = (h / 2 + 15) / 16;
            if (rot <= 1)
            {
                // Fast unrolled landscape path: eliminates per-pixel switch and allocates only ~34 parallel tasks instead of 540.
                Parallel.For(0, blocks, delegate(int blk)
                {
                    int pairStart = blk * 16;
                    int pairEnd = Math.Min(pairStart + 16, h / 2);
                    fixed (byte* dst = nv12)
                    {
                        byte* uvBase = dst + w * h;
                        for (int pair = pairStart; pair < pairEnd; pair++)
                        {
                            int y0 = pair * 2;
                            byte* yp0 = dst + y0 * w;
                            byte* yp1 = yp0 + w;
                            byte* uv = uvBase + pair * w;
                            byte* s0 = src + y0 * pitch;
                            byte* s1 = s0 + pitch;
                            for (int x = 0; x < w; x += 2)
                            {
                                int b0 = s0[0], g0 = s0[1], r0 = s0[2];
                                int b1 = s0[4], g1 = s0[5], r1 = s0[6];
                                int b2 = s1[0], g2 = s1[1], r2 = s1[2];
                                int b3 = s1[4], g3 = s1[5], r3 = s1[6];
                                yp0[x]     = (byte)(((47 * r0 + 157 * g0 + 16 * b0 + 128) >> 8) + 16);
                                yp0[x + 1] = (byte)(((47 * r1 + 157 * g1 + 16 * b1 + 128) >> 8) + 16);
                                yp1[x]     = (byte)(((47 * r2 + 157 * g2 + 16 * b2 + 128) >> 8) + 16);
                                yp1[x + 1] = (byte)(((47 * r3 + 157 * g3 + 16 * b3 + 128) >> 8) + 16);
                                uv[x]      = (byte)(((-26 * r0 - 86 * g0 + 112 * b0 + 128) >> 8) + 128);
                                uv[x + 1]  = (byte)(((112 * r0 - 102 * g0 - 10 * b0 + 128) >> 8) + 128);
                                s0 += 8;
                                s1 += 8;
                            }
                        }
                    }
                });
                return;
            }
            Parallel.For(0, blocks, delegate(int blk)
            {
                int pairStart = blk * 16;
                int pairEnd = Math.Min(pairStart + 16, h / 2);
                fixed (byte* dst = nv12)
                {
                    for (int pair = pairStart; pair < pairEnd; pair++)
                    {
                        int y0 = pair * 2;
                        byte* uv = dst + w * h + pair * w;
                        for (int row = 0; row < 2; row++)
                        {
                            int y = y0 + row;
                            byte* yp = dst + y * w;
                            byte* p; int step;
                            switch (rot)
                            {
                                case 2: p = src + (sh - 1) * pitch + y * 4; step = -pitch; break;
                                case 3: p = src + (sh - 1 - y) * pitch + (sw - 1) * 4; step = -4; break;
                                default: p = src + (sw - 1 - y) * 4; step = pitch; break;
                            }
                            for (int x = 0; x < w; x++, p += step)
                            {
                                int b = p[0], g = p[1], r = p[2];
                                yp[x] = (byte)(((47 * r + 157 * g + 16 * b + 128) >> 8) + 16);
                                if (row == 0 && (x & 1) == 0)
                                {
                                    uv[x] = (byte)(((-26 * r - 86 * g + 112 * b + 128) >> 8) + 128);
                                    uv[x + 1] = (byte)(((112 * r - 102 * g - 10 * b + 128) >> 8) + 128);
                                }
                            }
                        }
                    }
                }
            });
        }

        private void DrawCursor(byte[] nv12)
        {
            int cw = (int)cursorInfo.Width, ch = (int)cursorInfo.Height, pitch = (int)cursorInfo.Pitch;
            bool mono = cursorInfo.Type == 1;
            if (mono) ch /= 2;
            for (int cy = 0; cy < ch; cy++)
            {
                int y = cursorY + cy;
                if (y < 0 || y >= Height) continue;
                for (int cx = 0; cx < cw; cx++)
                {
                    int x = cursorX + cx;
                    if (x < 0 || x >= Width) continue;
                    int b, g, r, a;
                    bool invert = false;
                    if (mono)
                    {
                        int bit = 0x80 >> (cx & 7);
                        bool and = (cursor[cy * pitch + (cx >> 3)] & bit) != 0;
                        bool xor = (cursor[(cy + ch) * pitch + (cx >> 3)] & bit) != 0;
                        if (and && !xor) continue;
                        invert = and;
                        a = 255; b = g = r = xor ? 255 : 0;
                    }
                    else
                    {
                        int i = cy * pitch + cx * 4;
                        b = cursor[i]; g = cursor[i + 1]; r = cursor[i + 2]; a = cursor[i + 3];
                        if (cursorInfo.Type == 4)
                        {
                            // Masked colour: alpha 0 = replace, 255 = XOR with the screen.
                            if (a != 0 && (b | g | r) == 0) continue;
                            invert = a != 0;
                            a = 255;
                        }
                        if (a == 0) continue;
                    }
                    int yi = y * Width + x;
                    if (invert)
                    {
                        nv12[yi] = (byte)(251 - Math.Max(16, Math.Min(235, (int)nv12[yi])));
                        continue;
                    }
                    int luma = ((47 * r + 157 * g + 16 * b + 128) >> 8) + 16;
                    nv12[yi] = (byte)((nv12[yi] * (255 - a) + luma * a) / 255);
                    if ((x & 1) == 0 && (y & 1) == 0)
                    {
                        int ui = Width * Height + (y >> 1) * Width + x;
                        int u = ((-26 * r - 86 * g + 112 * b + 128) >> 8) + 128;
                        int v = ((112 * r - 102 * g - 10 * b + 128) >> 8) + 128;
                        nv12[ui] = (byte)((nv12[ui] * (255 - a) + u * a) / 255);
                        nv12[ui + 1] = (byte)((nv12[ui + 1] * (255 - a) + v * a) / 255);
                    }
                }
            }
        }

        public void Dispose()
        {
            if (gdi != null) { gdi.Dispose(); gdi = null; }
            Com.Release(ref staging);
            Com.Release(ref duplication);
            Com.Release(ref context);
            Com.Release(ref device);
        }
    }
}
