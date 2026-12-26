"""Low-level ctypes bindings matching `include/secs_driver.h` (C ABI v1)."""

from __future__ import annotations

import ctypes
import ctypes.util
import os
import platform
import struct
import sys
from enum import IntEnum
from pathlib import Path
from typing import Optional

SECS_ABI_VERSION = 1


class ErrorCode(IntEnum):
    OK = 0
    INVALID_ARG = -1
    INVALID_HANDLE = -2
    ABI_MISMATCH = -3

    LICENSE_REQUIRED = -10
    LICENSE_INVALID = -11
    LICENSE_EXPIRED = -12
    LICENSE_FEATURE = -13
    LICENSE_QUOTA = -14

    MODEL_INVALID = -20
    PERSIST = -21

    NOT_STARTED = -30
    ALREADY_STARTED = -31
    NOT_CONNECTED = -32
    TIMEOUT = -33

    VAR_NOT_FOUND = -40
    TYPE_MISMATCH = -41
    PROTOCOL = -42
    UNSUPPORTED = -60
    INTERNAL = -99


class SecsFormat(IntEnum):
    LIST = 0x00
    BINARY = 0x20
    BOOLEAN = 0x24
    ASCII = 0x40
    JIS8 = 0x44
    I8 = 0x60
    I1 = 0x64
    I2 = 0x68
    I4 = 0x70
    F8 = 0x80
    F4 = 0x90
    U8 = 0xA0
    U1 = 0xA4
    U2 = 0xA8
    U4 = 0xB0


class CommState(IntEnum):
    DISABLED = 0
    NOT_COMMUNICATING = 1
    COMMUNICATING = 2


class ControlState(IntEnum):
    OFFLINE = 0
    ONLINE_LOCAL = 1
    ONLINE_REMOTE = 2
    EQUIPMENT_OFFLINE = 3
    HOST_OFFLINE = 4
    ATTEMPT_ONLINE = 5


class ProcessState(IntEnum):
    INIT = 0
    IDLE = 1
    SETUP = 2
    READY = 3
    EXECUTING = 4
    PAUSED = 5


class LicenseEvent(IntEnum):
    VALID = 1
    GRACE = 2
    EXPIRED = 3
    DEGRADED = 4


# Callback C function pointer types (matching include/secs_driver.h).
STATE_CHANGE_CB = ctypes.CFUNCTYPE(None, ctypes.c_void_p, ctypes.c_int32, ctypes.c_int32)
REMOTE_CMD_CB = ctypes.CFUNCTYPE(
    ctypes.c_uint8,
    ctypes.c_void_p,
    ctypes.c_char_p,
    ctypes.c_char_p,
    ctypes.c_char_p,
    ctypes.c_void_p,
)
ECID_VALIDATE_CB = ctypes.CFUNCTYPE(
    ctypes.c_uint8,
    ctypes.c_void_p,
    ctypes.c_uint32,
    ctypes.c_char_p,
    ctypes.c_char_p,
)
ECID_CHANGED_CB = ctypes.CFUNCTYPE(
    None,
    ctypes.c_void_p,
    ctypes.c_uint32,
    ctypes.c_char_p,
)
RECIPE_ACTION_CB = ctypes.CFUNCTYPE(
    ctypes.c_uint8,
    ctypes.c_void_p,
    ctypes.c_char_p,
    ctypes.c_char_p,
    ctypes.c_void_p,
    ctypes.c_uint32,
)
TERMINAL_DISPLAY_CB = ctypes.CFUNCTYPE(
    ctypes.c_uint8,
    ctypes.c_void_p,
    ctypes.c_uint8,
    ctypes.c_char_p,
)
ONLINE_GATE_CB = ctypes.CFUNCTYPE(
    ctypes.c_int32,
    ctypes.c_void_p,
    ctypes.c_int32,
)
LICENSE_EVENT_CB = ctypes.CFUNCTYPE(
    None,
    ctypes.c_void_p,
    ctypes.c_int32,
    ctypes.c_char_p,
)
SML_LOG_CB = ctypes.CFUNCTYPE(
    None,
    ctypes.c_void_p,
    ctypes.c_char_p,
    ctypes.c_uint8,
    ctypes.c_uint8,
    ctypes.c_char_p,
)
DATE_TIME_SET_CB = ctypes.CFUNCTYPE(
    ctypes.c_uint8,
    ctypes.c_void_p,
    ctypes.c_char_p,
)
CUSTOM_MSG_CB = ctypes.CFUNCTYPE(
    ctypes.c_int32,
    ctypes.c_void_p,
    ctypes.c_uint8,
    ctypes.c_uint8,
    ctypes.c_int32,
    ctypes.c_uint32,
    ctypes.c_void_p,
    ctypes.c_char_p,
    ctypes.POINTER(ctypes.c_void_p),
)


