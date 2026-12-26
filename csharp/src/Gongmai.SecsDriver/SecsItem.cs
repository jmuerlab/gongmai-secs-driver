using System;
using System.Runtime.InteropServices;
using System.Text;

namespace Gongmai.SecsDriver
{
    internal sealed class SafeSecsItemHandle : SafeHandle
    {
        private readonly bool _owns;

        public SafeSecsItemHandle(IntPtr ptr, bool ownsHandle)
            : base(IntPtr.Zero, ownsHandle)
        {
            _owns = ownsHandle;
            SetHandle(ptr);
        }

        public bool OwnsHandle => _owns;

        public override bool IsInvalid => handle == IntPtr.Zero;

        internal IntPtr RawPointer => handle;

        internal void DetachOwnership()
        {
            SetHandleAsInvalid();
        }

        protected override bool ReleaseHandle()
        {
            if (_owns && handle != IntPtr.Zero)
            {
                NativeMethods.secs_item_free(handle);
            }
            return true;
        }
    }

    /// <summary>
    /// Managed IDisposable wrapper over native `secs_item_t*` (Track 2 zero-JSON SECS-II Item tree).
    /// Uses SafeHandle so owned native trees are deterministically freed even on exception paths.
    /// </summary>
    public sealed class SecsItem : IDisposable
    {
        private readonly SafeSecsItemHandle _handle;

        private SecsItem(IntPtr ptr, bool ownsHandle)
        {
            _handle = new SafeSecsItemHandle(ptr, ownsHandle);
        }

        internal static SecsItem Adopt(IntPtr ptr)
        {
            return new SecsItem(ptr, ptr != IntPtr.Zero);
        }

        internal static SecsItem Borrow(IntPtr ptr)
        {
            return new SecsItem(ptr, false);
        }

        internal IntPtr DangerousRawPointer
        {
            get
            {
                if (_handle.IsInvalid || _handle.IsClosed)
                {
                    return IntPtr.Zero;
                }
                return _handle.RawPointer;
            }
        }

        internal IntPtr ReleaseRawPointer()
        {
            if (!IsValid || !_handle.OwnsHandle)
            {
                return IntPtr.Zero;
            }
            IntPtr raw = _handle.RawPointer;
            _handle.DetachOwnership();
            return raw;
        }

        public bool IsValid => !_handle.IsInvalid && !_handle.IsClosed;

        public bool IsOwned => _handle.OwnsHandle;

        /* ---------------- Factories ---------------- */

        public static SecsItem List(params SecsItem[] children)
        {
            IntPtr ptr = NativeMethods.secs_item_new_list();
            if (ptr == IntPtr.Zero)
            {
                throw new SecsException(SecsErrorCode.Internal, "secs_item_new_list returned null");
            }
            SecsItem list = Adopt(ptr);
            if (children != null && children.Length > 0)
            {
                try
                {
                    foreach (SecsItem child in children)
                    {
                        list.Add(child);
                    }
                }
                catch
                {
                    list.Dispose();
                    throw;
                }
            }
            return list;
        }

        public static SecsItem Ascii(string text)
        {
            byte[] utf8 = string.IsNullOrEmpty(text) ? Array.Empty<byte>() : Encoding.UTF8.GetBytes(text);
            IntPtr ptr = NativeMethods.secs_item_new_ascii(utf8.Length > 0 ? utf8 : null, (uint)utf8.Length);
            if (ptr == IntPtr.Zero)
            {
                throw new SecsException(SecsErrorCode.Internal, "secs_item_new_ascii returned null");
            }
            return Adopt(ptr);
        }

        public static SecsItem Binary(byte[] data)
        {
            byte[] buf = data ?? Array.Empty<byte>();
            IntPtr ptr = NativeMethods.secs_item_new_binary(buf.Length > 0 ? buf : null, (uint)buf.Length);
            if (ptr == IntPtr.Zero)
            {
                throw new SecsException(SecsErrorCode.Internal, "secs_item_new_binary returned null");
            }
            return Adopt(ptr);
        }

        public static SecsItem Bool(bool value)
        {
            IntPtr ptr = NativeMethods.secs_item_new_bool(value ? 1 : 0);
            if (ptr == IntPtr.Zero)
            {
                throw new SecsException(SecsErrorCode.Internal, "secs_item_new_bool returned null");
            }
            return Adopt(ptr);
        }

