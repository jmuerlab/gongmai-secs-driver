# Gongmai SECS/GEM Driver — C ABI v1 Complete Reference

[简体中文](./C_ABI_REFERENCE.md) | **English**

- **Header**: [`abi/include/secs_driver.h`](../abi/include/secs_driver.h)
- **ABI Version**: `SECS_ABI_VERSION = 1u`
- **Exported Functions**: **66 `SECS_API` symbols** (strict `cdecl` across all platforms; zero `@N` / `_secs_` mangling on Windows x86)
- **Target Audience**: C99, C++, LabVIEW, Delphi, Rust, Java (JNA / Panama), Qt, and any FFI consumer

---

## 1. ABI Contract & Memory Ownership Rules

1. **Struct Versioning**: Always zero-initialize `secs_init_options_t` and `secs_callbacks_t`, then set:
   - `abi_version = SECS_ABI_VERSION` (`1u`)
   - `struct_size = sizeof(...)` (`88B` / `120B` on 64-bit; `48B` / `64B` on 32-bit)
2. **Heap Output Buffers**: Every `char** out_*` and `uint8_t** out_body` allocated by the library **must** be released via `secs_free(ptr)` (never call the host CRT `free()`).
3. **`secs_item_t` Tree Ownership**:
   - Root items created with `secs_item_new_*` or `secs_item_from_json` must be freed via `secs_item_free(root)` (recursively frees children).
   - Once `secs_item_list_append(list, child)` returns `SECS_OK (0)`, ownership of `child` transfers to `list` — **do NOT free `child` separately**. If append fails, the caller retains ownership.
   - `const secs_item_t*` pointers passed into callbacks are borrowed views — **never free them**.
   - In `on_custom_message`, returning `0` with `*out_reply_item != NULL` transfers ownership of the reply item to the runtime, which encodes it and calls `secs_item_free` automatically.
4. **Thread Safety & Fault Isolation**: Every exported function is thread-safe and recovers internal panics at the ABI boundary; the shared library never calls `exit()`.

---

## 2. Error Codes (`secs_error_code_t`)

| Code | Value | Meaning |
| :--- | :---: | :--- |
| `SECS_OK` | `0` | Success |
| `SECS_ERR_INVALID_ARG` | `-1` | Invalid argument or null pointer |
| `SECS_ERR_INVALID_HANDLE` | `-2` | Invalid or already destroyed handle |
| `SECS_ERR_ABI_MISMATCH` | `-3` | `abi_version` or `struct_size` mismatch |
| `SECS_ERR_LICENSE_REQUIRED` | `-10` | No offline license supplied (Fail-Closed) |
| `SECS_ERR_LICENSE_INVALID` | `-11` | Corrupted credential, invalid signature, or fingerprint mismatch |
| `SECS_ERR_LICENSE_EXPIRED` | `-12` | License expired |
| `SECS_ERR_LICENSE_FEATURE` | `-13` | Missing feature flag (`feat_custom_msg` / `feat_gem300` / `feat_secs1`) |
| `SECS_ERR_LICENSE_QUOTA` | `-14` | Exceeded `max_instances` quota |
| `SECS_ERR_MODEL_INVALID` | `-20` | Invalid model YAML/JSON (including forbidden `mdln`/`model` field) |
| `SECS_ERR_PERSIST` | `-21` | SQLite WAL or external recipe storage error |
| `SECS_ERR_NOT_STARTED` | `-30` | Driver not started |
| `SECS_ERR_ALREADY_STARTED` | `-31` | Driver already started |
| `SECS_ERR_NOT_CONNECTED` | `-32` | HSMS session not Selected |
| `SECS_ERR_TIMEOUT` | `-33` | T3 reply timeout |
| `SECS_ERR_VAR_NOT_FOUND` | `-40` | Unknown VID |
| `SECS_ERR_TYPE_MISMATCH` | `-41` | Value type does not match declared SEMI format |
| `SECS_ERR_PROTOCOL` | `-42` | Protocol error or peer rejection |
| `SECS_ERR_UNSUPPORTED` | `-60` | Feature unsupported in current version |
| `SECS_ERR_INTERNAL` | `-99` | Internal error (inspect via `secs_last_error`) |

---

## 3. All 66 Exported Functions by Group

