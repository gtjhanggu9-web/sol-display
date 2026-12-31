using System;
using System.IO;
using System.Runtime.InteropServices;

namespace SolDisplay.Engine
{
    public sealed class EncodedFrame
    {
        public byte[] Data;
        public bool KeyFrame;
        public long TimestampUs;
    }

    /// <summary>
    /// Low-latency H.264 (Annex B) encoder using Media Foundation.
    /// Automatically prefers hardware MFT encoders (NVIDIA NVENC, Intel QuickSync, AMD AMF)
    /// when available on the user's PC, falling back cleanly to Windows' built-in software H.264 MFT.
    /// </summary>
    public sealed class H264Encoder : IDisposable
    {
        private const int NeedMoreInput = unchecked((int)0xC00D6D72);
        private const uint MftEnumFlagHardware = 0x00000004;
        private const uint MftEnumFlagSortAndFilter = 0x00000040;
        private const uint MeTransformNeedInput = 601;
        private const uint MeTransformHaveOutput = 602;

        private static readonly Guid CategoryVideoEncoder = new Guid("f79eac7d-e545-4387-bdee-d647d7bde42a");
        private static readonly Guid ClsidSoftwareEncoder = new Guid("6ca50344-051a-4ded-9779-a43305165e35");
        private static readonly Guid IidTransform = new Guid("bf94c121-5b05-4e6f-8000-ba598961414d");
        private static readonly Guid IidCodecApi = new Guid("901db4c7-31ce-41a2-85dc-8fa0bf41b8da");
        private static readonly Guid IidEventGen = new Guid("2cd0bd52-bcd5-4b89-b62c-eadc0c031e7d");
        private static readonly Guid IidMultithread = new Guid("9b7e4e00-342c-4106-a19f-4f2704f689f0");

        private static readonly Guid MajorType = new Guid("48eba18e-f8c9-4687-bf11-0a74c9f96a8f");
        private static readonly Guid SubType = new Guid("f7e34c9a-42e8-4714-b74b-cb29d72c35e5");
        private static readonly Guid AvgBitrate = new Guid("20332624-fb0d-4d9e-bd0d-cbf6786c102e");
        private static readonly Guid FrameSize = new Guid("1652c33d-d6b2-4012-b834-72030849a37d");
        private static readonly Guid FrameRate = new Guid("c459a2e8-3d2c-4e44-b132-fee5156c7bb0");
        private static readonly Guid PixelAspect = new Guid("c6376a1e-8d0a-4027-be45-6d9a0ad39bb6");
        private static readonly Guid Interlace = new Guid("e2724bb8-e676-4806-b4b2-a8d6efb44ccd");
        private static readonly Guid Profile = new Guid("ad76a80b-2d5c-4e0b-b375-64e520137036");
        private static readonly Guid Video = new Guid("73646976-0000-0010-8000-00aa00389b71");
        private static readonly Guid H264 = new Guid("34363248-0000-0010-8000-00aa00389b71");
        private static readonly Guid Nv12 = new Guid("3231564e-0000-0010-8000-00aa00389b71");

        private static readonly Guid DefaultStride = new Guid("644b4e48-1e02-4516-b0eb-c01ca9d49ac6");
        private static readonly Guid MftFriendlyName = new Guid("314ffbae-5b41-4c95-9c19-4e7d586face3");
        private static readonly Guid MfTransformAsync = new Guid("f81a699a-649a-497d-8c73-29f8fed6ad7a");
        private static readonly Guid MfTransformAsyncUnlock = new Guid("e5666d6b-3422-4eb6-a421-da7db1f8e207");