class NativeInitOptions(ctypes.Structure):
    _fields_ = [
        ("abi_version", ctypes.c_uint32),
        ("struct_size", ctypes.c_uint32),
        ("model_config_path", ctypes.c_char_p),
        ("model_config_inline", ctypes.c_char_p),
        ("license_credential", ctypes.c_char_p),
        ("license_file_path", ctypes.c_char_p),
        ("license_data_dir", ctypes.c_char_p),
        ("address_override", ctypes.c_char_p),
        ("state_db_path", ctypes.c_char_p),
        ("recipe_dir", ctypes.c_char_p),
        ("sml_log_dir", ctypes.c_char_p),
        ("soft_rev", ctypes.c_char_p),
    ]


class NativeCallbacks(ctypes.Structure):
    _fields_ = [
        ("abi_version", ctypes.c_uint32),
        ("struct_size", ctypes.c_uint32),
        ("user_data", ctypes.c_void_p),
        ("on_comm_state_changed", STATE_CHANGE_CB),
        ("on_control_state_changed", STATE_CHANGE_CB),
        ("on_process_state_changed", STATE_CHANGE_CB),
        ("on_remote_command", REMOTE_CMD_CB),
        ("on_ecid_validate", ECID_VALIDATE_CB),
        ("on_ecid_changed", ECID_CHANGED_CB),
        ("on_recipe_action", RECIPE_ACTION_CB),
        ("on_terminal_display", TERMINAL_DISPLAY_CB),
        ("on_online_request_gate", ONLINE_GATE_CB),
        ("on_license_event", LICENSE_EVENT_CB),
        ("on_sml_log", SML_LOG_CB),
        ("on_date_time_set", DATE_TIME_SET_CB),
        ("on_custom_message", CUSTOM_MSG_CB),
    ]


def _candidate_library_names() -> list[str]:
    system = platform.system().lower()
    if system == "darwin":
        return ["libsecsdriver.dylib"]
    if system == "windows":
        is_64 = struct.calcsize("P") == 8
        if is_64:
            return ["secsdriver_x64.dll", "secsdriver.dll"]
        return ["secsdriver_x86.dll", "secsdriver.dll"]
    return ["libsecsdriver.so"]


def _resolve_library_path(explicit_path: Optional[str | os.PathLike[str]] = None) -> str:
    if explicit_path:
        p = Path(explicit_path)
        if p.exists():
            return str(p.resolve())
        return str(explicit_path)

    env_path = os.environ.get("SECS_DRIVER_LIB")
    if env_path:
        return env_path

    names = _candidate_library_names()
    pkg_dir = Path(__file__).resolve().parent
    search_dirs = [
        pkg_dir,
        pkg_dir / "lib",
        Path.cwd(),
        Path.cwd() / "native",
        Path.cwd() / "dist",
        pkg_dir.parents[1] / "native" if len(pkg_dir.parents) >= 2 else pkg_dir,
        pkg_dir.parents[2] / "dist" if len(pkg_dir.parents) >= 3 else pkg_dir,
    ]
    for directory in search_dirs:
        for name in names:
            cand = directory / name
            if cand.is_file():
                return str(cand)

    found = ctypes.util.find_library("secsdriver")
    if found:
        return found

    return names[0]


def _bind_symbol(lib: ctypes.CDLL, name: str, argtypes: list, restype, required: bool = True) -> None:
    fn = getattr(lib, name, None)
    if fn is None:
        if required:
            raise AttributeError(f"Required C ABI symbol '{name}' not found in native library")
        return
    fn.argtypes = argtypes
    fn.restype = restype