### A. Version, Memory, Diagnostics & Offline Licensing (7)
- `secs_abi_version`, `secs_free`, `secs_last_error`
- `secs_get_fingerprint`, `secs_license_export_offline_req`, `secs_license_import_file`, `secs_get_license_info`

### B. Lifecycle, Callbacks & Operational Telemetry (9)
- `secs_create`, `secs_set_callbacks`, `secs_start`, `secs_stop`, `secs_destroy`
- `secs_get_bound_addr`, `secs_is_connected`, `secs_set_comms_enabled`, `secs_get_metrics_json`

### C. Track 1: Scalar & Batch Variable Updates (9)
- `secs_set_var_i64`, `secs_set_var_u64`, `secs_set_var_f64`, `secs_set_var_bool`, `secs_set_var_str`, `secs_set_var_bin`
- `secs_set_var_item` (Track 2 native Item update)
- `secs_set_vars_json`, `secs_get_var_json`

### D. Track 2: Native `secs_item_t` Tree Builder & Zero-Cursor Reader (20)
- Constructors & lifecycle: `secs_item_new_list`, `secs_item_new_ascii`, `secs_item_new_binary`, `secs_item_new_bool`, `secs_item_new_int`, `secs_item_new_uint`, `secs_item_new_float`, `secs_item_list_append`, `secs_item_free`
- Zero-cursor readers: `secs_item_format`, `secs_item_count`, `secs_item_at`, `secs_item_as_i64`, `secs_item_as_u64`, `secs_item_as_f64`, `secs_item_as_bool`, `secs_item_as_bytes`
- Conversions: `secs_item_to_json`, `secs_item_from_json`, `secs_item_to_sml`

### E. GEM Events, Alarms, States, Spool, Recipes, Active S2/S7 & Custom SxFy (21)
- GEM core: `secs_trigger_event`, `secs_set_alarm`, `secs_set_control_state`, `secs_set_process_state`, `secs_get_states`, `secs_send_terminal`
- Spooling: `secs_get_spool_status`, `secs_purge_spool`
- Local recipes: `secs_recipe_put`, `secs_recipe_get`, `secs_recipe_delete`, `secs_recipe_list_json`
- Equipment-initiated S2/S7: `secs_request_date_time` (S2F17), `secs_send_loopback` (S2F25), `secs_recipe_inquire_load` (S7F1), `secs_recipe_upload` (S7F3), `secs_recipe_download` (S7F5), `secs_recipe_verify_send` (S7F27)
- Bidirectional custom SxFy (`feat_custom_msg`): `secs_register_custom_handler`, `secs_send_custom_item`, `secs_send_custom_json`

---

## 4. Callback Table (`secs_callbacks_t`, 16 Fields)

| Field | Triggered By | Return Code Semantics |
| :--- | :--- | :--- |
| `abi_version` / `struct_size` / `user_data` | Header & opaque user pointer | — |
| `on_comm_state_changed` | GEM Comm state transition | `void` |
| `on_control_state_changed` | GEM Control state transition | `void` |
| `on_process_state_changed` | Equipment Process state transition | `void` |
| `on_remote_command` | `S2F41` / `S2F49` / `S2F21` | `HCACK` (`0`=OK, `4`=Async) |
| `on_ecid_validate` | `S2F15` pre-write validation | `EAC` (`0`=OK, `1..3`=Denied) |
| `on_ecid_changed` | `S2F15` post-commit notification | `void` |
| `on_recipe_action` | `S7F1`/`S7F3`/`S7F17`/`S7F23` | `ACKC7` / `PPGNT` (`0`=OK) |
| `on_terminal_display` | `S10F3` / `S10F5` | `ACKC10` (`0`=OK) |
| `on_online_request_gate` | `S1F17` online request gate | `!= 0` accept, `0` reject |
| `on_license_event` | Runtime license event | `void` (non-fatal OT protection) |
| `on_sml_log` | Live TX/RX SML audit stream | `void` |
| `on_date_time_set` | `S2F31` Host clock sync | `TIACK` (`0`=OK, non-zero=reject) |
| `on_custom_message` | Inbound Host custom SxFy | `0`=handled (optional `*out_reply_item`), `1`=unhandled (S9F3/S9F5), `2`=abort (SxF0), `<0`=error (S9F7) |
