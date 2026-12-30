using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace SolDisplay.Engine
{
    /// <summary>Minimal COM vtable caller, so the app needs no third-party interop library.</summary>
    internal static class Com
    {
        private static readonly Dictionary<KeyValuePair<IntPtr, Type>, Delegate> Cache =
            new Dictionary<KeyValuePair<IntPtr, Type>, Delegate>();

        /// <summary>Returns the method at an absolute vtable index (IUnknown occupies 0-2).</summary>
        public static T Fn<T>(IntPtr obj, int index) where T : class
        {
            if (obj == IntPtr.Zero) throw new ObjectDisposedException("COM object");
            IntPtr vtable = Marshal.ReadIntPtr(obj);
            IntPtr method = Marshal.ReadIntPtr(vtable, index * IntPtr.Size);
            var key = new KeyValuePair<IntPtr, Type>(method, typeof(T));
            lock (Cache)
            {
                Delegate d;
                if (!Cache.TryGetValue(key, out d))
                {
                    d = Marshal.GetDelegateForFunctionPointer(method, typeof(T));
                    Cache[key] = d;
                }
                return (T)(object)d;
            }
        }

        public static void Check(int hr, string what)
        {
            if (hr < 0) throw new EngineException(what, hr);
        }

        public static void Release(ref IntPtr p)
        {
            if (p != IntPtr.Zero)
            {
                Marshal.Release(p);
                p = IntPtr.Zero;
            }
        }

        public static IntPtr Query(IntPtr obj, Guid iid, string what)
        {
            IntPtr result;
            Check(Marshal.QueryInterface(obj, ref iid, out result), what);
            return result;
        }
    }

    public sealed class EngineException : Exception
    {
        public EngineException(string what, int hr)
            : base(what + " failed (0x" + hr.ToString("X8") + ")")
        {
            HResult = hr;
        }

        public int Code { get { return HResult; } }
    }
}