        private static readonly Guid LowLatency = new Guid("9c27891a-ed7a-40e1-88e8-b22727a024ee");
        private static readonly Guid RateControl = new Guid("1c0608e9-370c-4710-8a58-cb6181c42423");
        private static readonly Guid MeanBitrate = new Guid("f7222374-2144-4815-b550-a37f8e12ee52");
        private static readonly Guid GopSize = new Guid("95f31b26-95a4-41aa-9303-246a7fc6eef1");
        private static readonly Guid ForceKey = new Guid("398c1b98-8353-475a-9ef2-8f265d260345");
        private static readonly Guid NumBFrames = new Guid("aa308305-269c-4918-8811-7e5c574108b2");

        [StructLayout(LayoutKind.Sequential)]
        private struct RegisterTypeInfo { public Guid Major, Sub; }

        [DllImport("mfplat.dll")] private static extern int MFStartup(uint version, uint flags);
        [DllImport("mfplat.dll")] private static extern int MFShutdown();
        [DllImport("mfplat.dll")] private static extern int MFCreateMediaType(out IntPtr type);
        [DllImport("mfplat.dll")] private static extern int MFCreateSample(out IntPtr sample);
        [DllImport("mfplat.dll")] private static extern int MFCreateMemoryBuffer(uint size, out IntPtr buffer);
        [DllImport("mfplat.dll")] private static extern int MFCreateDXGIDeviceManager(out uint resetToken, out IntPtr deviceManager);
        [DllImport("mfplat.dll")]
        private static extern int MFTEnumEx(Guid category, uint flags, IntPtr inputType, ref RegisterTypeInfo outputType, out IntPtr activates, out uint count);
        [DllImport("d3d11.dll")]
        private static extern int D3D11CreateDevice(IntPtr adapter, int driverType, IntPtr software, uint flags,
            IntPtr levels, uint levelCount, uint sdkVersion, out IntPtr device, out int level, out IntPtr context);
        [DllImport("ole32.dll")]
        private static extern int CoCreateInstance(ref Guid clsid, IntPtr outer, uint context, ref Guid iid, out IntPtr obj);
        [DllImport("ole32.dll")] private static extern void CoTaskMemFree(IntPtr ptr);