def _configure_prototypes(lib: ctypes.CDLL) -> None:
    c_u8 = ctypes.c_uint8
    c_i32 = ctypes.c_int32
    c_u32 = ctypes.c_uint32
    c_i64 = ctypes.c_int64
    c_u64 = ctypes.c_uint64
    c_f64 = ctypes.c_double
    c_vp = ctypes.c_void_p
    c_cp = ctypes.c_char_p
    p_vp = ctypes.POINTER(ctypes.c_void_p)
    p_i32 = ctypes.POINTER(ctypes.c_int32)
    p_u32 = ctypes.POINTER(ctypes.c_uint32)
    p_i64 = ctypes.POINTER(ctypes.c_int64)
    p_u64 = ctypes.POINTER(ctypes.c_uint64)
    p_f64 = ctypes.POINTER(ctypes.c_double)
    p_u8 = ctypes.POINTER(ctypes.c_uint8)

    # A. Version, Memory, Diagnostics & Offline License Management
    _bind_symbol(lib, "secs_abi_version", [], c_u32)
    _bind_symbol(lib, "secs_free", [c_vp], None)
    # NOTE: restype is c_void_p (not c_char_p) so callers can free with secs_free().
    _bind_symbol(lib, "secs_last_error", [c_u64], c_vp)
    _bind_symbol(lib, "secs_get_fingerprint", [p_vp], c_i32)
    _bind_symbol(lib, "secs_license_export_offline_req", [c_cp, c_u32, p_vp], c_i32)
    _bind_symbol(lib, "secs_license_import_file", [c_cp, c_cp, p_vp], c_i32)
    _bind_symbol(lib, "secs_get_license_info", [c_u64, p_vp], c_i32)

    # B. Driver Lifecycle & Callbacks
    _bind_symbol(lib, "secs_create", [ctypes.POINTER(NativeInitOptions), p_u64], c_i32)
    _bind_symbol(lib, "secs_set_callbacks", [c_u64, c_vp], c_i32)
    _bind_symbol(lib, "secs_start", [c_u64], c_i32)
    _bind_symbol(lib, "secs_stop", [c_u64], c_i32)
    _bind_symbol(lib, "secs_destroy", [c_u64], c_i32)
    _bind_symbol(lib, "secs_get_bound_addr", [c_u64, p_vp], c_i32)

    # C. Track 1: Scalar & Batch Variables
    _bind_symbol(lib, "secs_set_var_i64", [c_u64, c_u32, c_i64], c_i32)
    _bind_symbol(lib, "secs_set_var_u64", [c_u64, c_u32, c_u64], c_i32)
    _bind_symbol(lib, "secs_set_var_f64", [c_u64, c_u32, c_f64], c_i32)
    _bind_symbol(lib, "secs_set_var_bool", [c_u64, c_u32, c_i32], c_i32)
    _bind_symbol(lib, "secs_set_var_str", [c_u64, c_u32, c_cp], c_i32)
    _bind_symbol(lib, "secs_set_var_bin", [c_u64, c_u32, c_vp, c_u32], c_i32)
    _bind_symbol(lib, "secs_set_vars_json", [c_u64, c_cp], c_i32)
    _bind_symbol(lib, "secs_get_var_json", [c_u64, c_u32, p_vp], c_i32)

    # D. Track 2: Native SECS-II Item Tree Builder & Zero-Cursor Reader
    _bind_symbol(lib, "secs_item_new_list", [], c_vp)
    _bind_symbol(lib, "secs_item_new_ascii", [c_cp, c_u32], c_vp)
    _bind_symbol(lib, "secs_item_new_binary", [c_vp, c_u32], c_vp)
    _bind_symbol(lib, "secs_item_new_bool", [c_i32], c_vp)
    _bind_symbol(lib, "secs_item_new_int", [c_i32, c_i64], c_vp)
    _bind_symbol(lib, "secs_item_new_uint", [c_i32, c_u64], c_vp)
    _bind_symbol(lib, "secs_item_new_float", [c_i32, c_f64], c_vp)
    _bind_symbol(lib, "secs_item_list_append", [c_vp, c_vp], c_i32)
    _bind_symbol(lib, "secs_item_free", [c_vp], None)

    _bind_symbol(lib, "secs_item_format", [c_vp], c_i32)
    _bind_symbol(lib, "secs_item_count", [c_vp], c_u32)
    _bind_symbol(lib, "secs_item_at", [c_vp, c_u32], c_vp)
    _bind_symbol(lib, "secs_item_as_i64", [c_vp, p_i64], c_i32)
    _bind_symbol(lib, "secs_item_as_u64", [c_vp, p_u64], c_i32)
    _bind_symbol(lib, "secs_item_as_f64", [c_vp, p_f64], c_i32)
    _bind_symbol(lib, "secs_item_as_bool", [c_vp, p_i32], c_i32)
    _bind_symbol(lib, "secs_item_as_bytes", [c_vp, p_vp, p_u32], c_i32)
    _bind_symbol(lib, "secs_item_to_json", [c_vp, p_vp], c_i32)
    _bind_symbol(lib, "secs_item_from_json", [c_cp, p_vp], c_i32)
    _bind_symbol(lib, "secs_item_to_sml", [c_vp, p_vp], c_i32)

    # E. Events, Alarms, States, Terminal, Recipes & Custom SECS-II
    _bind_symbol(lib, "secs_trigger_event", [c_u64, c_u32, c_cp], c_i32)
    _bind_symbol(lib, "secs_set_alarm", [c_u64, c_u32, c_i32], c_i32)
    _bind_symbol(lib, "secs_set_control_state", [c_u64, c_i32], c_i32)
    _bind_symbol(lib, "secs_set_process_state", [c_u64, c_i32], c_i32)
    _bind_symbol(lib, "secs_get_states", [c_u64, p_i32, p_i32, p_i32], c_i32)
    _bind_symbol(lib, "secs_send_terminal", [c_u64, c_u8, c_cp, p_u8], c_i32)

    _bind_symbol(lib, "secs_recipe_put", [c_u64, c_cp, c_vp, c_u32], c_i32)
    _bind_symbol(lib, "secs_recipe_get", [c_u64, c_cp, p_vp, p_u32], c_i32)
    _bind_symbol(lib, "secs_recipe_delete", [c_u64, c_cp], c_i32)

    # Equipment-initiated S2/S7 active requests
    _bind_symbol(lib, "secs_request_date_time", [c_u64, p_vp], c_i32)
    _bind_symbol(lib, "secs_send_loopback", [c_u64, c_vp, c_u32], c_i32)
    _bind_symbol(lib, "secs_recipe_inquire_load", [c_u64, c_cp, c_u32, p_u8], c_i32)
    _bind_symbol(lib, "secs_recipe_upload", [c_u64, c_cp, c_vp, c_u32, p_u8], c_i32)
    _bind_symbol(lib, "secs_recipe_download", [c_u64, c_cp, p_vp, p_u32], c_i32)
    _bind_symbol(lib, "secs_recipe_verify_send", [c_u64, c_cp, c_cp], c_i32)

    _bind_symbol(lib, "secs_register_custom_handler", [c_u64, c_u8, c_u8, c_i32], c_i32)
    _bind_symbol(lib, "secs_send_custom_item", [c_u64, c_u8, c_u8, c_i32, c_vp, p_vp], c_i32)
    _bind_symbol(lib, "secs_send_custom_json", [c_u64, c_u8, c_u8, c_i32, c_cp, p_vp], c_i32)

    # Operational extensions (frozen in C ABI v1)
    _bind_symbol(lib, "secs_set_comms_enabled", [c_u64, c_i32], c_i32)
    _bind_symbol(lib, "secs_is_connected", [c_u64, p_i32], c_i32)
    _bind_symbol(lib, "secs_get_spool_status", [c_u64, p_vp], c_i32)
    _bind_symbol(lib, "secs_purge_spool", [c_u64], c_i32)
    _bind_symbol(lib, "secs_get_metrics_json", [c_u64, p_vp], c_i32)
    _bind_symbol(lib, "secs_recipe_list_json", [c_u64, p_vp], c_i32)
    _bind_symbol(lib, "secs_set_var_item", [c_u64, c_u32, c_vp], c_i32)


_DEFAULT_LIB_CACHE: dict[str, ctypes.CDLL] = {}


def load_library(lib_path: Optional[str | os.PathLike[str]] = None) -> ctypes.CDLL:
    """Load and configure the native Gongmai SECS/GEM Driver shared library."""
    resolved = _resolve_library_path(lib_path)
    cached = _DEFAULT_LIB_CACHE.get(resolved)
    if cached is not None:
        return cached
    if sys.platform == "win32" and Path(resolved).is_file():
        os.add_dll_directory(str(Path(resolved).parent))
    lib = ctypes.CDLL(resolved)
    _configure_prototypes(lib)
    _DEFAULT_LIB_CACHE[resolved] = lib
    return lib


def take_c_string(lib: ctypes.CDLL, ptr_val: Optional[int]) -> str:
    """Decode a heap-allocated C UTF-8 string and immediately free it via `secs_free`."""
    if not ptr_val:
        return ""
    try:
        return ctypes.string_at(ptr_val).decode("utf-8", errors="replace")
    finally:
        lib.secs_free(ctypes.c_void_p(ptr_val))


def last_error(lib: ctypes.CDLL, handle: int = 0) -> str:
    ptr = lib.secs_last_error(handle)
    return take_c_string(lib, ptr)
