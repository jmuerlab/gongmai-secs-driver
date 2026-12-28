package com.jmuer.gongmai.secs;

import com.sun.jna.Pointer;
import com.sun.jna.ptr.DoubleByReference;
import com.sun.jna.ptr.IntByReference;
import com.sun.jna.ptr.LongByReference;
import com.sun.jna.ptr.PointerByReference;

import java.nio.charset.StandardCharsets;

/**
 * Track 2 native SECS-II Item tree wrapper with zero-cursor random access and RAII cleanup.
 *
 * <p>Owned instances (created via static factory methods or {@link #fromJson(String)}) MUST be
 * closed via {@code try-with-resources} or {@link #close()} unless ownership was transferred to
 * a parent list via {@link #add(SecsItem)} or returned in {@link SecsCallbacks.CustomReply}.
 * Borrowed views (from {@link #at(int)} or callbacks) are read-only and safe to ignore on close.
 */
public final class SecsItem implements AutoCloseable {
    private final SecsLibrary lib;
    private Pointer ptr;
    private boolean owned;

    private SecsItem(SecsLibrary lib, Pointer ptr, boolean owned) {
        this.lib = lib;
        this.ptr = ptr;
        this.owned = owned;
    }

    static SecsItem adopt(SecsLibrary lib, Pointer ptr) {
        return new SecsItem(lib, ptr, ptr != null);
    }

    static SecsItem borrow(SecsLibrary lib, Pointer ptr) {
        return new SecsItem(lib, ptr, false);
    }

    // ---------------- Static Factories ----------------

    public static SecsItem list(SecsItem... children) {
        SecsLibrary lib = SecsLibrary.Loader.get();
        Pointer p = lib.secs_item_new_list();
        if (p == null) {
            throw new SecsException(SecsErrorCode.INTERNAL.getCode(), "secs_item_new_list failed");
        }
        SecsItem root = new SecsItem(lib, p, true);
        try {
            if (children != null) {
                for (SecsItem child : children) {
                    root.add(child);
                }
            }
            return root;
        } catch (RuntimeException ex) {
            root.close();
            throw ex;
        }
    }

    public static SecsItem ascii(String value) {
        SecsLibrary lib = SecsLibrary.Loader.get();
        byte[] bytes = value == null ? new byte[0] : value.getBytes(StandardCharsets.UTF_8);
        Pointer p = lib.secs_item_new_ascii(bytes.length > 0 ? bytes : null, bytes.length);
        if (p == null) {
            throw new SecsException(SecsErrorCode.INTERNAL.getCode(), "secs_item_new_ascii failed");
        }
        return new SecsItem(lib, p, true);
    }

    public static SecsItem binary(byte[] data) {
        SecsLibrary lib = SecsLibrary.Loader.get();
        byte[] raw = data == null ? new byte[0] : data;
        Pointer p = lib.secs_item_new_binary(raw.length > 0 ? raw : null, raw.length);
        if (p == null) {
            throw new SecsException(SecsErrorCode.INTERNAL.getCode(), "secs_item_new_binary failed");
        }
        return new SecsItem(lib, p, true);
    }

    public static SecsItem bool(boolean value) {
        SecsLibrary lib = SecsLibrary.Loader.get();
        Pointer p = lib.secs_item_new_bool(value ? 1 : 0);
        if (p == null) {
            throw new SecsException(SecsErrorCode.INTERNAL.getCode(), "secs_item_new_bool failed");
        }
        return new SecsItem(lib, p, true);
    }

    public static SecsItem i1(byte v) { return newInt(SecsFormat.I1, v); }
    public static SecsItem i2(short v) { return newInt(SecsFormat.I2, v); }
    public static SecsItem i4(int v) { return newInt(SecsFormat.I4, v); }
    public static SecsItem i8(long v) { return newInt(SecsFormat.I8, v); }

    public static SecsItem u1(int v) { return newUint(SecsFormat.U1, v & 0xFFL); }
    public static SecsItem u2(int v) { return newUint(SecsFormat.U2, v & 0xFFFFL); }
    public static SecsItem u4(long v) { return newUint(SecsFormat.U4, v & 0xFFFFFFFFL); }
    public static SecsItem u8(long v) { return newUint(SecsFormat.U8, v); }

    public static SecsItem f4(float v) { return newFloat(SecsFormat.F4, v); }
    public static SecsItem f8(double v) { return newFloat(SecsFormat.F8, v); }

    private static SecsItem newInt(SecsFormat fmt, long v) {
        SecsLibrary lib = SecsLibrary.Loader.get();
        Pointer p = lib.secs_item_new_int(fmt.getCode(), v);
        if (p == null) {
            throw new SecsException(SecsErrorCode.INTERNAL.getCode(), "secs_item_new_int failed");
        }
        return new SecsItem(lib, p, true);
    }

    private static SecsItem newUint(SecsFormat fmt, long v) {
        SecsLibrary lib = SecsLibrary.Loader.get();
        Pointer p = lib.secs_item_new_uint(fmt.getCode(), v);
        if (p == null) {
            throw new SecsException(SecsErrorCode.INTERNAL.getCode(), "secs_item_new_uint failed");
        }
        return new SecsItem(lib, p, true);
    }