        public static SecsItem I1(sbyte value) => NewInt(SecsFormat.I1, value);
        public static SecsItem I2(short value) => NewInt(SecsFormat.I2, value);
        public static SecsItem I4(int value) => NewInt(SecsFormat.I4, value);
        public static SecsItem I8(long value) => NewInt(SecsFormat.I8, value);

        public static SecsItem U1(byte value) => NewUint(SecsFormat.U1, value);
        public static SecsItem U2(ushort value) => NewUint(SecsFormat.U2, value);
        public static SecsItem U4(uint value) => NewUint(SecsFormat.U4, value);
        public static SecsItem U8(ulong value) => NewUint(SecsFormat.U8, value);

        public static SecsItem F4(float value) => NewFloat(SecsFormat.F4, value);
        public static SecsItem F8(double value) => NewFloat(SecsFormat.F8, value);

        public static SecsItem FromJson(string typedJson)
        {
            if (typedJson == null)
            {
                throw new ArgumentNullException(nameof(typedJson));
            }
            using (var jsonBuf = new NativeMethods.Utf8StringBuffer(typedJson))
            {
                int rc = NativeMethods.secs_item_from_json(jsonBuf.Pointer, out IntPtr outPtr);
                if (rc != (int)SecsErrorCode.Ok)
                {
                    throw new SecsException(
                        (SecsErrorCode)rc,
                        NativeMethods.TakeCString(NativeMethods.secs_last_error(0)));
                }
                return Adopt(outPtr);
            }
        }

        private static SecsItem NewInt(SecsFormat fmt, long v)
        {
            IntPtr ptr = NativeMethods.secs_item_new_int(fmt, v);
            if (ptr == IntPtr.Zero)
            {
                throw new SecsException(SecsErrorCode.Internal, $"secs_item_new_int({fmt}) returned null");
            }
            return Adopt(ptr);
        }

        private static SecsItem NewUint(SecsFormat fmt, ulong v)
        {
            IntPtr ptr = NativeMethods.secs_item_new_uint(fmt, v);
            if (ptr == IntPtr.Zero)
            {
                throw new SecsException(SecsErrorCode.Internal, $"secs_item_new_uint({fmt}) returned null");
            }
            return Adopt(ptr);
        }

        private static SecsItem NewFloat(SecsFormat fmt, double v)
        {
            IntPtr ptr = NativeMethods.secs_item_new_float(fmt, v);
            if (ptr == IntPtr.Zero)
            {
                throw new SecsException(SecsErrorCode.Internal, $"secs_item_new_float({fmt}) returned null");
            }
            return Adopt(ptr);
        }

        /* ---------------- Builder ---------------- */

        /// <summary>
        /// Appends an owned child SecsItem into this SECS-II List and transfers native ownership.
        /// </summary>
        public SecsItem Add(SecsItem child)
        {
            IntPtr parentPtr = EnsureValid();
            if (!_handle.OwnsHandle)
            {
                throw new SecsException(SecsErrorCode.InvalidArg, "Cannot append child to a borrowed SecsItem");
            }
            if (child == null || !child.IsValid || !child._handle.OwnsHandle)
            {
                throw new SecsException(SecsErrorCode.InvalidArg, "Child SecsItem must be valid and owned");
            }
            int rc = NativeMethods.secs_item_list_append(parentPtr, child._handle.RawPointer);
            if (rc != (int)SecsErrorCode.Ok)
            {
                throw new SecsException((SecsErrorCode)rc, "secs_item_list_append failed");
            }
            // Ownership transferred to native parent list; prevent child's SafeHandle from double-freeing.
            child._handle.DetachOwnership();
            GC.KeepAlive(this);
            return this;
        }

        /* ---------------- Zero-Cursor Readers ---------------- */

        public SecsFormat Format
        {
            get
            {
                IntPtr ptr = EnsureValid();
                SecsFormat fmt = NativeMethods.secs_item_format(ptr);
                GC.KeepAlive(this);
                return fmt;
            }
        }

        public uint Count
        {
            get
            {
                if (!IsValid) return 0;
                uint n = NativeMethods.secs_item_count(_handle.RawPointer);
                GC.KeepAlive(this);
                return n;
            }
        }