        [StructLayout(LayoutKind.Explicit, Size = 24)]
        private struct Variant
        {
            [FieldOffset(0)] public ushort Type;
            [FieldOffset(8)] public uint UInt;
            [FieldOffset(8)] public short Bool;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct OutputBuffer
        {
            public uint StreamId;
            public IntPtr Sample;
            public uint Status;
            public IntPtr Events;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct OutputStreamInfo { public uint Flags, Size, Alignment; }

        private delegate int GetU32(IntPtr self, ref Guid key, out uint value);
        private delegate int GetStrLen(IntPtr self, ref Guid key, out uint length);
        private delegate int GetStr(IntPtr self, ref Guid key, [MarshalAs(UnmanagedType.LPWStr)] System.Text.StringBuilder buf, uint size, out uint length);
        private delegate int SetU32(IntPtr self, ref Guid key, uint value);
        private delegate int SetU64(IntPtr self, ref Guid key, ulong value);
        private delegate int SetGuidFn(IntPtr self, ref Guid key, ref Guid value);
        private delegate int ActivateFn(IntPtr self, ref Guid iid, out IntPtr obj);
        private delegate int GetAttrsFn(IntPtr self, out IntPtr attrs);
        private delegate int GetStreamIdsFn(IntPtr self, uint inSize, out uint inId, uint outSize, out uint outId);
        private delegate int GetAvailTypeFn(IntPtr self, uint stream, uint index, out IntPtr type);
        private delegate int SetTypeFn(IntPtr self, uint stream, IntPtr type, uint flags);
        private delegate int StreamInfoFn(IntPtr self, uint stream, out OutputStreamInfo info);
        private delegate int MessageFn(IntPtr self, uint message, UIntPtr param);
        private delegate int InputFn(IntPtr self, uint stream, IntPtr sample, uint flags);
        private delegate int OutputFn(IntPtr self, uint flags, uint count, ref OutputBuffer buffer, out uint status);
        private delegate int GetEventFn(IntPtr self, uint flags, out IntPtr ev);
        private delegate int GetEventTypeFn(IntPtr self, out uint type);
        private delegate int LockFn(IntPtr self, out IntPtr data, out uint max, out uint current);
        private delegate int NoArgFn(IntPtr self);
        private delegate int SetLengthFn(IntPtr self, uint length);
        private delegate int SetTimeFn(IntPtr self, long time);
        private delegate int GetTimeFn(IntPtr self, out long time);
        private delegate int PtrFn(IntPtr self, IntPtr value);
        private delegate int GetPtrFn(IntPtr self, out IntPtr value);
        private delegate int ResetDeviceFn(IntPtr self, IntPtr device, uint token);
        private delegate int SetMultithreadFn(IntPtr self, int enable);
        private delegate int CodecSetFn(IntPtr self, ref Guid key, ref Variant value);

        private IntPtr transform, codec, eventGen, activateObj, d3dDevice, d3dContext, dxgiManager;
        private bool started, asyncMft, providesSamples;
        private uint inStreamId, outStreamId;
        private int pendingInputs;
        private readonly long duration;
        private uint outputSize;
        private readonly int inputSize;

        public int Width { get; private set; }
        public int Height { get; private set; }
        public bool IsHardware { get; private set; }
        public string EncoderName { get; private set; }

        public H264Encoder(int width, int height, int fps, int bitrate) : this(width, height, fps, bitrate, true) { }

        public H264Encoder(int width, int height, int fps, int bitrate, bool preferHardware)
        {
            Width = width; Height = height;
            duration = 10000000L / fps;
            inputSize = width * height * 3 / 2;
            Com.Check(MFStartup(0x00020070, 1), "MFStartup");
            started = true;
            try
            {
                if (!preferHardware || !TryInitHardware(fps, bitrate))
                    InitSoftware(fps, bitrate);
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        private bool TryInitHardware(int fps, int bitrate)
        {
            var outType = new RegisterTypeInfo { Major = Video, Sub = H264 };
            IntPtr listPtr;
            uint count;
            if (MFTEnumEx(CategoryVideoEncoder, MftEnumFlagHardware | MftEnumFlagSortAndFilter, IntPtr.Zero, ref outType, out listPtr, out count) < 0 || count == 0)
                return false;
            var activates = new IntPtr[count];
            for (int i = 0; i < count; i++) activates[i] = Marshal.ReadIntPtr(listPtr, i * IntPtr.Size);
            CoTaskMemFree(listPtr);

            try
            {
                for (int i = 0; i < activates.Length; i++)
                {
                    string name = ReadString(activates[i], MftFriendlyName) ?? "Hardware H.264";
                    IntPtr mft = IntPtr.Zero;
                    try
                    {
                        Guid iid = IidTransform;
                        if (Com.Fn<ActivateFn>(activates[i], 33)(activates[i], ref iid, out mft) < 0 || mft == IntPtr.Zero)
                            continue;
                        if (ConfigureMft(mft, fps, bitrate, true, name) && ProbeEncode())
                        {
                            activateObj = activates[i];
                            activates[i] = IntPtr.Zero; // keep alive until Dispose
                            return true;
                        }
                        ResetInstance();
                    }
                    catch
                    {
                        ResetInstance();
                    }
                }
                return false;
            }
            finally
            {
                for (int i = 0; i < activates.Length; i++)
                {
                    if (activates[i] != IntPtr.Zero)
                    {
                        try { Com.Fn<NoArgFn>(activates[i], 34)(activates[i]); } catch { }
                        Com.Release(ref activates[i]);
                    }
                }
            }
        }

        private bool ProbeEncode()
        {
            // Verify the hardware MFT actually produces an output frame without error before committing to it.
            var blank = new byte[inputSize];
            for (int i = 0; i < 4; i++)
            {
                var f = Encode(blank, 0);
                if (f != null && f.Data != null && f.Data.Length > 0)
                {
                    RequestKeyFrame();
                    return true;
                }
            }
            return false;
        }

        private void AttachD3DManager()
        {
            int level;
            if (D3D11CreateDevice(IntPtr.Zero, 1, IntPtr.Zero, 0x820, IntPtr.Zero, 0, 7, out d3dDevice, out level, out d3dContext) < 0)
                return;
            try
            {
                IntPtr mt = Com.Query(d3dDevice, IidMultithread, "ID3D10Multithread");
                try { Com.Fn<SetMultithreadFn>(mt, 5)(mt, 1); }
                finally { Com.Release(ref mt); }
            }
            catch { }
            uint token;
            if (MFCreateDXGIDeviceManager(out token, out dxgiManager) >= 0)
            {
                if (Com.Fn<ResetDeviceFn>(dxgiManager, 7)(dxgiManager, d3dDevice, token) >= 0)
                    Com.Fn<MessageFn>(transform, 23)(transform, 0x00000002, (UIntPtr)(ulong)dxgiManager.ToInt64());
            }
        }

        private void InitSoftware(int fps, int bitrate)
        {
            Guid clsid = ClsidSoftwareEncoder, iid = IidTransform;
            IntPtr mft;
            Com.Check(CoCreateInstance(ref clsid, IntPtr.Zero, 1, ref iid, out mft), "Create H.264 encoder");
            if (!ConfigureMft(mft, fps, bitrate, false, "Microsoft H264 Software"))
            {
                Com.Release(ref mft);
                throw new InvalidOperationException("Failed to initialize software H.264 encoder");
            }
        }

        private bool ConfigureMft(IntPtr mft, int fps, int bitrate, bool hardware, string name)
        {
            transform = mft;
            asyncMft = false;
            pendingInputs = 0;
            inStreamId = 0;
            outStreamId = 0;
            uint inId, outId;
            if (Com.Fn<GetStreamIdsFn>(transform, 5)(transform, 1, out inId, 1, out outId) >= 0)
            {
                inStreamId = inId;
                outStreamId = outId;
            }

            IntPtr attrs = IntPtr.Zero;
            if (Com.Fn<GetAttrsFn>(transform, 8)(transform, out attrs) >= 0 && attrs != IntPtr.Zero)
            {
                try
                {
                    uint isAsync;
                    Guid asyncKey = MfTransformAsync;
                    if (Com.Fn<GetU32>(attrs, 7)(attrs, ref asyncKey, out isAsync) >= 0 && isAsync != 0)
                    {
                        Set32(attrs, MfTransformAsyncUnlock, 1);
                        asyncMft = true;
                        eventGen = Com.Query(transform, IidEventGen, "IMFMediaEventGenerator");
                    }
                }
                finally { Com.Release(ref attrs); }
            }

            if (hardware) AttachD3DManager();

            try { codec = Com.Query(transform, IidCodecApi, "ICodecAPI"); } catch { codec = IntPtr.Zero; }
            if (codec != IntPtr.Zero)
            {
                SetCodec(LowLatency, true);
                SetCodec(NumBFrames, 0u);
                SetCodec(RateControl, 0u);
                SetCodec(MeanBitrate, (uint)bitrate);
                SetCodec(GopSize, (uint)(fps * 10));
            }

            IntPtr type = NewType(H264, fps);
            try
            {
                Set32(type, AvgBitrate, (uint)bitrate);
                Set32(type, Profile, 77); // Main profile
                if (Com.Fn<SetTypeFn>(transform, 16)(transform, outStreamId, type, 0) < 0) return false;
            }
            finally { Com.Release(ref type); }

            type = NewType(Nv12, fps);
            try
            {
                Set32(type, DefaultStride, (uint)Width);
                if (Com.Fn<SetTypeFn>(transform, 15)(transform, inStreamId, type, 0) < 0) return false;
            }
            finally { Com.Release(ref type); }

            OutputStreamInfo info;
            if (Com.Fn<StreamInfoFn>(transform, 7)(transform, outStreamId, out info) < 0) return false;
            providesSamples = (info.Flags & 0x300) != 0;
            outputSize = Math.Max(info.Size, (uint)inputSize);
            Message(0x10000000); // MFT_MESSAGE_NOTIFY_BEGIN_STREAMING
            Message(0x10000003); // MFT_MESSAGE_NOTIFY_START_OF_STREAM
            IsHardware = hardware;
            EncoderName = name;
            return true;
        }

        private void ResetInstance()
        {
            Com.Release(ref eventGen);
            Com.Release(ref codec);
            Com.Release(ref transform);
            Com.Release(ref dxgiManager);
            Com.Release(ref d3dContext);
            Com.Release(ref d3dDevice);
            asyncMft = false;
            providesSamples = false;
            pendingInputs = 0;
        }

        private static string ReadString(IntPtr attrs, Guid key)
        {
            uint len;
            if (Com.Fn<GetStrLen>(attrs, 11)(attrs, ref key, out len) < 0 || len == 0 || len > 512) return null;
            var sb = new System.Text.StringBuilder((int)len + 1);
            uint got;
            if (Com.Fn<GetStr>(attrs, 12)(attrs, ref key, sb, len + 1, out got) < 0) return null;
            return sb.ToString();
        }

        private IntPtr NewType(Guid subtype, int fps)
        {
            IntPtr type;
            Com.Check(MFCreateMediaType(out type), "MFCreateMediaType");
            SetGuid(type, MajorType, Video);
            SetGuid(type, SubType, subtype);
            Set64(type, FrameSize, ((ulong)(uint)Width << 32) | (uint)Height);
            Set64(type, FrameRate, ((ulong)(uint)fps << 32) | 1);
            Set64(type, PixelAspect, (1UL << 32) | 1);
            Set32(type, Interlace, 2);
            return type;
        }

        private static void Set32(IntPtr o, Guid k, uint v) { Com.Check(Com.Fn<SetU32>(o, 21)(o, ref k, v), "SetUINT32"); }
        private static void Set64(IntPtr o, Guid k, ulong v) { Com.Check(Com.Fn<SetU64>(o, 22)(o, ref k, v), "SetUINT64"); }
        private static void SetGuid(IntPtr o, Guid k, Guid v) { Com.Check(Com.Fn<SetGuidFn>(o, 24)(o, ref k, ref v), "SetGUID"); }
        private void Message(uint m) { Com.Check(Com.Fn<MessageFn>(transform, 23)(transform, m, UIntPtr.Zero), "ProcessMessage"); }

        private int SetCodec(Guid key, uint value)
        {
            if (codec == IntPtr.Zero) return -1;
            var v = new Variant { Type = 19, UInt = value };
            return Com.Fn<CodecSetFn>(codec, 9)(codec, ref key, ref v);
        }

        private int SetCodec(Guid key, bool value)
        {
            if (codec == IntPtr.Zero) return -1;
            var v = new Variant { Type = 11, Bool = (short)(value ? -1 : 0) };
            return Com.Fn<CodecSetFn>(codec, 9)(codec, ref key, ref v);
        }

        public bool SetBitrate(int bitrate) { return SetCodec(MeanBitrate, (uint)bitrate) >= 0; }

        public void RequestKeyFrame() { SetCodec(ForceKey, 1u); }

        /// <summary>Encodes one NV12 frame. Returns null while the codec is still buffering.</summary>
        public EncodedFrame Encode(byte[] nv12, long timestampUs)
        {
            if (asyncMft) return EncodeAsync(nv12, timestampUs);
            FeedInput(nv12, timestampUs);
            return DrainSync();
        }

        private void FeedInput(byte[] nv12, long timestampUs)
        {
            IntPtr sample = NewSample((uint)inputSize);
            try
            {
                IntPtr buffer = FirstBuffer(sample);
                try
                {
                    IntPtr data; uint max, current;
                    Com.Check(Com.Fn<LockFn>(buffer, 3)(buffer, out data, out max, out current), "Lock");
                    try { Marshal.Copy(nv12, 0, data, inputSize); }
                    finally { Com.Fn<NoArgFn>(buffer, 4)(buffer); }
                    Com.Check(Com.Fn<SetLengthFn>(buffer, 6)(buffer, (uint)inputSize), "SetCurrentLength");
                }
                finally { Com.Release(ref buffer); }
                Com.Fn<SetTimeFn>(sample, 36)(sample, timestampUs * 10);
                Com.Fn<SetTimeFn>(sample, 38)(sample, duration);
                Com.Check(Com.Fn<InputFn>(transform, 24)(transform, inStreamId, sample, 0), "ProcessInput");
            }
            finally { Com.Release(ref sample); }
        }

        private EncodedFrame EncodeAsync(byte[] nv12, long timestampUs)
        {
            // Wait until the hardware MFT requests input; collect any pending output along the way.
            EncodedFrame result = null;
            int safety = 0;
            while (pendingInputs == 0 && safety++ < 32)
            {
                uint evType = NextEvent();
                if (evType == MeTransformNeedInput) pendingInputs++;
                else if (evType == MeTransformHaveOutput) result = PullOneOutput(result);
            }
            if (pendingInputs == 0) return result;
            pendingInputs--;
            FeedInput(nv12, timestampUs);

            // In low-latency mode, hardware MFT emits HaveOutput right after ProcessInput.
            safety = 0;
            while (result == null && safety++ < 32)
            {
                uint evType = NextEvent();
                if (evType == MeTransformNeedInput)
                {
                    pendingInputs++;
                    if (pendingInputs > 0) return null;
                }
                else if (evType == MeTransformHaveOutput)
                {
                    result = PullOneOutput(null);
                }
            }
            return result;
        }

        private uint NextEvent()
        {
            IntPtr ev;
            Com.Check(Com.Fn<GetEventFn>(eventGen, 3)(eventGen, 0, out ev), "GetEvent");
            try
            {
                uint type;
                Com.Check(Com.Fn<GetEventTypeFn>(ev, 33)(ev, out type), "Event.GetType");
                return type;
            }
            finally { Com.Release(ref ev); }
        }

        private EncodedFrame PullOneOutput(EncodedFrame existing)
        {
            IntPtr sample = providesSamples ? IntPtr.Zero : NewSample(outputSize);
            try
            {
                var ob = new OutputBuffer { StreamId = outStreamId, Sample = sample };
                uint status;
                int hr = Com.Fn<OutputFn>(transform, 25)(transform, 0, 1, ref ob, out status);
                Com.Release(ref ob.Events);
                if (hr == NeedMoreInput) return existing;
                if (hr == unchecked((int)0xC00D6D61)) // MF_E_TRANSFORM_STREAM_CHANGE
                {
                    IntPtr newType;
                    if (Com.Fn<GetAvailTypeFn>(transform, 14)(transform, outStreamId, 0, out newType) >= 0)
                    {
                        try { Com.Fn<SetTypeFn>(transform, 16)(transform, outStreamId, newType, 0); }
                        finally { Com.Release(ref newType); }
                    }
                    return existing;
                }
                Com.Check(hr, "ProcessOutput");
                sample = ob.Sample;
                if (sample == IntPtr.Zero) return existing;
                IntPtr buffer = FirstBuffer(sample);
                byte[] bytes;
                try
                {
                    IntPtr data; uint max, length;
                    Com.Check(Com.Fn<LockFn>(buffer, 3)(buffer, out data, out max, out length), "Lock output");
                    try
                    {
                        bytes = new byte[length];
                        Marshal.Copy(data, bytes, 0, (int)length);
                    }
                    finally { Com.Fn<NoArgFn>(buffer, 4)(buffer); }
                }
                finally { Com.Release(ref buffer); }
                long time;
                Com.Fn<GetTimeFn>(sample, 35)(sample, out time);
                if (existing != null && existing.Data != null)
                {
                    var merged = new byte[existing.Data.Length + bytes.Length];
                    Buffer.BlockCopy(existing.Data, 0, merged, 0, existing.Data.Length);
                    Buffer.BlockCopy(bytes, 0, merged, existing.Data.Length, bytes.Length);
                    bytes = merged;
                }
                return new EncodedFrame { TimestampUs = time / 10, Data = bytes, KeyFrame = ContainsNal(bytes, 5) };
            }
            finally { Com.Release(ref sample); }
        }

        private EncodedFrame DrainSync()
        {
            EncodedFrame result = null;
            using (var all = new MemoryStream())
            {
                while (true)
                {
                    IntPtr sample = providesSamples ? IntPtr.Zero : NewSample(outputSize);
                    try
                    {
                        var ob = new OutputBuffer { StreamId = outStreamId, Sample = sample };
                        uint status;
                        int hr = Com.Fn<OutputFn>(transform, 25)(transform, 0, 1, ref ob, out status);
                        Com.Release(ref ob.Events);
                        if (hr == NeedMoreInput) break;
                        Com.Check(hr, "ProcessOutput");
                        sample = ob.Sample;
                        IntPtr buffer = FirstBuffer(sample);
                        try
                        {
                            IntPtr data; uint max, length;
                            Com.Check(Com.Fn<LockFn>(buffer, 3)(buffer, out data, out max, out length), "Lock output");
                            try
                            {
                                var bytes = new byte[length];
                                Marshal.Copy(data, bytes, 0, (int)length);
                                all.Write(bytes, 0, bytes.Length);
                            }
                            finally { Com.Fn<NoArgFn>(buffer, 4)(buffer); }
                        }
                        finally { Com.Release(ref buffer); }
                        long time;
                        Com.Fn<GetTimeFn>(sample, 35)(sample, out time);
                        result = new EncodedFrame { TimestampUs = time / 10 };
                    }
                    finally { Com.Release(ref sample); }
                }
                if (result != null)
                {
                    result.Data = all.ToArray();
                    result.KeyFrame = ContainsNal(result.Data, 5);
                }
            }
            return result;
        }

        /// <summary>True when the Annex B stream contains a NAL unit of the given type.</summary>
        public static bool ContainsNal(byte[] d, int type)
        {
            for (int i = 0; i + 3 < d.Length; i++)
                if (d[i] == 0 && d[i + 1] == 0 && d[i + 2] == 1 && (d[i + 3] & 31) == type) return true;
            return false;
        }

        private static IntPtr NewSample(uint size)
        {
            IntPtr sample, buffer;
            Com.Check(MFCreateSample(out sample), "MFCreateSample");
            int hr = MFCreateMemoryBuffer(size, out buffer);
            if (hr >= 0)
            {
                hr = Com.Fn<PtrFn>(sample, 42)(sample, buffer);
                Com.Release(ref buffer);
            }
            if (hr < 0) Com.Release(ref sample);
            Com.Check(hr, "Allocate media buffer");
            return sample;
        }

        private static IntPtr FirstBuffer(IntPtr sample)
        {
            IntPtr buffer;
            Com.Check(Com.Fn<GetPtrFn>(sample, 41)(sample, out buffer), "ConvertToContiguousBuffer");
            return buffer;
        }

        public void Dispose()
        {
            ResetInstance();
            if (activateObj != IntPtr.Zero)
            {
                try { Com.Fn<NoArgFn>(activateObj, 34)(activateObj); } catch { }
                Com.Release(ref activateObj);
            }
            if (started) { started = false; MFShutdown(); }
        }
    }
}
