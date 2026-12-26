"""High-level Pythonic SECS/GEM Equipment Driver wrapper."""

from __future__ import annotations

import ctypes
import json
import logging
import os
from dataclasses import dataclass
from typing import Any, Callable, Optional

from ._native import (
    CUSTOM_MSG_CB,
    DATE_TIME_SET_CB,
    ECID_CHANGED_CB,
    ECID_VALIDATE_CB,
    LICENSE_EVENT_CB,
    ONLINE_GATE_CB,
    RECIPE_ACTION_CB,
    REMOTE_CMD_CB,
    SECS_ABI_VERSION,
    SML_LOG_CB,
    STATE_CHANGE_CB,
    TERMINAL_DISPLAY_CB,
    CommState,
    ControlState,
    ErrorCode,
    LicenseEvent,
    NativeCallbacks,
    NativeInitOptions,
    ProcessState,
    last_error,
    load_library,
    take_c_string,
)
from .item import SecsItem

_LOG = logging.getLogger("secsdriver")


class SecsError(Exception):
    """Exception raised when a native SECS/GEM Driver ABI call returns a non-zero error code."""

    def __init__(self, code: ErrorCode | int, detail: str = "") -> None:
        try:
            self.code = ErrorCode(code)
        except ValueError:
            self.code = code  # type: ignore[assignment]
        self.detail = detail
        msg = f"SecsError(code={int(code)})"
        if detail:
            msg = f"{msg}: {detail}"
        super().__init__(msg)


@dataclass
class DriverStates:
    comm: CommState
    control: ControlState
    process: ProcessState


@dataclass
class InitOptions:
    model_config_path: Optional[str] = None
    model_config_inline: Optional[str] = None
    license_credential: Optional[str] = None
    license_file_path: Optional[str] = None
    license_data_dir: Optional[str] = None
    address_override: Optional[str] = None
    state_db_path: Optional[str] = None
    recipe_dir: Optional[str] = None
    sml_log_dir: Optional[str] = None
    soft_rev: Optional[str] = None


@dataclass
class SecsCallbacks:
    on_comm_state_changed: Optional[Callable[[CommState, CommState], None]] = None
    on_control_state_changed: Optional[Callable[[ControlState, ControlState], None]] = None
    on_process_state_changed: Optional[Callable[[ProcessState, ProcessState], None]] = None
    on_remote_command: Optional[Callable[[str, str, str, SecsItem], int]] = None
    on_ecid_validate: Optional[Callable[[int, str, str], int]] = None
    on_ecid_changed: Optional[Callable[[int, str], None]] = None
    on_recipe_action: Optional[Callable[[str, str, bytes], int]] = None
    on_terminal_display: Optional[Callable[[int, str], int]] = None
    on_online_request_gate: Optional[Callable[[ProcessState], bool]] = None
    on_license_event: Optional[Callable[[LicenseEvent, str], None]] = None
    on_sml_log: Optional[Callable[[str, int, int, str], None]] = None
    on_date_time_set: Optional[Callable[[str], int]] = None
    on_custom_message: Optional[
        Callable[[int, int, bool, int, SecsItem, str], int | tuple[int, Optional[SecsItem]]]
    ] = None


def _opt_bytes(val: Optional[str]) -> Optional[bytes]:
    if not val:
        return None
    return val.encode("utf-8")


def _decode_c_str(raw: Optional[bytes]) -> str:
    if not raw:
        return ""
    return raw.decode("utf-8", errors="replace")