        /// <summary>
        /// Zero-cursor indexed read into a SECS-II List. Returns a non-owning view bound to the parent tree lifetime.
        /// </summary>
        public SecsItem At(uint index)
        {
            IntPtr ptr = EnsureValid();
            IntPtr child = NativeMethods.secs_item_at(ptr, index);
            GC.KeepAlive(this);
            if (child == IntPtr.Zero)
            {
                throw new ArgumentOutOfRangeException(nameof(index), $"No child at index {index}");
            }
            return Borrow(child);
        }

        public SecsItem this[int index]
        {
            get
            {
                if (index < 0)
                {
                    throw new ArgumentOutOfRangeException(nameof(index));
                }
                return At((uint)index);
            }
        }

        public long AsI64()
        {
            IntPtr ptr = EnsureValid();
            int rc = NativeMethods.secs_item_as_i64(ptr, out long val);
            GC.KeepAlive(this);
            if (rc != (int)SecsErrorCode.Ok)
            {
                throw new SecsException((SecsErrorCode)rc, "secs_item_as_i64 failed");
            }
            return val;
        }

        public ulong AsU64()
        {
            IntPtr ptr = EnsureValid();
            int rc = NativeMethods.secs_item_as_u64(ptr, out ulong val);
            GC.KeepAlive(this);
            if (rc != (int)SecsErrorCode.Ok)
            {
                throw new SecsException((SecsErrorCode)rc, "secs_item_as_u64 failed");
            }
            return val;
        }

        public double AsF64()
        {
            IntPtr ptr = EnsureValid();
            int rc = NativeMethods.secs_item_as_f64(ptr, out double val);
            GC.KeepAlive(this);
            if (rc != (int)SecsErrorCode.Ok)
            {
                throw new SecsException((SecsErrorCode)rc, "secs_item_as_f64 failed");
            }
            return val;
        }

        public bool AsBool()
        {
            IntPtr ptr = EnsureValid();
            int rc = NativeMethods.secs_item_as_bool(ptr, out int val);
            GC.KeepAlive(this);
            if (rc != (int)SecsErrorCode.Ok)
            {
                throw new SecsException((SecsErrorCode)rc, "secs_item_as_bool failed");
            }
            return val != 0;
        }

        public byte[] AsBytes()
        {
            IntPtr ptr = EnsureValid();
            int rc = NativeMethods.secs_item_as_bytes(ptr, out IntPtr dataPtr, out uint len);
            if (rc != (int)SecsErrorCode.Ok)
            {
                GC.KeepAlive(this);
                throw new SecsException((SecsErrorCode)rc, "secs_item_as_bytes failed");
            }
            if (dataPtr == IntPtr.Zero || len == 0)
            {
                GC.KeepAlive(this);
                return Array.Empty<byte>();
            }
            byte[] copy = new byte[len];
            Marshal.Copy(dataPtr, copy, 0, (int)len);
            GC.KeepAlive(this);
            return copy;
        }

        public string AsString()
        {
            byte[] raw = AsBytes();
            return raw.Length == 0 ? string.Empty : Encoding.UTF8.GetString(raw);
        }

        public string ToJson()
        {
            IntPtr ptr = EnsureValid();
            int rc = NativeMethods.secs_item_to_json(ptr, out IntPtr outPtr);
            GC.KeepAlive(this);
            if (rc != (int)SecsErrorCode.Ok)
            {
                throw new SecsException(
                    (SecsErrorCode)rc,
                    NativeMethods.TakeCString(NativeMethods.secs_last_error(0)));
            }
            return NativeMethods.TakeCString(outPtr);
        }

        public string ToSml()
        {
            IntPtr ptr = EnsureValid();
            int rc = NativeMethods.secs_item_to_sml(ptr, out IntPtr outPtr);
            GC.KeepAlive(this);
            if (rc != (int)SecsErrorCode.Ok)
            {
                throw new SecsException(
                    (SecsErrorCode)rc,
                    NativeMethods.TakeCString(NativeMethods.secs_last_error(0)));
            }
            return NativeMethods.TakeCString(outPtr);
        }

        private IntPtr EnsureValid()
        {
            if (!IsValid)
            {
                throw new ObjectDisposedException(nameof(SecsItem), "SecsItem is empty or disposed");
            }
            return _handle.RawPointer;
        }

        public void Dispose()
        {
            _handle.Dispose();
        }
    }
}
