#ifndef GONGMAI_SECS_DRIVER_H
#define GONGMAI_SECS_DRIVER_H

#include <stddef.h>
#include <stdint.h>

#ifdef __cplusplus
extern "C" {
#endif

#if defined(_WIN32) || defined(__CYGWIN__)
  #if defined(SECS_DRIVER_EXPORTS)
    #define SECS_API __declspec(dllexport)
  #else
    #define SECS_API __declspec(dllimport)
  #endif
#elif defined(__GNUC__) && __GNUC__ >= 4
  #define SECS_API __attribute__((visibility("default")))
#else
  #define SECS_API
#endif

/* ============================================================================
 * ABI Version & Return Codes
 * ========================================================================== */

#define SECS_ABI_VERSION 1u

typedef enum secs_error_code {
    SECS_OK                    = 0,
    SECS_ERR_INVALID_ARG       = -1,
    SECS_ERR_INVALID_HANDLE    = -2,
    SECS_ERR_ABI_MISMATCH      = -3,

    /* Licensing (Fail-Closed) */
    SECS_ERR_LICENSE_REQUIRED  = -10,
    SECS_ERR_LICENSE_INVALID   = -11,
    SECS_ERR_LICENSE_EXPIRED   = -12,
    SECS_ERR_LICENSE_FEATURE   = -13,
    SECS_ERR_LICENSE_QUOTA     = -14,

    /* Model & Configuration */
    SECS_ERR_MODEL_INVALID     = -20,
    SECS_ERR_PERSIST           = -21,

    /* Lifecycle & Session */
    SECS_ERR_NOT_STARTED       = -30,
    SECS_ERR_ALREADY_STARTED   = -31,
    SECS_ERR_NOT_CONNECTED     = -32,
    SECS_ERR_TIMEOUT           = -33,

    /* Variables / Events / Alarms / Protocol */
    SECS_ERR_VAR_NOT_FOUND     = -40,
    SECS_ERR_TYPE_MISMATCH     = -41,
    SECS_ERR_PROTOCOL          = -42,
    SECS_ERR_UNSUPPORTED       = -60,
    SECS_ERR_INTERNAL          = -99
} secs_error_code_t;

/* ============================================================================
 * SEMI E5 / E30 Enumerations
 * ========================================================================== */

typedef enum secs_format {
    SECS_FMT_LIST    = 0x00,
    SECS_FMT_BINARY  = 0x20,
    SECS_FMT_BOOLEAN = 0x24,
    SECS_FMT_ASCII   = 0x40,
    SECS_FMT_JIS8    = 0x44,
    SECS_FMT_I8      = 0x60,
    SECS_FMT_I1      = 0x64,
    SECS_FMT_I2      = 0x68,
    SECS_FMT_I4      = 0x70,
    SECS_FMT_F8      = 0x80,
    SECS_FMT_F4      = 0x90,
    SECS_FMT_U8      = 0xA0,
    SECS_FMT_U1      = 0xA4,
    SECS_FMT_U2      = 0xA8,
    SECS_FMT_U4      = 0xB0
} secs_format_t;

typedef enum secs_comm_state {
    SECS_COMM_DISABLED          = 0,
    SECS_COMM_NOT_COMMUNICATING = 1,
    SECS_COMM_COMMUNICATING     = 2
} secs_comm_state_t;

typedef enum secs_control_state {
    SECS_CTRL_OFFLINE           = 0,
    SECS_CTRL_ONLINE_LOCAL      = 1,
    SECS_CTRL_ONLINE_REMOTE     = 2,
    SECS_CTRL_EQUIPMENT_OFFLINE = 3,
    SECS_CTRL_HOST_OFFLINE      = 4,
    SECS_CTRL_ATTEMPT_ONLINE    = 5
} secs_control_state_t;

typedef enum secs_process_state {
    SECS_PROC_INIT      = 0,
    SECS_PROC_IDLE      = 1,
    SECS_PROC_SETUP     = 2,
    SECS_PROC_READY     = 3,
    SECS_PROC_EXECUTING = 4,
    SECS_PROC_PAUSED    = 5
} secs_process_state_t;

typedef enum secs_license_event {
    SECS_LIC_EVENT_VALID    = 1,
    SECS_LIC_EVENT_GRACE    = 2,
    SECS_LIC_EVENT_EXPIRED  = 3,
    SECS_LIC_EVENT_DEGRADED = 4
} secs_license_event_t;

/* Opaque handle to a native SECS-II Item tree (Track 2 zero-JSON API). */
typedef struct secs_item secs_item_t;

/* ============================================================================
 * Initialization & Unified Callback Table
 * ========================================================================== */

/*
 * Note on Equipment Model (MDLN):
 *   Equipment model / MDLN is strictly authoritative from the verified offline
 *   license claims and MUST NOT be supplied or overridden by caller options.
 */
typedef struct secs_init_options {
    uint32_t    abi_version;        /* Must equal SECS_ABI_VERSION */
    uint32_t    struct_size;        /* Must equal sizeof(secs_init_options_t) */

    /* Declarative model configuration (YAML or JSON). Provide path OR inline. */
    const char* model_config_path;
    const char* model_config_inline;

    /* Offline license credential (LCL2 text or file path; or saved in license_data_dir). */
    const char* license_credential;
    const char* license_file_path;
    const char* license_data_dir;

    /* Optional overrides / storage paths (empty = defaults from model config). */
    const char* address_override;   /* e.g. "0.0.0.0:5000" or "127.0.0.1:0" */
    const char* state_db_path;      /* SQLite WAL path; empty = in-memory */
    const char* recipe_dir;         /* Directory for unformatted binary recipes */
    const char* sml_log_dir;        /* Rolling SML/Hex audit log directory */
    const char* soft_rev;           /* Equipment software revision (<= 20 chars) */
} secs_init_options_t;

/* Callback signatures: synchronous return values directly drive SECS-II Secondary ACKs. */
typedef void    (*secs_state_change_cb)(void* user_data, int32_t from_state, int32_t to_state);
typedef uint8_t (*secs_remote_cmd_cb)(void* user_data, const char* rcmd, const char* objspec,
                                      const char* params_json, const secs_item_t* params_item);
typedef uint8_t (*secs_ecid_validate_cb)(void* user_data, uint32_t ecid,
                                         const char* cur_val_json, const char* new_val_json);
typedef void    (*secs_ecid_changed_cb)(void* user_data, uint32_t ecid, const char* new_val_json);
typedef uint8_t (*secs_recipe_action_cb)(void* user_data, const char* action_type,
                                         const char* ppid, const uint8_t* body, uint32_t body_len);
typedef uint8_t (*secs_terminal_display_cb)(void* user_data, uint8_t tid, const char* lines_json);
typedef int32_t (*secs_online_gate_cb)(void* user_data, int32_t process_state);
typedef void    (*secs_license_event_cb)(void* user_data, int32_t event_code, const char* detail_json);
typedef void    (*secs_sml_log_cb)(void* user_data, const char* direction, uint8_t stream,
                                   uint8_t function, const char* sml_text);
/* S2F31 Date and Time Set callback: return 0 (TIACK=OK) to accept, non-zero (e.g. 1) to reject. */
typedef uint8_t (*secs_date_time_set_cb)(void* user_data, const char* time_str);
/*
 * Inbound custom SECS-II Primary message callback (enabled via secs_register_custom_handler).
 * Return codes:
 *   0  = handled (if *out_reply_item != NULL, SDK encodes it as SxF(y+1) reply body and frees
 *        *out_reply_item via secs_item_free automatically; if NULL, empty reply body when wait_reply != 0)
 *   1  = unhandled (fall through to standard S9F3/S9F5)
 *   2  = abort (send SxF0 when wait_reply != 0)
 *  <0  = error (send S9F7 when wait_reply != 0)
 * Note: body_item (NULL if empty body) and body_typed_json are borrowed; do NOT free them.
 */
typedef int32_t (*secs_custom_msg_cb)(void* user_data, uint8_t stream, uint8_t function,
                                      int32_t wait_reply, uint32_t system_bytes,
                                      const secs_item_t* body_item, const char* body_typed_json,
                                      secs_item_t** out_reply_item);

typedef struct secs_callbacks {
    uint32_t                 abi_version;   /* Must equal SECS_ABI_VERSION */
    uint32_t                 struct_size;   /* Must equal sizeof(secs_callbacks_t) */
    void*                    user_data;

    secs_state_change_cb     on_comm_state_changed;
    secs_state_change_cb     on_control_state_changed;
    secs_state_change_cb     on_process_state_changed;
    secs_remote_cmd_cb       on_remote_command;
    secs_ecid_validate_cb    on_ecid_validate;
    secs_ecid_changed_cb     on_ecid_changed;
    secs_recipe_action_cb    on_recipe_action;
    secs_terminal_display_cb on_terminal_display;
    secs_online_gate_cb      on_online_request_gate;
    secs_license_event_cb    on_license_event;
    secs_sml_log_cb          on_sml_log;
    secs_date_time_set_cb    on_date_time_set;
    secs_custom_msg_cb       on_custom_message;
} secs_callbacks_t;

/* ============================================================================
 * A. Version, Memory, Diagnostics & Offline License Management
 * ========================================================================== */

#ifndef SECS_DRIVER_CGO_INTERNAL

SECS_API uint32_t secs_abi_version(void);
SECS_API void     secs_free(void* ptr);
SECS_API char*    secs_last_error(uint64_t handle);

/* Collects cross-platform hardware fingerprint v4 (0-CGO) for offline issuance. */
SECS_API int32_t  secs_get_fingerprint(char** out_fingerprint_hex);

/* Exports an encrypted LCQ2 offline activation request string. */
SECS_API int32_t  secs_license_export_offline_req(const char* cdkey_or_null, uint32_t model_id,
                                                  char** out_lcq2);

/* Imports and verifies an offline LCL2 credential into data_dir; returns info JSON. */
SECS_API int32_t  secs_license_import_file(const char* data_dir, const char* lcl2_path,
                                           char** out_info_json);

/* Returns authoritative license claims JSON (including MDLN, licensed_model, features, perpetual). */
SECS_API int32_t  secs_get_license_info(uint64_t handle, char** out_info_json);

/* ============================================================================
 * B. Driver Lifecycle & Callbacks
 * ========================================================================== */

SECS_API int32_t  secs_create(const secs_init_options_t* opts, uint64_t* out_handle);
SECS_API int32_t  secs_set_callbacks(uint64_t handle, const secs_callbacks_t* cbs);
SECS_API int32_t  secs_start(uint64_t handle);
SECS_API int32_t  secs_stop(uint64_t handle);
SECS_API int32_t  secs_destroy(uint64_t handle);

/* Returns bound listen address (e.g. "127.0.0.1:54321") in Passive mode. Caller frees with secs_free. */
SECS_API int32_t  secs_get_bound_addr(uint64_t handle, char** out_addr);

/* Queries real-time HSMS Selected connection state (*out_connected = 1 if connected, 0 otherwise). */
SECS_API int32_t  secs_is_connected(uint64_t handle, int32_t* out_connected);

/* Enables (enable != 0) or disables (enable == 0) GEM communications (SEMI E30 §6.2; denies S1F13 when disabled). */
SECS_API int32_t  secs_set_comms_enabled(uint64_t handle, int32_t enable);

/* Returns structured runtime operational metrics JSON (connected, states, mdln, soft_rev, uptime, counters, spool, license). Caller frees with secs_free. */
SECS_API int32_t  secs_get_metrics_json(uint64_t handle, char** out_json);

/* ============================================================================
 * C. Track 1: High-Speed Scalar Variable Updates & Atomic Batch JSON
 * ========================================================================== */

SECS_API int32_t  secs_set_var_i64(uint64_t handle, uint32_t vid, int64_t val);
SECS_API int32_t  secs_set_var_u64(uint64_t handle, uint32_t vid, uint64_t val);
SECS_API int32_t  secs_set_var_f64(uint64_t handle, uint32_t vid, double val);
SECS_API int32_t  secs_set_var_bool(uint64_t handle, uint32_t vid, int32_t val);
SECS_API int32_t  secs_set_var_str(uint64_t handle, uint32_t vid, const char* val);
SECS_API int32_t  secs_set_var_bin(uint64_t handle, uint32_t vid, const uint8_t* data, uint32_t len);
SECS_API int32_t  secs_set_var_item(uint64_t handle, uint32_t vid, const secs_item_t* item);
SECS_API int32_t  secs_set_vars_json(uint64_t handle, const char* kv_json);
SECS_API int32_t  secs_get_var_json(uint64_t handle, uint32_t vid, char** out_val_json);

/* ============================================================================
 * D. Track 2: Native SECS-II Item Tree Builder & Zero-Cursor Reader
 * ========================================================================== */

SECS_API secs_item_t*       secs_item_new_list(void);
SECS_API secs_item_t*       secs_item_new_ascii(const char* s, uint32_t len);
SECS_API secs_item_t*       secs_item_new_binary(const uint8_t* data, uint32_t len);
SECS_API secs_item_t*       secs_item_new_bool(int32_t v);
SECS_API secs_item_t*       secs_item_new_int(secs_format_t fmt, int64_t v);
SECS_API secs_item_t*       secs_item_new_uint(secs_format_t fmt, uint64_t v);
SECS_API secs_item_t*       secs_item_new_float(secs_format_t fmt, double v);
SECS_API int32_t            secs_item_list_append(secs_item_t* list, secs_item_t* child);
SECS_API void               secs_item_free(secs_item_t* root);

SECS_API secs_format_t      secs_item_format(const secs_item_t* it);
SECS_API uint32_t           secs_item_count(const secs_item_t* it);
SECS_API const secs_item_t* secs_item_at(const secs_item_t* list, uint32_t idx);
SECS_API int32_t            secs_item_as_i64(const secs_item_t* it, int64_t* out);
SECS_API int32_t            secs_item_as_u64(const secs_item_t* it, uint64_t* out);
SECS_API int32_t            secs_item_as_f64(const secs_item_t* it, double* out);
SECS_API int32_t            secs_item_as_bool(const secs_item_t* it, int32_t* out);
SECS_API int32_t            secs_item_as_bytes(const secs_item_t* it, const uint8_t** out_ptr, uint32_t* out_len);
SECS_API int32_t            secs_item_to_json(const secs_item_t* it, char** out_typed_json);
SECS_API int32_t            secs_item_from_json(const char* typed_json, secs_item_t** out_item);
SECS_API int32_t            secs_item_to_sml(const secs_item_t* it, char** out_sml);

/* ============================================================================
 * E. Events, Alarms, States, Terminal & Custom SECS-II
 * ========================================================================== */

SECS_API int32_t  secs_trigger_event(uint64_t handle, uint32_t ceid, const char* transient_dvs_json);
SECS_API int32_t  secs_set_alarm(uint64_t handle, uint32_t alid, int32_t active);
SECS_API int32_t  secs_set_control_state(uint64_t handle, int32_t state);
SECS_API int32_t  secs_set_process_state(uint64_t handle, int32_t state);
SECS_API int32_t  secs_get_states(uint64_t handle, int32_t* out_comm, int32_t* out_ctrl, int32_t* out_proc);
SECS_API int32_t  secs_send_terminal(uint64_t handle, uint8_t tid, const char* text, uint8_t* out_ackc10);

/* Spooling management (SEMI E30). Caller frees out_json with secs_free. */
SECS_API int32_t  secs_get_spool_status(uint64_t handle, char** out_json);
SECS_API int32_t  secs_purge_spool(uint64_t handle);

/* Recipe helpers (stores locally and persists via StatePersister; triggers optional PPChanged CEID). */
SECS_API int32_t  secs_recipe_put(uint64_t handle, const char* ppid, const uint8_t* body, uint32_t len);
SECS_API int32_t  secs_recipe_get(uint64_t handle, const char* ppid, uint8_t** out_body, uint32_t* out_len);
SECS_API int32_t  secs_recipe_delete(uint64_t handle, const char* ppid);
SECS_API int32_t  secs_recipe_list_json(uint64_t handle, char** out_json);

/* Equipment-initiated S2/S7 active requests to the currently selected Host. */
/* S2F17->S2F18 Date and Time Request; caller frees *out_time_str with secs_free. */
SECS_API int32_t  secs_request_date_time(uint64_t handle, char** out_time_str);
/* S2F25->S2F26 Loopback Diagnostic Request with byte-match verification. */
SECS_API int32_t  secs_send_loopback(uint64_t handle, const uint8_t* payload, uint32_t len);
/* S7F1->S7F2 Process Program Load Inquire; returns PPGNT in *out_ppgnt (if non-NULL). */
SECS_API int32_t  secs_recipe_inquire_load(uint64_t handle, const char* ppid, uint32_t length, uint8_t* out_ppgnt);
/* S7F3->S7F4 Process Program Send (upload to Host); returns ACKC7 in *out_ackc7 (if non-NULL). */
SECS_API int32_t  secs_recipe_upload(uint64_t handle, const char* ppid, const uint8_t* body, uint32_t len, uint8_t* out_ackc7);
/* S7F5->S7F6 Process Program Request (download from Host); caller frees *out_body with secs_free. */
SECS_API int32_t  secs_recipe_download(uint64_t handle, const char* ppid, uint8_t** out_body, uint32_t* out_len);
/* S7F27->S7F28 Process Program Verification Send; errors_json is NULL/empty or JSON array [{"ackc7a":0,"seq_num":1,"err_w7":""}]. */
SECS_API int32_t  secs_recipe_verify_send(uint64_t handle, const char* ppid, const char* errors_json);

/* Custom SECS-II (Track 2 Item & Track 3 Typed-JSON; requires feat_custom_msg license feature). */
/* Registers/unregisters inbound custom Primary routing to callbacks.on_custom_message (stream=0, fn=0 toggles fallback). */
SECS_API int32_t  secs_register_custom_handler(uint64_t handle, uint8_t stream, uint8_t fn, int32_t enable);
SECS_API int32_t  secs_send_custom_item(uint64_t handle, uint8_t stream, uint8_t fn, int32_t wait_reply,
                                        const secs_item_t* req_body, secs_item_t** out_reply_body);
SECS_API int32_t  secs_send_custom_json(uint64_t handle, uint8_t stream, uint8_t fn, int32_t wait_reply,
                                        const char* req_typed_json, char** out_reply_typed_json);

#endif /* !SECS_DRIVER_CGO_INTERNAL */

#ifdef __cplusplus
}
#endif

#endif /* GONGMAI_SECS_DRIVER_H */