    private static SecsItem newFloat(SecsFormat fmt, double v) {
        SecsLibrary lib = SecsLibrary.Loader.get();
        Pointer p = lib.secs_item_new_float(fmt.getCode(), v);
        if (p == null) {
            throw new SecsException(SecsErrorCode.INTERNAL.getCode(), "secs_item_new_float failed");
        }
        return new SecsItem(lib, p, true);
    }

    public static SecsItem fromJson(String typedJson) {
        if (typedJson == null) {
            throw new SecsException(SecsErrorCode.INVALID_ARG.getCode(), "typedJson must not be null");
        }
        SecsLibrary lib = SecsLibrary.Loader.get();
        PointerByReference out = new PointerByReference();
        int rc = lib.secs_item_from_json(typedJson, out);
        if (rc != 0) {
            throw new SecsException(rc, "secs_item_from_json failed");
        }
        return new SecsItem(lib, out.getValue(), true);
    }

    // ---------------- Mutation & Ownership ----------------

    /**
     * Appends an owned child item to this list. On success, ownership transfers to this list
     * and {@code child} becomes detached.
     */
    public SecsItem add(SecsItem child) {
        ensureValid();
        if (child == null || child.ptr == null) {
            throw new SecsException(SecsErrorCode.INVALID_ARG.getCode(), "child item must be non-null and valid");
        }
        if (!child.owned) {
            throw new SecsException(SecsErrorCode.INVALID_ARG.getCode(), "cannot append a borrowed SecsItem");
        }
        int rc = lib.secs_item_list_append(ptr, child.ptr);
        if (rc != 0) {
            throw new SecsException(rc, "secs_item_list_append failed");
        }
        child.owned = false;
        child.ptr = null;
        return this;
    }

    Pointer rawPtr() {
        return ptr;
    }

    Pointer release() {
        if (!owned || ptr == null) {
            return null;
        }
        Pointer p = ptr;
        ptr = null;
        owned = false;
        return p;
    }

    public boolean isValid() {
        return ptr != null;
    }

    // ---------------- Zero-Cursor Inspection ----------------

    public SecsFormat getFormat() {
        ensureValid();
        return SecsFormat.fromCode(lib.secs_item_format(ptr));
    }

    public int count() {
        ensureValid();
        return lib.secs_item_count(ptr);
    }

    /** Returns a borrowed child view at index {@code idx} without mutating cursor state. */
    public SecsItem at(int idx) {
        ensureValid();
        Pointer child = lib.secs_item_at(ptr, idx);
        if (child == null) {
            throw new IndexOutOfBoundsException("SecsItem index out of range: " + idx);
        }
        return new SecsItem(lib, child, false);
    }

    public long asI64() {
        ensureValid();
        LongByReference out = new LongByReference();
        int rc = lib.secs_item_as_i64(ptr, out);
        if (rc != 0) {
            throw new SecsException(rc, "secs_item_as_i64 failed");
        }
        return out.getValue();
    }

    public long asU64() {
        ensureValid();
        LongByReference out = new LongByReference();
        int rc = lib.secs_item_as_u64(ptr, out);
        if (rc != 0) {
            throw new SecsException(rc, "secs_item_as_u64 failed");
        }
        return out.getValue();
    }

    public double asF64() {
        ensureValid();
        DoubleByReference out = new DoubleByReference();
        int rc = lib.secs_item_as_f64(ptr, out);
        if (rc != 0) {
            throw new SecsException(rc, "secs_item_as_f64 failed");
        }
        return out.getValue();
    }

    public boolean asBool() {
        ensureValid();
        IntByReference out = new IntByReference();
        int rc = lib.secs_item_as_bool(ptr, out);
        if (rc != 0) {
            throw new SecsException(rc, "secs_item_as_bool failed");
        }
        return out.getValue() != 0;
    }

    public byte[] asBytes() {
        ensureValid();
        PointerByReference outPtr = new PointerByReference();
        IntByReference outLen = new IntByReference();
        int rc = lib.secs_item_as_bytes(ptr, outPtr, outLen);
        if (rc != 0) {
            throw new SecsException(rc, "secs_item_as_bytes failed");
        }
        int len = outLen.getValue();
        Pointer dataPtr = outPtr.getValue();
        if (dataPtr == null || len <= 0) {
            return new byte[0];
        }
        return dataPtr.getByteArray(0, len);
    }

    public String asString() {
        return new String(asBytes(), StandardCharsets.UTF_8);
    }

    public String toJson() {
        ensureValid();
        PointerByReference out = new PointerByReference();
        int rc = lib.secs_item_to_json(ptr, out);
        if (rc != 0) {
            throw new SecsException(rc, "secs_item_to_json failed");
        }
        return SecsDriver.takeCString(lib, out.getValue());
    }

    public String toSml() {
        ensureValid();
        PointerByReference out = new PointerByReference();
        int rc = lib.secs_item_to_sml(ptr, out);
        if (rc != 0) {
            throw new SecsException(rc, "secs_item_to_sml failed");
        }
        return SecsDriver.takeCString(lib, out.getValue());
    }

    private void ensureValid() {
        if (ptr == null) {
            throw new IllegalStateException("SecsItem is null, closed, or transferred");
        }
    }

    @Override
    public void close() {
        Pointer p = this.ptr;
        boolean wasOwned = this.owned;
        this.ptr = null;
        this.owned = false;
        if (wasOwned && p != null) {
            lib.secs_item_free(p);
        }
    }
}
