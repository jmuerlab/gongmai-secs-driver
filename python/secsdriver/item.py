"""Native SECS-II Item tree builder and zero-cursor reader (Track 2 zero-JSON API)."""

from __future__ import annotations

import ctypes
from typing import Iterator, Optional

from ._native import ErrorCode, SecsFormat, last_error, load_library, take_c_string


class SecsItem:
    """RAII wrapper around a native `secs_item_t*` SECS-II item tree.

    Supports owning trees (freed on `close()` / context-manager exit / GC) and
    non-owning borrowed views (returned by `at(i)` or passed into callbacks).
    """

    def __init__(
        self,
        ptr: Optional[int],
        *,
        owned: bool,
        lib: Optional[ctypes.CDLL] = None,
    ) -> None:
        self._lib = lib if lib is not None else load_library()
        self._ptr: Optional[int] = int(ptr) if ptr else None
        self._owned: bool = bool(owned and self._ptr)

    def __enter__(self) -> "SecsItem":
        return self

    def __exit__(self, exc_type, exc_val, exc_tb) -> None:
        self.close()

    def __del__(self) -> None:
        try:
            self.close()
        except Exception:
            pass

    def close(self) -> None:
        ptr = getattr(self, "_ptr", None)
        owned = getattr(self, "_owned", False)
        if owned and ptr:
            self._ptr = None
            self._owned = False
            self._lib.secs_item_free(ctypes.c_void_p(ptr))
        else:
            self._ptr = None
            self._owned = False

    @property
    def valid(self) -> bool:
        return self._ptr is not None

    @property
    def owned(self) -> bool:
        return self._owned

    @property
    def raw_ptr(self) -> ctypes.c_void_p:
        return ctypes.c_void_p(self._ptr or 0)

    def release(self) -> Optional[int]:
        """Detach and return the raw native `secs_item_t*` pointer, transferring ownership to caller.

        Returns None if this SecsItem is empty or non-owning (borrowed).
        """
        ptr = self._ptr
        if not self._owned or not ptr:
            return None
        self._ptr = None
        self._owned = False
        return ptr

    def _ensure_valid(self) -> int:
        if not self._ptr:
            from .driver import SecsError

            raise SecsError(ErrorCode.INVALID_ARG, "SecsItem is empty or closed")
        return self._ptr

    # Factories

    @classmethod
    def borrow(cls, ptr: Optional[int], *, lib: Optional[ctypes.CDLL] = None) -> "SecsItem":
        return cls(ptr, owned=False, lib=lib)

    @classmethod
    def adopt(cls, ptr: Optional[int], *, lib: Optional[ctypes.CDLL] = None) -> "SecsItem":
        return cls(ptr, owned=bool(ptr), lib=lib)

    @classmethod
    def list(cls, *children: "SecsItem", lib: Optional[ctypes.CDLL] = None) -> "SecsItem":
        native = lib if lib is not None else load_library()
        ptr = native.secs_item_new_list()
        if not ptr:
            from .driver import SecsError

            raise SecsError(ErrorCode.INTERNAL, "secs_item_new_list returned null")
        item = cls(ptr, owned=True, lib=native)
        try:
            for child in children:
                item.add(child)
        except Exception:
            item.close()
            raise
        return item

    @classmethod
    def ascii(cls, text: str, *, lib: Optional[ctypes.CDLL] = None) -> "SecsItem":
        native = lib if lib is not None else load_library()
        raw = text.encode("utf-8")
        ptr = native.secs_item_new_ascii(raw, len(raw))
        if not ptr:
            from .driver import SecsError

            raise SecsError(ErrorCode.INTERNAL, "secs_item_new_ascii returned null")
        return cls(ptr, owned=True, lib=native)

    @classmethod
    def binary(cls, data: bytes | bytearray | memoryview, *, lib: Optional[ctypes.CDLL] = None) -> "SecsItem":
        native = lib if lib is not None else load_library()
        raw = bytes(data)
        buf = ctypes.create_string_buffer(raw, len(raw)) if raw else None
        ptr = native.secs_item_new_binary(ctypes.cast(buf, ctypes.c_void_p) if buf is not None else None, len(raw))
        if not ptr:
            from .driver import SecsError

            raise SecsError(ErrorCode.INTERNAL, "secs_item_new_binary returned null")
        return cls(ptr, owned=True, lib=native)

    @classmethod
    def boolean(cls, value: bool, *, lib: Optional[ctypes.CDLL] = None) -> "SecsItem":
        native = lib if lib is not None else load_library()
        ptr = native.secs_item_new_bool(1 if value else 0)
        if not ptr:
            from .driver import SecsError

            raise SecsError(ErrorCode.INTERNAL, "secs_item_new_bool returned null")
        return cls(ptr, owned=True, lib=native)

    @classmethod
    def _new_int(cls, fmt: SecsFormat, value: int, lib: Optional[ctypes.CDLL]) -> "SecsItem":
        native = lib if lib is not None else load_library()
        ptr = native.secs_item_new_int(int(fmt), int(value))
        if not ptr:
            from .driver import SecsError

            raise SecsError(ErrorCode.INTERNAL, f"secs_item_new_int({fmt.name}) returned null")
        return cls(ptr, owned=True, lib=native)

    @classmethod
    def _new_uint(cls, fmt: SecsFormat, value: int, lib: Optional[ctypes.CDLL]) -> "SecsItem":
        native = lib if lib is not None else load_library()
        ptr = native.secs_item_new_uint(int(fmt), int(value))
        if not ptr:
            from .driver import SecsError

            raise SecsError(ErrorCode.INTERNAL, f"secs_item_new_uint({fmt.name}) returned null")
        return cls(ptr, owned=True, lib=native)

    @classmethod
    def _new_float(cls, fmt: SecsFormat, value: float, lib: Optional[ctypes.CDLL]) -> "SecsItem":
        native = lib if lib is not None else load_library()
        ptr = native.secs_item_new_float(int(fmt), float(value))
        if not ptr:
            from .driver import SecsError

            raise SecsError(ErrorCode.INTERNAL, f"secs_item_new_float({fmt.name}) returned null")
        return cls(ptr, owned=True, lib=native)

    @classmethod
    def i1(cls, v: int, *, lib: Optional[ctypes.CDLL] = None) -> "SecsItem":
        return cls._new_int(SecsFormat.I1, v, lib)

    @classmethod
    def i2(cls, v: int, *, lib: Optional[ctypes.CDLL] = None) -> "SecsItem":
        return cls._new_int(SecsFormat.I2, v, lib)

    @classmethod
    def i4(cls, v: int, *, lib: Optional[ctypes.CDLL] = None) -> "SecsItem":
        return cls._new_int(SecsFormat.I4, v, lib)

    @classmethod
    def i8(cls, v: int, *, lib: Optional[ctypes.CDLL] = None) -> "SecsItem":
        return cls._new_int(SecsFormat.I8, v, lib)

    @classmethod
    def u1(cls, v: int, *, lib: Optional[ctypes.CDLL] = None) -> "SecsItem":
        return cls._new_uint(SecsFormat.U1, v, lib)

    @classmethod
    def u2(cls, v: int, *, lib: Optional[ctypes.CDLL] = None) -> "SecsItem":
        return cls._new_uint(SecsFormat.U2, v, lib)

    @classmethod
    def u4(cls, v: int, *, lib: Optional[ctypes.CDLL] = None) -> "SecsItem":
        return cls._new_uint(SecsFormat.U4, v, lib)

    @classmethod
    def u8(cls, v: int, *, lib: Optional[ctypes.CDLL] = None) -> "SecsItem":
        return cls._new_uint(SecsFormat.U8, v, lib)

    @classmethod
    def f4(cls, v: float, *, lib: Optional[ctypes.CDLL] = None) -> "SecsItem":
        return cls._new_float(SecsFormat.F4, v, lib)

    @classmethod
    def f8(cls, v: float, *, lib: Optional[ctypes.CDLL] = None) -> "SecsItem":
        return cls._new_float(SecsFormat.F8, v, lib)

    @classmethod
    def from_json(cls, typed_json: str, *, lib: Optional[ctypes.CDLL] = None) -> "SecsItem":
        from .driver import SecsError

        native = lib if lib is not None else load_library()
        out = ctypes.c_void_p()
        rc = native.secs_item_from_json(typed_json.encode("utf-8"), ctypes.byref(out))
        if rc != ErrorCode.OK:
            raise SecsError(ErrorCode(rc), last_error(native, 0) or f"secs_item_from_json failed ({rc})")
        return cls(out.value, owned=True, lib=native)

    def add(self, child: "SecsItem") -> "SecsItem":
        """Append an owned child SecsItem into this List (transfers ownership)."""
        from .driver import SecsError

        parent_ptr = self._ensure_valid()
        if not self._owned:
            raise SecsError(ErrorCode.INVALID_ARG, "Cannot append child to a borrowed SecsItem")
        if not isinstance(child, SecsItem) or not child._ptr or not child._owned:
            raise SecsError(ErrorCode.INVALID_ARG, "Child SecsItem must be valid and owned")
        rc = self._lib.secs_item_list_append(ctypes.c_void_p(parent_ptr), ctypes.c_void_p(child._ptr))
        if rc != ErrorCode.OK:
            raise SecsError(ErrorCode(rc), last_error(self._lib, 0) or f"secs_item_list_append failed ({rc})")
        # Ownership transferred to parent list.
        child._ptr = None
        child._owned = False
        return self

    @property
    def format(self) -> SecsFormat:
        ptr = self._ensure_valid()
        return SecsFormat(self._lib.secs_item_format(ctypes.c_void_p(ptr)))

    @property
    def count(self) -> int:
        if not self._ptr:
            return 0
        return int(self._lib.secs_item_count(ctypes.c_void_p(self._ptr)))

    def __len__(self) -> int:
        return self.count

    def at(self, index: int) -> "SecsItem":
        """Return a non-owning view of the child at `index` inside a SECS-II List."""
        ptr = self._ensure_valid()
        if index < 0:
            index += self.count
        if index < 0:
            raise IndexError(f"SecsItem index out of range: {index}")
        child_ptr = self._lib.secs_item_at(ctypes.c_void_p(ptr), index)
        if not child_ptr:
            raise IndexError(f"SecsItem index out of range or not a List: {index}")
        return SecsItem.borrow(child_ptr, lib=self._lib)

    def __getitem__(self, index: int) -> "SecsItem":
        return self.at(index)

    def __iter__(self) -> Iterator["SecsItem"]:
        if self.format != SecsFormat.LIST:
            return
        for i in range(self.count):
            yield self.at(i)

    def as_i64(self) -> int:
        from .driver import SecsError

        ptr = self._ensure_valid()
        out = ctypes.c_int64()
        rc = self._lib.secs_item_as_i64(ctypes.c_void_p(ptr), ctypes.byref(out))
        if rc != ErrorCode.OK:
            raise SecsError(ErrorCode(rc), f"secs_item_as_i64 failed ({rc})")
        return int(out.value)

    def as_u64(self) -> int:
        from .driver import SecsError

        ptr = self._ensure_valid()
        out = ctypes.c_uint64()
        rc = self._lib.secs_item_as_u64(ctypes.c_void_p(ptr), ctypes.byref(out))
        if rc != ErrorCode.OK:
            raise SecsError(ErrorCode(rc), f"secs_item_as_u64 failed ({rc})")
        return int(out.value)

    def as_f64(self) -> float:
        from .driver import SecsError

        ptr = self._ensure_valid()
        out = ctypes.c_double()
        rc = self._lib.secs_item_as_f64(ctypes.c_void_p(ptr), ctypes.byref(out))
        if rc != ErrorCode.OK:
            raise SecsError(ErrorCode(rc), f"secs_item_as_f64 failed ({rc})")
        return float(out.value)

    def as_bool(self) -> bool:
        from .driver import SecsError

        ptr = self._ensure_valid()
        out = ctypes.c_int32()
        rc = self._lib.secs_item_as_bool(ctypes.c_void_p(ptr), ctypes.byref(out))
        if rc != ErrorCode.OK:
            raise SecsError(ErrorCode(rc), f"secs_item_as_bool failed ({rc})")
        return bool(out.value != 0)

    def as_bytes(self) -> bytes:
        from .driver import SecsError

        ptr = self._ensure_valid()
        out_ptr = ctypes.c_void_p()
        out_len = ctypes.c_uint32()
        rc = self._lib.secs_item_as_bytes(
            ctypes.c_void_p(ptr),
            ctypes.byref(out_ptr),
            ctypes.byref(out_len),
        )
        if rc != ErrorCode.OK:
            raise SecsError(ErrorCode(rc), f"secs_item_as_bytes failed ({rc})")
        if not out_ptr.value or out_len.value == 0:
            return b""
        return ctypes.string_at(out_ptr.value, out_len.value)

    def as_str(self) -> str:
        return self.as_bytes().decode("utf-8", errors="replace")

    def to_json(self) -> str:
        from .driver import SecsError

        ptr = self._ensure_valid()
        out_ptr = ctypes.c_void_p()
        rc = self._lib.secs_item_to_json(ctypes.c_void_p(ptr), ctypes.byref(out_ptr))
        if rc != ErrorCode.OK:
            raise SecsError(ErrorCode(rc), last_error(self._lib, 0) or f"secs_item_to_json failed ({rc})")
        return take_c_string(self._lib, out_ptr.value)

    def to_sml(self) -> str:
        from .driver import SecsError

        ptr = self._ensure_valid()
        out_ptr = ctypes.c_void_p()
        rc = self._lib.secs_item_to_sml(ctypes.c_void_p(ptr), ctypes.byref(out_ptr))
        if rc != ErrorCode.OK:
            raise SecsError(ErrorCode(rc), last_error(self._lib, 0) or f"secs_item_to_sml failed ({rc})")
        return take_c_string(self._lib, out_ptr.value)

    def to_python(self):
        """Recursively convert this SECS-II Item tree into native Python values."""
        fmt = self.format
        if fmt == SecsFormat.LIST:
            return [child.to_python() for child in self]
        if fmt == SecsFormat.ASCII:
            return self.as_str()
        if fmt in (SecsFormat.BINARY, SecsFormat.JIS8):
            return self.as_bytes()
        if fmt == SecsFormat.BOOLEAN:
            return self.as_bool()
        if fmt in (SecsFormat.I1, SecsFormat.I2, SecsFormat.I4, SecsFormat.I8):
            return self.as_i64()
        if fmt in (SecsFormat.U1, SecsFormat.U2, SecsFormat.U4, SecsFormat.U8):
            return self.as_u64()
        if fmt in (SecsFormat.F4, SecsFormat.F8):
            return self.as_f64()
        return None
