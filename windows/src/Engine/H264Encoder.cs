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

    /// <summary>Low-latency H.264 (Annex B) encoder using the Media Foundation codec built into Windows.</summary>
    public sealed class H264Encoder : IDisposable
    {
        private const int NeedMoreInput = unchecked((int)0xC00D6D72);
        private static readonly Guid ClsidEncoder = new Guid("6ca50344-051a-4ded-9779-a43305165e35");
        private static readonly Guid IidTransform = new Guid("bf94c121-5b05-4e6f-8000-ba598961414d");
        private static readonly Guid IidCodecApi = new Guid("901db4c7-31ce-41a2-85dc-8fa0bf41b8da");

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

        private static readonly Guid LowLatency = new Guid("9c27891a-ed7a-40e1-88e8-b22727a024ee");
        private static readonly Guid RateControl = new Guid("1c0608e9-370c-4710-8a58-cb6181c42423");
        private static readonly Guid MeanBitrate = new Guid("f7222374-2144-4815-b550-a37f8e12ee52");
        private static readonly Guid GopSize = new Guid("95f31b26-95a4-41aa-9303-246a7fc6eef1");
        private static readonly Guid ForceKey = new Guid("398c1b98-8353-475a-9ef2-8f265d260345");

        [DllImport("mfplat.dll")] private static extern int MFStartup(uint version, uint flags);
        [DllImport("mfplat.dll")] private static extern int MFShutdown();
        [DllImport("mfplat.dll")] private static extern int MFCreateMediaType(out IntPtr type);
        [DllImport("mfplat.dll")] private static extern int MFCreateSample(out IntPtr sample);
        [DllImport("mfplat.dll")] private static extern int MFCreateMemoryBuffer(uint size, out IntPtr buffer);
        [DllImport("ole32.dll")]
        private static extern int CoCreateInstance(ref Guid clsid, IntPtr outer, uint context, ref Guid iid, out IntPtr obj);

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

        private delegate int SetU32(IntPtr self, ref Guid key, uint value);
        private delegate int SetU64(IntPtr self, ref Guid key, ulong value);
        private delegate int SetGuidFn(IntPtr self, ref Guid key, ref Guid value);
        private delegate int SetTypeFn(IntPtr self, uint stream, IntPtr type, uint flags);
        private delegate int StreamInfoFn(IntPtr self, uint stream, out OutputStreamInfo info);
        private delegate int MessageFn(IntPtr self, uint message, UIntPtr param);
        private delegate int InputFn(IntPtr self, uint stream, IntPtr sample, uint flags);
        private delegate int OutputFn(IntPtr self, uint flags, uint count, ref OutputBuffer buffer, out uint status);
        private delegate int LockFn(IntPtr self, out IntPtr data, out uint max, out uint current);
        private delegate int NoArgFn(IntPtr self);
        private delegate int SetLengthFn(IntPtr self, uint length);
        private delegate int SetTimeFn(IntPtr self, long time);
        private delegate int GetTimeFn(IntPtr self, out long time);
        private delegate int PtrFn(IntPtr self, IntPtr value);
        private delegate int GetPtrFn(IntPtr self, out IntPtr value);
        private delegate int CodecSetFn(IntPtr self, ref Guid key, ref Variant value);

        private IntPtr transform, codec;
        private bool started;
        private readonly long duration;
        private readonly uint outputSize;
        private readonly int inputSize;

        public int Width { get; private set; }
        public int Height { get; private set; }

        public H264Encoder(int width, int height, int fps, int bitrate)
        {
            Width = width; Height = height;
            duration = 10000000L / fps;
            inputSize = width * height * 3 / 2;
            Com.Check(MFStartup(0x00020070, 1), "MFStartup");
            started = true;
            try
            {
                Guid clsid = ClsidEncoder, iid = IidTransform;
                Com.Check(CoCreateInstance(ref clsid, IntPtr.Zero, 1, ref iid, out transform), "Create H.264 encoder");
                codec = Com.Query(transform, IidCodecApi, "ICodecAPI");
                SetCodec(LowLatency, true);
                SetCodec(RateControl, 0u); // constant bitrate keeps network queueing predictable
                SetCodec(MeanBitrate, (uint)bitrate);
                SetCodec(GopSize, (uint)(fps * 10));

                IntPtr type = NewType(H264, fps);
                try
                {
                    Set32(type, AvgBitrate, (uint)bitrate);
                    Set32(type, Profile, 77); // Main: decoded in hardware by every supported phone
                    Com.Check(Com.Fn<SetTypeFn>(transform, 16)(transform, 0, type, 0), "SetOutputType");
                }
                finally { Com.Release(ref type); }
                type = NewType(Nv12, fps);
                try { Com.Check(Com.Fn<SetTypeFn>(transform, 15)(transform, 0, type, 0), "SetInputType"); }
                finally { Com.Release(ref type); }

                OutputStreamInfo info;
                Com.Check(Com.Fn<StreamInfoFn>(transform, 7)(transform, 0, out info), "GetOutputStreamInfo");
                outputSize = Math.Max(info.Size, (uint)inputSize);
                Message(0x10000000); // begin streaming
                Message(0x10000003); // start of stream
            }
            catch
            {
                Dispose();
                throw;
            }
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
            var v = new Variant { Type = 19, UInt = value };
            return Com.Fn<CodecSetFn>(codec, 9)(codec, ref key, ref v);
        }

        private int SetCodec(Guid key, bool value)
        {
            var v = new Variant { Type = 11, Bool = (short)(value ? -1 : 0) };
            return Com.Fn<CodecSetFn>(codec, 9)(codec, ref key, ref v);
        }

        /// <summary>Changes the bitrate without restarting the stream. Returns false when the codec refuses.</summary>
        public bool SetBitrate(int bitrate) { return SetCodec(MeanBitrate, (uint)bitrate) >= 0; }

        public void RequestKeyFrame() { SetCodec(ForceKey, 1u); }

        /// <summary>Encodes one NV12 frame. Returns null while the codec is still buffering.</summary>
        public EncodedFrame Encode(byte[] nv12, long timestampUs)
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
                Com.Check(Com.Fn<InputFn>(transform, 24)(transform, 0, sample, 0), "ProcessInput");
            }
            finally { Com.Release(ref sample); }
            return Drain();
        }

        private EncodedFrame Drain()
        {
            EncodedFrame result = null;
            using (var all = new MemoryStream())
            {
                while (true)
                {
                    IntPtr sample = NewSample(outputSize);
                    try
                    {
                        var ob = new OutputBuffer { Sample = sample };
                        uint status;
                        int hr = Com.Fn<OutputFn>(transform, 25)(transform, 0, 1, ref ob, out status);
                        Com.Release(ref ob.Events);
                        if (hr == NeedMoreInput) break;
                        Com.Check(hr, "ProcessOutput");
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
            Com.Release(ref codec);
            Com.Release(ref transform);
            if (started) { started = false; MFShutdown(); }
        }
    }
}