class SecsDriver:
    """Context-managed Pythonic SECS/GEM Equipment Driver over C ABI v1.

    Example::

        with SecsDriver(
            model_config_path="equipment_model.yaml",
            license_file_path="license.lcl2",
        ) as drv:
            drv.set_var(1001, 25.5)
            drv.start()
            ...
    """

    def __init__(
        self,
        options: Optional[InitOptions] = None,
        *,
        model_config_path: Optional[str] = None,
        model_config_inline: Optional[str] = None,
        license_credential: Optional[str] = None,
        license_file_path: Optional[str] = None,
        license_data_dir: Optional[str] = None,
        address_override: Optional[str] = None,
        state_db_path: Optional[str] = None,
        recipe_dir: Optional[str] = None,
        sml_log_dir: Optional[str] = None,
        soft_rev: Optional[str] = None,
        lib_path: Optional[str | os.PathLike[str]] = None,
    ) -> None:
        self._lib = load_library(lib_path)
        self._handle: int = 0
        self._cb_refs: list[Any] = []

        opts = options or InitOptions()
        raw = NativeInitOptions()
        raw.abi_version = SECS_ABI_VERSION
        raw.struct_size = ctypes.sizeof(NativeInitOptions)
        raw.model_config_path = _opt_bytes(model_config_path or opts.model_config_path)
        raw.model_config_inline = _opt_bytes(model_config_inline or opts.model_config_inline)
        raw.license_credential = _opt_bytes(license_credential or opts.license_credential)
        raw.license_file_path = _opt_bytes(license_file_path or opts.license_file_path)
        raw.license_data_dir = _opt_bytes(license_data_dir or opts.license_data_dir)
        raw.address_override = _opt_bytes(address_override or opts.address_override)
        raw.state_db_path = _opt_bytes(state_db_path or opts.state_db_path)
        raw.recipe_dir = _opt_bytes(recipe_dir or opts.recipe_dir)
        raw.sml_log_dir = _opt_bytes(sml_log_dir or opts.sml_log_dir)
        raw.soft_rev = _opt_bytes(soft_rev or opts.soft_rev)

        out_handle = ctypes.c_uint64(0)
        rc = self._lib.secs_create(ctypes.byref(raw), ctypes.byref(out_handle))
        if rc != ErrorCode.OK:
            raise SecsError(rc, last_error(self._lib, 0))
        self._handle = int(out_handle.value)

    def __enter__(self) -> "SecsDriver":
        return self

    def __exit__(self, exc_type, exc_val, exc_tb) -> None:
        self.close()

    def __del__(self) -> None:
        try:
            self.close()
        except Exception:
            pass

    @property
    def handle(self) -> int:
        return self._handle

    @property
    def lib(self) -> ctypes.CDLL:
        return self._lib

    def _ensure_open(self) -> int:
        if not self._handle:
            raise SecsError(ErrorCode.INVALID_HANDLE, "SecsDriver handle is closed")
        return self._handle

    def _check(self, rc: int, op: str) -> None:
        if rc != ErrorCode.OK:
            detail = last_error(self._lib, self._handle)
            raise SecsError(rc, detail or f"{op} failed")

    # ---------------- Static Utilities ----------------

    @staticmethod
    def abi_version(lib_path: Optional[str | os.PathLike[str]] = None) -> int:
        lib = load_library(lib_path)
        return int(lib.secs_abi_version())

    @staticmethod
    def get_fingerprint(lib_path: Optional[str | os.PathLike[str]] = None) -> str:
        lib = load_library(lib_path)
        out = ctypes.c_void_p()
        rc = lib.secs_get_fingerprint(ctypes.byref(out))
        if rc != ErrorCode.OK:
            raise SecsError(rc, last_error(lib, 0))
        return take_c_string(lib, out.value)

    @staticmethod
    def export_offline_request(
        cdkey: Optional[str],
        model_id: int,
        lib_path: Optional[str | os.PathLike[str]] = None,
    ) -> str:
        lib = load_library(lib_path)
        out = ctypes.c_void_p()
        rc = lib.secs_license_export_offline_req(_opt_bytes(cdkey), int(model_id), ctypes.byref(out))
        if rc != ErrorCode.OK:
            raise SecsError(rc, last_error(lib, 0))
        return take_c_string(lib, out.value)

    @staticmethod
    def import_license_file(
        data_dir: Optional[str],
        lcl2_path: str,
        lib_path: Optional[str | os.PathLike[str]] = None,
    ) -> dict[str, Any]:
        lib = load_library(lib_path)
        out = ctypes.c_void_p()
        rc = lib.secs_license_import_file(_opt_bytes(data_dir), lcl2_path.encode("utf-8"), ctypes.byref(out))
        if rc != ErrorCode.OK:
            raise SecsError(rc, last_error(lib, 0))
        raw = take_c_string(lib, out.value)
        return json.loads(raw) if raw else {}

    # ---------------- Lifecycle & Callbacks ----------------

    def set_callbacks(self, callbacks: Optional[SecsCallbacks] = None, **kwargs: Any) -> None:
        """Register synchronous SECS/GEM callbacks. Pass None to clear all callbacks."""
        h = self._ensure_open()
        if callbacks is None and not kwargs:
            rc = self._lib.secs_set_callbacks(h, None)
            self._check(rc, "secs_set_callbacks")
            self._cb_refs = []
            return

        cbs = callbacks if callbacks is not None else SecsCallbacks(**kwargs)
        native_cbs = NativeCallbacks()
        native_cbs.abi_version = SECS_ABI_VERSION
        native_cbs.struct_size = ctypes.sizeof(NativeCallbacks)
        native_cbs.user_data = None
        refs: list[Any] = [native_cbs]
        lib = self._lib

        if cbs.on_comm_state_changed is not None:
            fn_comm = cbs.on_comm_state_changed

            @STATE_CHANGE_CB
            def _on_comm(_ud, from_s, to_s):
                try:
                    fn_comm(CommState(from_s), CommState(to_s))
                except Exception:
                    _LOG.exception("Exception in on_comm_state_changed callback")

            native_cbs.on_comm_state_changed = _on_comm
            refs.append(_on_comm)

        if cbs.on_control_state_changed is not None:
            fn_ctrl = cbs.on_control_state_changed

            @STATE_CHANGE_CB
            def _on_ctrl(_ud, from_s, to_s):
                try:
                    fn_ctrl(ControlState(from_s), ControlState(to_s))
                except Exception:
                    _LOG.exception("Exception in on_control_state_changed callback")

            native_cbs.on_control_state_changed = _on_ctrl
            refs.append(_on_ctrl)

        if cbs.on_process_state_changed is not None:
            fn_proc = cbs.on_process_state_changed

            @STATE_CHANGE_CB
            def _on_proc(_ud, from_s, to_s):
                try:
                    fn_proc(ProcessState(from_s), ProcessState(to_s))
                except Exception:
                    _LOG.exception("Exception in on_process_state_changed callback")

            native_cbs.on_process_state_changed = _on_proc
            refs.append(_on_proc)

        if cbs.on_remote_command is not None:
            fn_rcmd = cbs.on_remote_command

            @REMOTE_CMD_CB
            def _on_rcmd(_ud, rcmd_b, objspec_b, params_json_b, params_item_ptr):
                try:
                    view = SecsItem.borrow(params_item_ptr, lib=lib)
                    return int(
                        fn_rcmd(
                            _decode_c_str(rcmd_b),
                            _decode_c_str(objspec_b),
                            _decode_c_str(params_json_b),
                            view,
                        )
                    ) & 0xFF
                except Exception:
                    _LOG.exception("Exception in on_remote_command callback")
                    return 2  # HCACK=2 cannot perform now

            native_cbs.on_remote_command = _on_rcmd
            refs.append(_on_rcmd)

        if cbs.on_ecid_validate is not None:
            fn_ev = cbs.on_ecid_validate

            @ECID_VALIDATE_CB
            def _on_ecid_val(_ud, ecid, cur_b, new_b):
                try:
                    return int(fn_ev(int(ecid), _decode_c_str(cur_b), _decode_c_str(new_b))) & 0xFF
                except Exception:
                    _LOG.exception("Exception in on_ecid_validate callback")
                    return 2  # EAC=2 busy

            native_cbs.on_ecid_validate = _on_ecid_val
            refs.append(_on_ecid_val)

        if cbs.on_ecid_changed is not None:
            fn_ec = cbs.on_ecid_changed

            @ECID_CHANGED_CB
            def _on_ecid_chg(_ud, ecid, new_b):
                try:
                    fn_ec(int(ecid), _decode_c_str(new_b))
                except Exception:
                    _LOG.exception("Exception in on_ecid_changed callback")

            native_cbs.on_ecid_changed = _on_ecid_chg
            refs.append(_on_ecid_chg)

        if cbs.on_recipe_action is not None:
            fn_ra = cbs.on_recipe_action

            @RECIPE_ACTION_CB
            def _on_recipe(_ud, action_b, ppid_b, body_ptr, body_len):
                try:
                    body = ctypes.string_at(body_ptr, body_len) if (body_ptr and body_len > 0) else b""
                    return int(fn_ra(_decode_c_str(action_b), _decode_c_str(ppid_b), body)) & 0xFF
                except Exception:
                    _LOG.exception("Exception in on_recipe_action callback")
                    return 1

            native_cbs.on_recipe_action = _on_recipe
            refs.append(_on_recipe)

        if cbs.on_terminal_display is not None:
            fn_td = cbs.on_terminal_display

            @TERMINAL_DISPLAY_CB
            def _on_term(_ud, tid, lines_b):
                try:
                    return int(fn_td(int(tid), _decode_c_str(lines_b))) & 0xFF
                except Exception:
                    _LOG.exception("Exception in on_terminal_display callback")
                    return 1

            native_cbs.on_terminal_display = _on_term
            refs.append(_on_term)

        if cbs.on_online_request_gate is not None:
            fn_og = cbs.on_online_request_gate

            @ONLINE_GATE_CB
            def _on_gate(_ud, proc_s):
                try:
                    return 1 if fn_og(ProcessState(proc_s)) else 0
                except Exception:
                    _LOG.exception("Exception in on_online_request_gate callback")
                    return 0

            native_cbs.on_online_request_gate = _on_gate
            refs.append(_on_gate)

        if cbs.on_license_event is not None:
            fn_le = cbs.on_license_event

            @LICENSE_EVENT_CB
            def _on_lic(_ud, code, detail_b):
                try:
                    fn_le(LicenseEvent(code), _decode_c_str(detail_b))
                except Exception:
                    _LOG.exception("Exception in on_license_event callback")

            native_cbs.on_license_event = _on_lic
            refs.append(_on_lic)

        if cbs.on_sml_log is not None:
            fn_sml = cbs.on_sml_log

            @SML_LOG_CB
            def _on_sml(_ud, dir_b, stream, fn, sml_b):
                try:
                    fn_sml(_decode_c_str(dir_b), int(stream), int(fn), _decode_c_str(sml_b))
                except Exception:
                    _LOG.exception("Exception in on_sml_log callback")

            native_cbs.on_sml_log = _on_sml
            refs.append(_on_sml)

        if cbs.on_date_time_set is not None:
            fn_dt = cbs.on_date_time_set

            @DATE_TIME_SET_CB
            def _on_dt(_ud, time_b):
                try:
                    return int(fn_dt(_decode_c_str(time_b))) & 0xFF
                except Exception:
                    _LOG.exception("Exception in on_date_time_set callback")
                    return 1

            native_cbs.on_date_time_set = _on_dt
            refs.append(_on_dt)

        if cbs.on_custom_message is not None:
            fn_cm = cbs.on_custom_message

            @CUSTOM_MSG_CB
            def _on_custom(_ud, stream, fn, wait_reply, sys_bytes, body_ptr, body_json_b, out_reply_ptr):
                if out_reply_ptr:
                    out_reply_ptr[0] = None
                try:
                    body_view = SecsItem.borrow(body_ptr, lib=lib)
                    result = fn_cm(
                        int(stream),
                        int(fn),
                        bool(wait_reply != 0),
                        int(sys_bytes),
                        body_view,
                        _decode_c_str(body_json_b),
                    )
                    reply_item: Optional[SecsItem] = None
                    if isinstance(result, tuple):
                        code = int(result[0])
                        if len(result) >= 2:
                            reply_item = result[1]
                    else:
                        code = int(result)

                    if code == 0 and out_reply_ptr and isinstance(reply_item, SecsItem):
                        released = reply_item.release()
                        if released:
                            out_reply_ptr[0] = released
                    return code
                except Exception:
                    _LOG.exception("Exception in on_custom_message callback")
                    return -1

            native_cbs.on_custom_message = _on_custom
            refs.append(_on_custom)

        # Keep references alive BEFORE passing pointers to native code.
        prev_refs = self._cb_refs
        self._cb_refs = refs
        try:
            rc = self._lib.secs_set_callbacks(h, ctypes.byref(native_cbs))
            self._check(rc, "secs_set_callbacks")
        except Exception:
            self._cb_refs = prev_refs
            raise

    def start(self) -> None:
        h = self._ensure_open()
        self._check(self._lib.secs_start(h), "secs_start")

    def stop(self) -> None:
        h = self._ensure_open()
        self._check(self._lib.secs_stop(h), "secs_stop")

    def close(self) -> None:
        h = getattr(self, "_handle", 0)
        if not h:
            return
        self._handle = 0
        try:
            self._lib.secs_set_callbacks(h, None)
            self._lib.secs_destroy(h)
        finally:
            self._cb_refs = []

    def bound_addr(self) -> str:
        h = self._ensure_open()
        out = ctypes.c_void_p()
        self._check(self._lib.secs_get_bound_addr(h, ctypes.byref(out)), "secs_get_bound_addr")
        return take_c_string(self._lib, out.value)

    def license_info(self) -> dict[str, Any]:
        h = self._ensure_open()
        out = ctypes.c_void_p()
        self._check(self._lib.secs_get_license_info(h, ctypes.byref(out)), "secs_get_license_info")
        raw = take_c_string(self._lib, out.value)
        return json.loads(raw) if raw else {}

    # ---------------- Track 1 & 2 Variables ----------------

    def set_var(self, vid: int, value: int | float | bool | str | bytes | bytearray | SecsItem) -> None:
        """Update a variable (SVID/DVID/ECID) by automatically dispatching on Python type."""
        h = self._ensure_open()
        if isinstance(value, SecsItem):
            self.set_var_item(vid, value)
            return
        if isinstance(value, bool):
            self._check(self._lib.secs_set_var_bool(h, int(vid), 1 if value else 0), "secs_set_var_bool")
        elif isinstance(value, int):
            if value < 0:
                self._check(self._lib.secs_set_var_i64(h, int(vid), value), "secs_set_var_i64")
            else:
                self._check(self._lib.secs_set_var_u64(h, int(vid), value), "secs_set_var_u64")
        elif isinstance(value, float):
            self._check(self._lib.secs_set_var_f64(h, int(vid), value), "secs_set_var_f64")
        elif isinstance(value, str):
            self._check(self._lib.secs_set_var_str(h, int(vid), value.encode("utf-8")), "secs_set_var_str")
        elif isinstance(value, (bytes, bytearray, memoryview)):
            raw = bytes(value)
            buf = ctypes.create_string_buffer(raw, len(raw)) if raw else None
            ptr = ctypes.cast(buf, ctypes.c_void_p) if buf is not None else None
            self._check(self._lib.secs_set_var_bin(h, int(vid), ptr, len(raw)), "secs_set_var_bin")
        else:
            raise TypeError(f"Unsupported variable value type: {type(value).__name__}")

    def set_var_i64(self, vid: int, value: int) -> None:
        h = self._ensure_open()
        self._check(self._lib.secs_set_var_i64(h, int(vid), int(value)), "secs_set_var_i64")

    def set_var_u64(self, vid: int, value: int) -> None:
        h = self._ensure_open()
        self._check(self._lib.secs_set_var_u64(h, int(vid), int(value)), "secs_set_var_u64")

    def set_var_f64(self, vid: int, value: float) -> None:
        h = self._ensure_open()
        self._check(self._lib.secs_set_var_f64(h, int(vid), float(value)), "secs_set_var_f64")

    def set_var_item(self, vid: int, item: SecsItem) -> None:
        h = self._ensure_open()
        fn = getattr(self._lib, "secs_set_var_item", None)
        if fn is None:
            raise SecsError(ErrorCode.UNSUPPORTED, "secs_set_var_item not available in loaded ABI library")
        self._check(fn(h, int(vid), item.raw_ptr), "secs_set_var_item")

    def set_vars_json(self, values: str | dict[str | int, Any]) -> None:
        h = self._ensure_open()
        payload = values if isinstance(values, str) else json.dumps({str(k): v for k, v in values.items()})
        self._check(self._lib.secs_set_vars_json(h, payload.encode("utf-8")), "secs_set_vars_json")

    def get_var_json(self, vid: int) -> str:
        h = self._ensure_open()
        out = ctypes.c_void_p()
        self._check(self._lib.secs_get_var_json(h, int(vid), ctypes.byref(out)), "secs_get_var_json")
        return take_c_string(self._lib, out.value)

    # ---------------- Events, Alarms, States, Terminal ----------------

    def trigger_event(self, ceid: int, transient_dvs: Optional[str | dict[str | int, Any]] = None) -> None:
        h = self._ensure_open()
        payload: Optional[bytes] = None
        if transient_dvs is not None:
            if isinstance(transient_dvs, str):
                payload = transient_dvs.encode("utf-8") if transient_dvs else None
            else:
                payload = json.dumps({str(k): v for k, v in transient_dvs.items()}).encode("utf-8")
        self._check(self._lib.secs_trigger_event(h, int(ceid), payload), "secs_trigger_event")

    def set_alarm(self, alid: int, active: bool) -> None:
        h = self._ensure_open()
        self._check(self._lib.secs_set_alarm(h, int(alid), 1 if active else 0), "secs_set_alarm")

    def set_control_state(self, state: ControlState | int) -> None:
        h = self._ensure_open()
        self._check(self._lib.secs_set_control_state(h, int(state)), "secs_set_control_state")

    def set_process_state(self, state: ProcessState | int) -> None:
        h = self._ensure_open()
        self._check(self._lib.secs_set_process_state(h, int(state)), "secs_set_process_state")

    def get_states(self) -> DriverStates:
        h = self._ensure_open()
        comm = ctypes.c_int32()
        ctrl = ctypes.c_int32()
        proc = ctypes.c_int32()
        self._check(
            self._lib.secs_get_states(h, ctypes.byref(comm), ctypes.byref(ctrl), ctypes.byref(proc)),
            "secs_get_states",
        )
        return DriverStates(
            comm=CommState(comm.value),
            control=ControlState(ctrl.value),
            process=ProcessState(proc.value),
        )

    def send_terminal(self, tid: int, text: str) -> int:
        h = self._ensure_open()
        ack = ctypes.c_uint8()
        self._check(
            self._lib.secs_send_terminal(h, int(tid) & 0xFF, text.encode("utf-8"), ctypes.byref(ack)),
            "secs_send_terminal",
        )
        return int(ack.value)

    # ---------------- Recipes ----------------

    def recipe_put(self, ppid: str, body: bytes | bytearray | str) -> None:
        h = self._ensure_open()
        raw = body.encode("utf-8") if isinstance(body, str) else bytes(body)
        buf = ctypes.create_string_buffer(raw, len(raw)) if raw else None
        ptr = ctypes.cast(buf, ctypes.c_void_p) if buf is not None else None
        self._check(self._lib.secs_recipe_put(h, ppid.encode("utf-8"), ptr, len(raw)), "secs_recipe_put")

    def recipe_get(self, ppid: str) -> bytes:
        h = self._ensure_open()
        out_ptr = ctypes.c_void_p()
        out_len = ctypes.c_uint32()
        self._check(
            self._lib.secs_recipe_get(h, ppid.encode("utf-8"), ctypes.byref(out_ptr), ctypes.byref(out_len)),
            "secs_recipe_get",
        )
        try:
            if not out_ptr.value or out_len.value == 0:
                return b""
            return ctypes.string_at(out_ptr.value, out_len.value)
        finally:
            if out_ptr.value:
                self._lib.secs_free(out_ptr)

    def recipe_delete(self, ppid: str) -> None:
        h = self._ensure_open()
        self._check(self._lib.secs_recipe_delete(h, ppid.encode("utf-8")), "secs_recipe_delete")

    def recipe_list(self) -> list[str]:
        h = self._ensure_open()
        fn = getattr(self._lib, "secs_recipe_list_json", None)
        if fn is None:
            raise SecsError(ErrorCode.UNSUPPORTED, "secs_recipe_list_json not available in loaded ABI library")
        out = ctypes.c_void_p()
        self._check(fn(h, ctypes.byref(out)), "secs_recipe_list_json")
        raw = take_c_string(self._lib, out.value)
        return json.loads(raw) if raw else []

    # ---------------- Operational & Telemetry APIs ----------------

    def set_comms_enabled(self, enable: bool) -> None:
        h = self._ensure_open()
        fn = getattr(self._lib, "secs_set_comms_enabled", None)
        if fn is None:
            raise SecsError(ErrorCode.UNSUPPORTED, "secs_set_comms_enabled not available in loaded ABI library")
        self._check(fn(h, 1 if enable else 0), "secs_set_comms_enabled")

    def is_connected(self) -> bool:
        h = self._ensure_open()
        fn = getattr(self._lib, "secs_is_connected", None)
        if fn is None:
            raise SecsError(ErrorCode.UNSUPPORTED, "secs_is_connected not available in loaded ABI library")
        out = ctypes.c_int32()
        self._check(fn(h, ctypes.byref(out)), "secs_is_connected")
        return bool(out.value != 0)

    def get_spool_status(self) -> dict[str, Any]:
        h = self._ensure_open()
        fn = getattr(self._lib, "secs_get_spool_status", None)
        if fn is None:
            raise SecsError(ErrorCode.UNSUPPORTED, "secs_get_spool_status not available in loaded ABI library")
        out = ctypes.c_void_p()
        self._check(fn(h, ctypes.byref(out)), "secs_get_spool_status")
        raw = take_c_string(self._lib, out.value)
        return json.loads(raw) if raw else {}

    def purge_spool(self) -> None:
        h = self._ensure_open()
        fn = getattr(self._lib, "secs_purge_spool", None)
        if fn is None:
            raise SecsError(ErrorCode.UNSUPPORTED, "secs_purge_spool not available in loaded ABI library")
        self._check(fn(h), "secs_purge_spool")

    def get_metrics(self) -> dict[str, Any]:
        h = self._ensure_open()
        fn = getattr(self._lib, "secs_get_metrics_json", None)
        if fn is None:
            raise SecsError(ErrorCode.UNSUPPORTED, "secs_get_metrics_json not available in loaded ABI library")
        out = ctypes.c_void_p()
        self._check(fn(h, ctypes.byref(out)), "secs_get_metrics_json")
        raw = take_c_string(self._lib, out.value)
        return json.loads(raw) if raw else {}

    # ---------------- Equipment-Initiated S2/S7 Active Requests ----------------

    def request_date_time(self) -> str:
        """Send S2F17 Date and Time Request to Host and return S2F18 timestamp string."""
        h = self._ensure_open()
        out = ctypes.c_void_p()
        self._check(self._lib.secs_request_date_time(h, ctypes.byref(out)), "secs_request_date_time")
        return take_c_string(self._lib, out.value)

    def send_loopback(self, payload: bytes | bytearray | memoryview) -> None:
        """Send S2F25 Loopback Diagnostic Request and verify byte-exact S2F26 echo."""
        h = self._ensure_open()
        raw = bytes(payload)
        buf = ctypes.create_string_buffer(raw, len(raw)) if raw else None
        ptr = ctypes.cast(buf, ctypes.c_void_p) if buf is not None else None
        self._check(self._lib.secs_send_loopback(h, ptr, len(raw)), "secs_send_loopback")

    def recipe_inquire_load(self, ppid: str, length: int) -> int:
        """Send S7F1 Process Program Load Inquire and return S7F2 PPGNT code."""
        h = self._ensure_open()
        ppgnt = ctypes.c_uint8()
        self._check(
            self._lib.secs_recipe_inquire_load(h, ppid.encode("utf-8"), int(length), ctypes.byref(ppgnt)),
            "secs_recipe_inquire_load",
        )
        return int(ppgnt.value)

    def recipe_upload(self, ppid: str, body: bytes | bytearray | str) -> int:
        """Send S7F3 Process Program Send (upload to Host) and return S7F4 ACKC7 code."""
        h = self._ensure_open()
        raw = body.encode("utf-8") if isinstance(body, str) else bytes(body)
        buf = ctypes.create_string_buffer(raw, len(raw)) if raw else None
        ptr = ctypes.cast(buf, ctypes.c_void_p) if buf is not None else None
        ackc7 = ctypes.c_uint8()
        self._check(
            self._lib.secs_recipe_upload(h, ppid.encode("utf-8"), ptr, len(raw), ctypes.byref(ackc7)),
            "secs_recipe_upload",
        )
        return int(ackc7.value)

    def recipe_download(self, ppid: str) -> bytes:
        """Send S7F5 Process Program Request (download from Host) and return S7F6 binary body."""
        h = self._ensure_open()
        out_ptr = ctypes.c_void_p()
        out_len = ctypes.c_uint32()
        self._check(
            self._lib.secs_recipe_download(h, ppid.encode("utf-8"), ctypes.byref(out_ptr), ctypes.byref(out_len)),
            "secs_recipe_download",
        )
        try:
            if not out_ptr.value or out_len.value == 0:
                return b""
            return ctypes.string_at(out_ptr.value, out_len.value)
        finally:
            if out_ptr.value:
                self._lib.secs_free(out_ptr)

    def recipe_verify_send(
        self,
        ppid: str,
        errors: Optional[str | list[dict[str, Any]]] = None,
    ) -> None:
        """Send S7F27 Process Program Verification Send (waits for S7F28)."""
        h = self._ensure_open()
        payload: Optional[bytes] = None
        if errors is not None:
            if isinstance(errors, str):
                payload = errors.encode("utf-8") if errors else None
            else:
                payload = json.dumps(errors).encode("utf-8")
        self._check(
            self._lib.secs_recipe_verify_send(h, ppid.encode("utf-8"), payload),
            "secs_recipe_verify_send",
        )

    # ---------------- Custom SECS-II ----------------

    def register_custom_handler(self, stream: int, function: int, enable: bool = True) -> None:
        """Register/unregister inbound custom Primary routing to callbacks.on_custom_message.

        Pass stream=0, function=0 to toggle the fallback handler for unhandled streams/functions.
        """
        h = self._ensure_open()
        self._check(
            self._lib.secs_register_custom_handler(h, int(stream) & 0xFF, int(function) & 0xFF, 1 if enable else 0),
            "secs_register_custom_handler",
        )

    def send_custom_item(
        self,
        stream: int,
        function: int,
        wait_reply: bool = True,
        req_body: Optional[SecsItem] = None,
    ) -> Optional[SecsItem]:
        h = self._ensure_open()
        out = ctypes.c_void_p()
        self._check(
            self._lib.secs_send_custom_item(
                h,
                int(stream) & 0xFF,
                int(function) & 0xFF,
                1 if wait_reply else 0,
                req_body.raw_ptr if req_body is not None else None,
                ctypes.byref(out) if wait_reply else None,
            ),
            "secs_send_custom_item",
        )
        if wait_reply and out.value:
            return SecsItem.adopt(out.value, lib=self._lib)
        return None

    def send_custom_json(
        self,
        stream: int,
        function: int,
        wait_reply: bool = True,
        req_typed_json: Optional[str] = None,
    ) -> str:
        h = self._ensure_open()
        out = ctypes.c_void_p()
        self._check(
            self._lib.secs_send_custom_json(
                h,
                int(stream) & 0xFF,
                int(function) & 0xFF,
                1 if wait_reply else 0,
                _opt_bytes(req_typed_json),
                ctypes.byref(out) if wait_reply else None,
            ),
            "secs_send_custom_json",
        )
        return take_c_string(self._lib, out.value) if wait_reply else ""
