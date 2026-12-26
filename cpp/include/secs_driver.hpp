#ifndef GONGMAI_SECS_DRIVER_HPP
#define GONGMAI_SECS_DRIVER_HPP

#include <cstdint>
#include <cstring>
#include <functional>
#include <memory>
#include <mutex>
#include <stdexcept>
#include <string>
#include <string_view>
#include <utility>
#include <vector>

#include "secs_driver.h"

namespace gongmai {
namespace secs {

enum class ErrorCode : int32_t {
    Ok              = SECS_OK,
    InvalidArg      = SECS_ERR_INVALID_ARG,
    InvalidHandle   = SECS_ERR_INVALID_HANDLE,
    AbiMismatch     = SECS_ERR_ABI_MISMATCH,
    LicenseRequired = SECS_ERR_LICENSE_REQUIRED,
    LicenseInvalid  = SECS_ERR_LICENSE_INVALID,
    LicenseExpired  = SECS_ERR_LICENSE_EXPIRED,
    LicenseFeature  = SECS_ERR_LICENSE_FEATURE,
    LicenseQuota    = SECS_ERR_LICENSE_QUOTA,
    ModelInvalid    = SECS_ERR_MODEL_INVALID,
    Persist         = SECS_ERR_PERSIST,
    NotStarted      = SECS_ERR_NOT_STARTED,
    AlreadyStarted  = SECS_ERR_ALREADY_STARTED,
    NotConnected    = SECS_ERR_NOT_CONNECTED,
    Timeout         = SECS_ERR_TIMEOUT,
    VarNotFound     = SECS_ERR_VAR_NOT_FOUND,
    TypeMismatch    = SECS_ERR_TYPE_MISMATCH,
    Protocol        = SECS_ERR_PROTOCOL,
    Unsupported     = SECS_ERR_UNSUPPORTED,
    Internal        = SECS_ERR_INTERNAL
};

enum class Format : int32_t {
    List    = SECS_FMT_LIST,
    Binary  = SECS_FMT_BINARY,
    Boolean = SECS_FMT_BOOLEAN,
    Ascii   = SECS_FMT_ASCII,
    Jis8    = SECS_FMT_JIS8,
    I8      = SECS_FMT_I8,
    I1      = SECS_FMT_I1,
    I2      = SECS_FMT_I2,
    I4      = SECS_FMT_I4,
    F8      = SECS_FMT_F8,
    F4      = SECS_FMT_F4,
    U8      = SECS_FMT_U8,
    U1      = SECS_FMT_U1,
    U2      = SECS_FMT_U2,
    U4      = SECS_FMT_U4
};

enum class CommState : int32_t {
    Disabled         = SECS_COMM_DISABLED,
    NotCommunicating = SECS_COMM_NOT_COMMUNICATING,
    Communicating    = SECS_COMM_COMMUNICATING
};

enum class ControlState : int32_t {
    Offline          = SECS_CTRL_OFFLINE,
    OnlineLocal      = SECS_CTRL_ONLINE_LOCAL,
    OnlineRemote     = SECS_CTRL_ONLINE_REMOTE,
    EquipmentOffline = SECS_CTRL_EQUIPMENT_OFFLINE,
    HostOffline      = SECS_CTRL_HOST_OFFLINE,
    AttemptOnline    = SECS_CTRL_ATTEMPT_ONLINE
};

enum class ProcessState : int32_t {
    Init      = SECS_PROC_INIT,
    Idle      = SECS_PROC_IDLE,
    Setup     = SECS_PROC_SETUP,
    Ready     = SECS_PROC_READY,
    Executing = SECS_PROC_EXECUTING,
    Paused    = SECS_PROC_PAUSED
};

enum class LicenseEvent : int32_t {
    Valid    = SECS_LIC_EVENT_VALID,
    Grace    = SECS_LIC_EVENT_GRACE,
    Expired  = SECS_LIC_EVENT_EXPIRED,
    Degraded = SECS_LIC_EVENT_DEGRADED
};

struct DriverStates {
    CommState    comm    = CommState::Disabled;
    ControlState control = ControlState::Offline;
    ProcessState process = ProcessState::Init;
};

class SecsError : public std::runtime_error {
public:
    SecsError(ErrorCode code, const std::string& message)
        : std::runtime_error(message), code_(code), detail_(message) {}

    ErrorCode code() const noexcept { return code_; }
    const std::string& detail() const noexcept { return detail_; }

private:
    ErrorCode   code_;
    std::string detail_;
};

namespace detail {

struct SecsFreeDeleter {
    void operator()(void* ptr) const noexcept {
        if (ptr != nullptr) {
            secs_free(ptr);
        }
    }
};

using ScopedPtr = std::unique_ptr<void, SecsFreeDeleter>;

inline std::string TakeCString(char* raw) {
    if (raw == nullptr) {
        return std::string();
    }
    ScopedPtr guard(raw);
    return std::string(raw);
}

inline std::string FetchLastError(uint64_t handle) {
    return TakeCString(secs_last_error(handle));
}

inline void ThrowIfError(int32_t rc, uint64_t handle, const char* op) {
    if (rc == SECS_OK) {
        return;
    }
    std::string detail = FetchLastError(handle);
    std::string msg = std::string(op) + " failed (code=" + std::to_string(rc) + ")";
    if (!detail.empty()) {
        msg += ": " + detail;
    }
    throw SecsError(static_cast<ErrorCode>(rc), msg);
}

inline const char* OptionalCStr(const std::string& s) noexcept {
    return s.empty() ? nullptr : s.c_str();
}

} // namespace detail

/**
 * RAII wrapper over native C `secs_item_t*` (Track 2 zero-JSON SECS-II Item tree).
 *
 * Supports both owning trees (created via factory methods / FromJson / Adopt)
 * and non-owning borrowed views (returned by `at(i)` or inside callbacks).
 */
class SecsItem {
public:
    SecsItem() noexcept = default;

    SecsItem(const SecsItem&) = delete;
    SecsItem& operator=(const SecsItem&) = delete;

    SecsItem(SecsItem&& other) noexcept
        : ptr_(other.ptr_), owned_(other.owned_) {
        other.ptr_ = nullptr;
        other.owned_ = false;
    }

    SecsItem& operator=(SecsItem&& other) noexcept {
        if (this != &other) {
            Reset();
            ptr_ = other.ptr_;
            owned_ = other.owned_;
            other.ptr_ = nullptr;
            other.owned_ = false;
        }
        return *this;
    }

    ~SecsItem() noexcept {
        Reset();
    }

    static SecsItem Adopt(secs_item_t* ptr) noexcept {
        return SecsItem(ptr, ptr != nullptr);
    }

    static SecsItem Borrow(const secs_item_t* ptr) noexcept {
        return SecsItem(const_cast<secs_item_t*>(ptr), false);
    }

    static SecsItem List() {
        secs_item_t* p = secs_item_new_list();
        if (p == nullptr) {
            throw SecsError(ErrorCode::Internal, "secs_item_new_list returned null");
        }
        return Adopt(p);
    }

    static SecsItem Ascii(std::string_view s) {
        secs_item_t* p = secs_item_new_ascii(
            s.empty() ? "" : s.data(),
            static_cast<uint32_t>(s.size()));
        if (p == nullptr) {
            throw SecsError(ErrorCode::Internal, "secs_item_new_ascii returned null");
        }
        return Adopt(p);
    }

    static SecsItem Binary(const uint8_t* data, size_t len) {
        secs_item_t* p = secs_item_new_binary(
            len > 0 ? data : nullptr,
            static_cast<uint32_t>(len));
        if (p == nullptr) {
            throw SecsError(ErrorCode::Internal, "secs_item_new_binary returned null");
        }
        return Adopt(p);
    }

    static SecsItem Binary(const std::vector<uint8_t>& data) {
        return Binary(data.empty() ? nullptr : data.data(), data.size());
    }

    static SecsItem Bool(bool v) {
        secs_item_t* p = secs_item_new_bool(v ? 1 : 0);
        if (p == nullptr) {
            throw SecsError(ErrorCode::Internal, "secs_item_new_bool returned null");
        }
        return Adopt(p);
    }

    static SecsItem I1(int8_t v)  { return NewInt(SECS_FMT_I1, static_cast<int64_t>(v)); }
    static SecsItem I2(int16_t v) { return NewInt(SECS_FMT_I2, static_cast<int64_t>(v)); }
    static SecsItem I4(int32_t v) { return NewInt(SECS_FMT_I4, static_cast<int64_t>(v)); }
    static SecsItem I8(int64_t v) { return NewInt(SECS_FMT_I8, v); }

    static SecsItem U1(uint8_t v)  { return NewUint(SECS_FMT_U1, static_cast<uint64_t>(v)); }
    static SecsItem U2(uint16_t v) { return NewUint(SECS_FMT_U2, static_cast<uint64_t>(v)); }
    static SecsItem U4(uint32_t v) { return NewUint(SECS_FMT_U4, static_cast<uint64_t>(v)); }
    static SecsItem U8(uint64_t v) { return NewUint(SECS_FMT_U8, v); }

    static SecsItem F4(float v)  { return NewFloat(SECS_FMT_F4, static_cast<double>(v)); }
    static SecsItem F8(double v) { return NewFloat(SECS_FMT_F8, v); }

    static SecsItem FromJson(const std::string& typed_json) {
        secs_item_t* out = nullptr;
        int32_t rc = secs_item_from_json(typed_json.c_str(), &out);
        detail::ThrowIfError(rc, 0, "secs_item_from_json");
        return Adopt(out);
    }

    SecsItem& Add(SecsItem&& child) & {
        AppendChild(std::move(child));
        return *this;
    }

    SecsItem&& Add(SecsItem&& child) && {
        AppendChild(std::move(child));
        return std::move(*this);
    }

    explicit operator bool() const noexcept { return ptr_ != nullptr; }
    bool valid() const noexcept { return ptr_ != nullptr; }
    bool owned() const noexcept { return owned_; }
    const secs_item_t* raw() const noexcept { return ptr_; }

    /** Detaches and returns the raw native pointer, transferring ownership to caller. */
    secs_item_t* release() noexcept {
        if (!owned_) {
            return nullptr;
        }
        secs_item_t* p = ptr_;
        ptr_ = nullptr;
        owned_ = false;
        return p;
    }

    Format format() const {
        EnsureValid();
        return static_cast<Format>(secs_item_format(ptr_));
    }

    uint32_t count() const {
        if (ptr_ == nullptr) {
            return 0;
        }
        return secs_item_count(ptr_);
    }

    uint32_t size() const { return count(); }

    /** Zero-cursor indexed read into a SECS-II List (returns non-owning view). */
    SecsItem at(uint32_t idx) const {
        EnsureValid();
        const secs_item_t* child = secs_item_at(ptr_, idx);
        if (child == nullptr) {
            throw SecsError(
                ErrorCode::InvalidArg,
                "secs_item_at: index out of range or item is not a List (idx=" + std::to_string(idx) + ")");
        }
        return Borrow(child);
    }

    int64_t as_i64() const {
        EnsureValid();
        int64_t out = 0;
        int32_t rc = secs_item_as_i64(ptr_, &out);
        detail::ThrowIfError(rc, 0, "secs_item_as_i64");
        return out;
    }

    uint64_t as_u64() const {
        EnsureValid();
        uint64_t out = 0;
        int32_t rc = secs_item_as_u64(ptr_, &out);
        detail::ThrowIfError(rc, 0, "secs_item_as_u64");
        return out;
    }

    double as_f64() const {
        EnsureValid();
        double out = 0.0;
        int32_t rc = secs_item_as_f64(ptr_, &out);
        detail::ThrowIfError(rc, 0, "secs_item_as_f64");
        return out;
    }

    bool as_bool() const {
        EnsureValid();
        int32_t out = 0;
        int32_t rc = secs_item_as_bool(ptr_, &out);
        detail::ThrowIfError(rc, 0, "secs_item_as_bool");
        return out != 0;
    }

    std::string as_string() const {
        EnsureValid();
        const uint8_t* ptr = nullptr;
        uint32_t len = 0;
        int32_t rc = secs_item_as_bytes(ptr_, &ptr, &len);
        detail::ThrowIfError(rc, 0, "secs_item_as_bytes");
        if (ptr == nullptr || len == 0) {
            return std::string();
        }
        return std::string(reinterpret_cast<const char*>(ptr), len);
    }

    std::vector<uint8_t> as_bytes() const {
        EnsureValid();
        const uint8_t* ptr = nullptr;
        uint32_t len = 0;
        int32_t rc = secs_item_as_bytes(ptr_, &ptr, &len);
        detail::ThrowIfError(rc, 0, "secs_item_as_bytes");
        if (ptr == nullptr || len == 0) {
            return std::vector<uint8_t>();
        }
        return std::vector<uint8_t>(ptr, ptr + len);
    }

    std::string to_json() const {
        EnsureValid();
        char* out = nullptr;
        int32_t rc = secs_item_to_json(ptr_, &out);
        detail::ThrowIfError(rc, 0, "secs_item_to_json");
        return detail::TakeCString(out);
    }

    std::string to_sml() const {
        EnsureValid();
        char* out = nullptr;
        int32_t rc = secs_item_to_sml(ptr_, &out);
        detail::ThrowIfError(rc, 0, "secs_item_to_sml");
        return detail::TakeCString(out);
    }

    void Reset() noexcept {
        if (owned_ && ptr_ != nullptr) {
            secs_item_free(ptr_);
        }
        ptr_ = nullptr;
        owned_ = false;
    }

private:
    SecsItem(secs_item_t* ptr, bool owned) noexcept : ptr_(ptr), owned_(owned) {}

    static SecsItem NewInt(secs_format_t fmt, int64_t v) {
        secs_item_t* p = secs_item_new_int(fmt, v);
        if (p == nullptr) {
            throw SecsError(ErrorCode::Internal, "secs_item_new_int returned null");
        }
        return Adopt(p);
    }

    static SecsItem NewUint(secs_format_t fmt, uint64_t v) {
        secs_item_t* p = secs_item_new_uint(fmt, v);
        if (p == nullptr) {
            throw SecsError(ErrorCode::Internal, "secs_item_new_uint returned null");
        }
        return Adopt(p);
    }

    static SecsItem NewFloat(secs_format_t fmt, double v) {
        secs_item_t* p = secs_item_new_float(fmt, v);
        if (p == nullptr) {
            throw SecsError(ErrorCode::Internal, "secs_item_new_float returned null");
        }
        return Adopt(p);
    }

    void EnsureValid() const {
        if (ptr_ == nullptr) {
            throw SecsError(ErrorCode::InvalidArg, "SecsItem is empty/null");
        }
    }

    void AppendChild(SecsItem&& child) {
        if (ptr_ == nullptr || !owned_) {
            throw SecsError(ErrorCode::InvalidArg, "cannot append child to null or non-owning SecsItem");
        }
        if (child.ptr_ == nullptr || !child.owned_) {
            throw SecsError(ErrorCode::InvalidArg, "child SecsItem must be valid and owned");
        }
        int32_t rc = secs_item_list_append(ptr_, child.ptr_);
        detail::ThrowIfError(rc, 0, "secs_item_list_append");
        // Ownership transferred to parent list.
        child.ptr_ = nullptr;
        child.owned_ = false;
    }

    secs_item_t* ptr_   = nullptr;
    bool         owned_ = false;
};

struct InitOptions {
    std::string model_config_path;
    std::string model_config_inline;

    std::string license_credential;
    std::string license_file_path;
    std::string license_data_dir;

    std::string address_override;
    std::string state_db_path;
    std::string recipe_dir;
    std::string sml_log_dir;
    std::string soft_rev;
};

struct Callbacks {
    std::function<void(CommState from, CommState to)>                         on_comm_state_changed;
    std::function<void(ControlState from, ControlState to)>                   on_control_state_changed;
    std::function<void(ProcessState from, ProcessState to)>                   on_process_state_changed;
    std::function<uint8_t(const std::string& rcmd,
                          const std::string& objspec,
                          const std::string& params_json,
                          const SecsItem&    params_item)>                    on_remote_command;
    std::function<uint8_t(uint32_t ecid,
                          const std::string& cur_val_json,
                          const std::string& new_val_json)>                   on_ecid_validate;
    std::function<void(uint32_t ecid, const std::string& new_val_json)>       on_ecid_changed;
    std::function<uint8_t(const std::string& action_type,
                          const std::string& ppid,
                          const uint8_t* body,
                          size_t body_len)>                                   on_recipe_action;
    std::function<uint8_t(uint8_t tid, const std::string& lines_json)>        on_terminal_display;
    std::function<bool(ProcessState process_state)>                           on_online_request_gate;
    std::function<void(LicenseEvent event_code, const std::string& detail)>   on_license_event;
    std::function<void(const std::string& direction,
                       uint8_t stream,
                       uint8_t function,
                       const std::string& sml_text)>                          on_sml_log;
    std::function<uint8_t(const std::string& time_str)>                       on_date_time_set;
    std::function<int32_t(uint8_t stream,
                          uint8_t fn,
                          bool wait_reply,
                          uint32_t sys_bytes,
                          const SecsItem& body,
                          const std::string& body_json,
                          SecsItem& out_reply)>                               on_custom_message;
};

/**
 * RAII C++17 SECS/GEM Equipment Driver wrapper over the stable C ABI v1.
 */
class SecsDriver {
public:
    explicit SecsDriver(const InitOptions& opts) {
        secs_init_options_t raw;
        std::memset(&raw, 0, sizeof(raw));
        raw.abi_version         = SECS_ABI_VERSION;
        raw.struct_size         = static_cast<uint32_t>(sizeof(raw));
        raw.model_config_path   = detail::OptionalCStr(opts.model_config_path);
        raw.model_config_inline = detail::OptionalCStr(opts.model_config_inline);
        raw.license_credential  = detail::OptionalCStr(opts.license_credential);
        raw.license_file_path   = detail::OptionalCStr(opts.license_file_path);
        raw.license_data_dir    = detail::OptionalCStr(opts.license_data_dir);
        raw.address_override    = detail::OptionalCStr(opts.address_override);
        raw.state_db_path       = detail::OptionalCStr(opts.state_db_path);
        raw.recipe_dir          = detail::OptionalCStr(opts.recipe_dir);
        raw.sml_log_dir         = detail::OptionalCStr(opts.sml_log_dir);
        raw.soft_rev            = detail::OptionalCStr(opts.soft_rev);

        uint64_t h = 0;
        int32_t rc = secs_create(&raw, &h);
        detail::ThrowIfError(rc, 0, "secs_create");
        handle_ = h;
        cb_state_ = std::make_unique<CallbackState>();
    }

    SecsDriver(const SecsDriver&) = delete;
    SecsDriver& operator=(const SecsDriver&) = delete;

    SecsDriver(SecsDriver&& other) noexcept
        : handle_(other.handle_), cb_state_(std::move(other.cb_state_)) {
        other.handle_ = 0;
    }

    SecsDriver& operator=(SecsDriver&& other) noexcept {
        if (this != &other) {
            CloseNoThrow();
            handle_ = other.handle_;
            cb_state_ = std::move(other.cb_state_);
            other.handle_ = 0;
        }
        return *this;
    }

    ~SecsDriver() noexcept {
        CloseNoThrow();
    }

    /* ---------------- Static Diagnostics & License Helpers ---------------- */

    static uint32_t AbiVersion() noexcept {
        return secs_abi_version();
    }

    static std::string GetFingerprint() {
        char* out = nullptr;
        int32_t rc = secs_get_fingerprint(&out);
        detail::ThrowIfError(rc, 0, "secs_get_fingerprint");
        return detail::TakeCString(out);
    }

    static std::string ExportOfflineRequest(const std::string& cdkey, uint32_t model_id) {
        char* out = nullptr;
        int32_t rc = secs_license_export_offline_req(
            detail::OptionalCStr(cdkey), model_id, &out);
        detail::ThrowIfError(rc, 0, "secs_license_export_offline_req");
        return detail::TakeCString(out);
    }

    static std::string ImportLicenseFile(const std::string& data_dir, const std::string& lcl2_path) {
        char* out = nullptr;
        int32_t rc = secs_license_import_file(
            detail::OptionalCStr(data_dir), lcl2_path.c_str(), &out);
        detail::ThrowIfError(rc, 0, "secs_license_import_file");
        return detail::TakeCString(out);
    }

    /* ---------------- Lifecycle & Callbacks ---------------- */

    uint64_t handle() const noexcept { return handle_; }
    bool valid() const noexcept { return handle_ != 0; }

    void SetCallbacks(Callbacks cbs) {
        EnsureOpen();
        if (!cb_state_) {
            cb_state_ = std::make_unique<CallbackState>();
        }
        auto next = std::make_shared<Callbacks>(std::move(cbs));
        {
            std::lock_guard<std::mutex> lk(cb_state_->mu);
            cb_state_->cbs = next;
        }

        secs_callbacks_t raw;
        std::memset(&raw, 0, sizeof(raw));
        raw.abi_version = SECS_ABI_VERSION;
        raw.struct_size = static_cast<uint32_t>(sizeof(raw));
        raw.user_data   = cb_state_.get();

        if (next->on_comm_state_changed)    raw.on_comm_state_changed    = &TrampolineCommState;
        if (next->on_control_state_changed) raw.on_control_state_changed = &TrampolineControlState;
        if (next->on_process_state_changed) raw.on_process_state_changed = &TrampolineProcessState;
        if (next->on_remote_command)        raw.on_remote_command        = &TrampolineRemoteCmd;
        if (next->on_ecid_validate)         raw.on_ecid_validate         = &TrampolineEcidValidate;
        if (next->on_ecid_changed)          raw.on_ecid_changed          = &TrampolineEcidChanged;
        if (next->on_recipe_action)         raw.on_recipe_action         = &TrampolineRecipeAction;
        if (next->on_terminal_display)      raw.on_terminal_display      = &TrampolineTerminalDisplay;
        if (next->on_online_request_gate)   raw.on_online_request_gate   = &TrampolineOnlineGate;
        if (next->on_license_event)         raw.on_license_event         = &TrampolineLicenseEvent;
        if (next->on_sml_log)               raw.on_sml_log               = &TrampolineSmlLog;
        if (next->on_date_time_set)         raw.on_date_time_set         = &TrampolineDateTimeSet;
        if (next->on_custom_message)        raw.on_custom_message        = &TrampolineCustomMessage;

        int32_t rc = secs_set_callbacks(handle_, &raw);
        detail::ThrowIfError(rc, handle_, "secs_set_callbacks");
    }

    void ClearCallbacks() {
        EnsureOpen();
        int32_t rc = secs_set_callbacks(handle_, nullptr);
        detail::ThrowIfError(rc, handle_, "secs_set_callbacks");
        if (cb_state_) {
            std::lock_guard<std::mutex> lk(cb_state_->mu);
            cb_state_->cbs.reset();
        }
    }

    void Start() {
        EnsureOpen();
        detail::ThrowIfError(secs_start(handle_), handle_, "secs_start");
    }

    void Stop() {
        EnsureOpen();
        detail::ThrowIfError(secs_stop(handle_), handle_, "secs_stop");
    }

    void Close() {
        if (handle_ == 0) {
            return;
        }
        uint64_t h = handle_;
        handle_ = 0;
        (void)secs_set_callbacks(h, nullptr);
        int32_t rc = secs_destroy(h);
        cb_state_.reset();
        detail::ThrowIfError(rc, 0, "secs_destroy");
    }

    std::string BoundAddr() const {
        EnsureOpen();
        char* out = nullptr;
        detail::ThrowIfError(secs_get_bound_addr(handle_, &out), handle_, "secs_get_bound_addr");
        return detail::TakeCString(out);
    }

    std::string LicenseInfo() const {
        EnsureOpen();
        char* out = nullptr;
        detail::ThrowIfError(secs_get_license_info(handle_, &out), handle_, "secs_get_license_info");
        return detail::TakeCString(out);
    }

    bool IsConnected() const {
        EnsureOpen();
        int32_t connected = 0;
        detail::ThrowIfError(secs_is_connected(handle_, &connected), handle_, "secs_is_connected");
        return connected != 0;
    }

    void SetCommsEnabled(bool enable) {
        EnsureOpen();
        detail::ThrowIfError(
            secs_set_comms_enabled(handle_, enable ? 1 : 0),
            handle_,
            "secs_set_comms_enabled");
    }

    std::string GetMetricsJson() const {
        EnsureOpen();
        char* out = nullptr;
        detail::ThrowIfError(secs_get_metrics_json(handle_, &out), handle_, "secs_get_metrics_json");
        return detail::TakeCString(out);
    }

    std::string GetSpoolStatusJson() const {
        EnsureOpen();
        char* out = nullptr;
        detail::ThrowIfError(secs_get_spool_status(handle_, &out), handle_, "secs_get_spool_status");
        return detail::TakeCString(out);
    }

    void PurgeSpool() {
        EnsureOpen();
        detail::ThrowIfError(secs_purge_spool(handle_), handle_, "secs_purge_spool");
    }

    /* ---------------- Track 1: Scalar & Batch Variables ---------------- */

    void SetVar(uint32_t vid, int64_t val) {
        EnsureOpen();
        detail::ThrowIfError(secs_set_var_i64(handle_, vid, val), handle_, "secs_set_var_i64");
    }

    void SetVar(uint32_t vid, int32_t val) { SetVar(vid, static_cast<int64_t>(val)); }

    void SetVar(uint32_t vid, uint64_t val) {
        EnsureOpen();
        detail::ThrowIfError(secs_set_var_u64(handle_, vid, val), handle_, "secs_set_var_u64");
    }

    void SetVar(uint32_t vid, uint32_t val) { SetVar(vid, static_cast<uint64_t>(val)); }

    void SetVar(uint32_t vid, double val) {
        EnsureOpen();
        detail::ThrowIfError(secs_set_var_f64(handle_, vid, val), handle_, "secs_set_var_f64");
    }

    void SetVar(uint32_t vid, float val) { SetVar(vid, static_cast<double>(val)); }

    void SetVar(uint32_t vid, bool val) {
        EnsureOpen();
        detail::ThrowIfError(secs_set_var_bool(handle_, vid, val ? 1 : 0), handle_, "secs_set_var_bool");
    }

    void SetVar(uint32_t vid, const std::string& val) {
        EnsureOpen();
        detail::ThrowIfError(secs_set_var_str(handle_, vid, val.c_str()), handle_, "secs_set_var_str");
    }

    void SetVar(uint32_t vid, const char* val) {
        EnsureOpen();
        detail::ThrowIfError(secs_set_var_str(handle_, vid, val ? val : ""), handle_, "secs_set_var_str");
    }

    void SetVar(uint32_t vid, const std::vector<uint8_t>& data) {
        SetVarBinary(vid, data.empty() ? nullptr : data.data(), data.size());
    }

    void SetVarBinary(uint32_t vid, const uint8_t* data, size_t len) {
        EnsureOpen();
        detail::ThrowIfError(
            secs_set_var_bin(handle_, vid, len > 0 ? data : nullptr, static_cast<uint32_t>(len)),
            handle_,
            "secs_set_var_bin");
    }

    void SetVar(uint32_t vid, const SecsItem& item) {
        EnsureOpen();
        if (!item.valid()) {
            throw SecsError(ErrorCode::InvalidArg, "SetVar(SecsItem): item must not be null");
        }
        detail::ThrowIfError(secs_set_var_item(handle_, vid, item.raw()), handle_, "secs_set_var_item");
    }

    void SetVarsJson(const std::string& kv_json) {
        EnsureOpen();
        detail::ThrowIfError(secs_set_vars_json(handle_, kv_json.c_str()), handle_, "secs_set_vars_json");
    }

    std::string GetVarJson(uint32_t vid) const {
        EnsureOpen();
        char* out = nullptr;
        detail::ThrowIfError(secs_get_var_json(handle_, vid, &out), handle_, "secs_get_var_json");
        return detail::TakeCString(out);
    }

    /* ---------------- Events, Alarms, States, Terminal ---------------- */

    void TriggerEvent(uint32_t ceid, const std::string& transient_dvs_json = std::string()) {
        EnsureOpen();
        detail::ThrowIfError(
            secs_trigger_event(handle_, ceid, detail::OptionalCStr(transient_dvs_json)),
            handle_,
            "secs_trigger_event");
    }

    void SetAlarm(uint32_t alid, bool active) {
        EnsureOpen();
        detail::ThrowIfError(secs_set_alarm(handle_, alid, active ? 1 : 0), handle_, "secs_set_alarm");
    }

    void SetControlState(ControlState state) {
        EnsureOpen();
        detail::ThrowIfError(
            secs_set_control_state(handle_, static_cast<int32_t>(state)),
            handle_,
            "secs_set_control_state");
    }

    void SetProcessState(ProcessState state) {
        EnsureOpen();
        detail::ThrowIfError(
            secs_set_process_state(handle_, static_cast<int32_t>(state)),
            handle_,
            "secs_set_process_state");
    }

    DriverStates GetStates() const {
        EnsureOpen();
        int32_t comm = 0;
        int32_t ctrl = 0;
        int32_t proc = 0;
        detail::ThrowIfError(secs_get_states(handle_, &comm, &ctrl, &proc), handle_, "secs_get_states");
        DriverStates s;
        s.comm    = static_cast<CommState>(comm);
        s.control = static_cast<ControlState>(ctrl);
        s.process = static_cast<ProcessState>(proc);
        return s;
    }

    uint8_t SendTerminal(uint8_t tid, const std::string& text) {
        EnsureOpen();
        uint8_t ack = 0;
        detail::ThrowIfError(
            secs_send_terminal(handle_, tid, text.c_str(), &ack),
            handle_,
            "secs_send_terminal");
        return ack;
    }

    /* ---------------- Recipes ---------------- */

    void RecipePut(const std::string& ppid, const uint8_t* body, size_t len) {
        EnsureOpen();
        detail::ThrowIfError(
            secs_recipe_put(handle_, ppid.c_str(), len > 0 ? body : nullptr, static_cast<uint32_t>(len)),
            handle_,
            "secs_recipe_put");
    }

    void RecipePut(const std::string& ppid, const std::vector<uint8_t>& body) {
        RecipePut(ppid, body.empty() ? nullptr : body.data(), body.size());
    }

    void RecipePut(const std::string& ppid, std::string_view body) {
        RecipePut(ppid, reinterpret_cast<const uint8_t*>(body.data()), body.size());
    }

    std::vector<uint8_t> RecipeGet(const std::string& ppid) const {
        EnsureOpen();
        uint8_t* out_body = nullptr;
        uint32_t out_len  = 0;
        detail::ThrowIfError(
            secs_recipe_get(handle_, ppid.c_str(), &out_body, &out_len),
            handle_,
            "secs_recipe_get");
        detail::ScopedPtr guard(out_body);
        if (out_body == nullptr || out_len == 0) {
            return std::vector<uint8_t>();
        }
        return std::vector<uint8_t>(out_body, out_body + out_len);
    }

    void RecipeDelete(const std::string& ppid) {
        EnsureOpen();
        detail::ThrowIfError(secs_recipe_delete(handle_, ppid.c_str()), handle_, "secs_recipe_delete");
    }

    std::string RecipeListJson() const {
        EnsureOpen();
        char* out = nullptr;
        detail::ThrowIfError(secs_recipe_list_json(handle_, &out), handle_, "secs_recipe_list_json");
        return detail::TakeCString(out);
    }

    /* ---------------- Equipment-Initiated S2/S7 Active Requests ---------------- */

    std::string RequestDateTime() {
        EnsureOpen();
        char* out = nullptr;
        detail::ThrowIfError(secs_request_date_time(handle_, &out), handle_, "secs_request_date_time");
        return detail::TakeCString(out);
    }

    void SendLoopback(const uint8_t* payload, size_t len) {
        EnsureOpen();
        detail::ThrowIfError(
            secs_send_loopback(handle_, len > 0 ? payload : nullptr, static_cast<uint32_t>(len)),
            handle_,
            "secs_send_loopback");
    }

    void SendLoopback(const std::vector<uint8_t>& payload) {
        SendLoopback(payload.empty() ? nullptr : payload.data(), payload.size());
    }

    uint8_t RecipeInquireLoad(const std::string& ppid, uint32_t length) {
        EnsureOpen();
        uint8_t ppgnt = 0;
        detail::ThrowIfError(
            secs_recipe_inquire_load(handle_, ppid.c_str(), length, &ppgnt),
            handle_,
            "secs_recipe_inquire_load");
        return ppgnt;
    }

    uint8_t RecipeUpload(const std::string& ppid, const uint8_t* body, size_t len) {
        EnsureOpen();
        uint8_t ackc7 = 0;
        detail::ThrowIfError(
            secs_recipe_upload(handle_, ppid.c_str(), len > 0 ? body : nullptr, static_cast<uint32_t>(len), &ackc7),
            handle_,
            "secs_recipe_upload");
        return ackc7;
    }

    uint8_t RecipeUpload(const std::string& ppid, const std::vector<uint8_t>& body) {
        return RecipeUpload(ppid, body.empty() ? nullptr : body.data(), body.size());
    }

    uint8_t RecipeUpload(const std::string& ppid, std::string_view body) {
        return RecipeUpload(ppid, reinterpret_cast<const uint8_t*>(body.data()), body.size());
    }

    std::vector<uint8_t> RecipeDownload(const std::string& ppid) {
        EnsureOpen();
        uint8_t* out_body = nullptr;
        uint32_t out_len  = 0;
        detail::ThrowIfError(
            secs_recipe_download(handle_, ppid.c_str(), &out_body, &out_len),
            handle_,
            "secs_recipe_download");
        detail::ScopedPtr guard(out_body);
        if (out_body == nullptr || out_len == 0) {
            return std::vector<uint8_t>();
        }
        return std::vector<uint8_t>(out_body, out_body + out_len);
    }

    void RecipeVerifySend(const std::string& ppid, const std::string& errors_json = std::string()) {
        EnsureOpen();
        detail::ThrowIfError(
            secs_recipe_verify_send(handle_, ppid.c_str(), detail::OptionalCStr(errors_json)),
            handle_,
            "secs_recipe_verify_send");
    }

    /* ---------------- Custom SECS-II (Track 2 & Track 3) ---------------- */

    void RegisterCustomHandler(uint8_t stream, uint8_t fn, bool enable = true) {
        EnsureOpen();
        detail::ThrowIfError(
            secs_register_custom_handler(handle_, stream, fn, enable ? 1 : 0),
            handle_,
            "secs_register_custom_handler");
    }

    SecsItem SendCustomItem(uint8_t stream, uint8_t fn, bool wait_reply, const SecsItem* req_body) {
        EnsureOpen();
        secs_item_t* reply = nullptr;
        int32_t rc = secs_send_custom_item(
            handle_,
            stream,
            fn,
            wait_reply ? 1 : 0,
            req_body ? req_body->raw() : nullptr,
            wait_reply ? &reply : nullptr);
        detail::ThrowIfError(rc, handle_, "secs_send_custom_item");
        return SecsItem::Adopt(reply);
    }

    std::string SendCustomJson(uint8_t stream, uint8_t fn, bool wait_reply, const std::string& req_typed_json) {
        EnsureOpen();
        char* reply = nullptr;
        int32_t rc = secs_send_custom_json(
            handle_,
            stream,
            fn,
            wait_reply ? 1 : 0,
            detail::OptionalCStr(req_typed_json),
            wait_reply ? &reply : nullptr);
        detail::ThrowIfError(rc, handle_, "secs_send_custom_json");
        return detail::TakeCString(reply);
    }

private:
    struct CallbackState {
        std::mutex                 mu;
        std::shared_ptr<Callbacks> cbs;

        std::shared_ptr<Callbacks> Snapshot() {
            std::lock_guard<std::mutex> lk(mu);
            return cbs;
        }
    };

    void EnsureOpen() const {
        if (handle_ == 0) {
            throw SecsError(ErrorCode::InvalidHandle, "SecsDriver handle is closed");
        }
    }

    void CloseNoThrow() noexcept {
        if (handle_ != 0) {
            uint64_t h = handle_;
            handle_ = 0;
            (void)secs_set_callbacks(h, nullptr);
            (void)secs_destroy(h);
        }
        cb_state_.reset();
    }

    static std::string SafeStr(const char* s) {
        return s ? std::string(s) : std::string();
    }

    static void TrampolineCommState(void* ud, int32_t from_s, int32_t to_s) noexcept {
        try {
            auto* st = static_cast<CallbackState*>(ud);
            if (!st) return;
            auto cbs = st->Snapshot();
            if (cbs && cbs->on_comm_state_changed) {
                cbs->on_comm_state_changed(static_cast<CommState>(from_s), static_cast<CommState>(to_s));
            }
        } catch (...) {
        }
    }

    static void TrampolineControlState(void* ud, int32_t from_s, int32_t to_s) noexcept {
        try {
            auto* st = static_cast<CallbackState*>(ud);
            if (!st) return;
            auto cbs = st->Snapshot();
            if (cbs && cbs->on_control_state_changed) {
                cbs->on_control_state_changed(static_cast<ControlState>(from_s), static_cast<ControlState>(to_s));
            }
        } catch (...) {
        }
    }

    static void TrampolineProcessState(void* ud, int32_t from_s, int32_t to_s) noexcept {
        try {
            auto* st = static_cast<CallbackState*>(ud);
            if (!st) return;
            auto cbs = st->Snapshot();
            if (cbs && cbs->on_process_state_changed) {
                cbs->on_process_state_changed(static_cast<ProcessState>(from_s), static_cast<ProcessState>(to_s));
            }
        } catch (...) {
        }
    }

    static uint8_t TrampolineRemoteCmd(void* ud, const char* rcmd, const char* objspec,
                                       const char* params_json, const secs_item_t* params_item) noexcept {
        try {
            auto* st = static_cast<CallbackState*>(ud);
            if (!st) return 2;
            auto cbs = st->Snapshot();
            if (cbs && cbs->on_remote_command) {
                SecsItem view = SecsItem::Borrow(params_item);
                return cbs->on_remote_command(SafeStr(rcmd), SafeStr(objspec), SafeStr(params_json), view);
            }
        } catch (...) {
            return 2; /* HCACK=2 cannot perform now */
        }
        return 0;
    }

    static uint8_t TrampolineEcidValidate(void* ud, uint32_t ecid,
                                          const char* cur_json, const char* new_json) noexcept {
        try {
            auto* st = static_cast<CallbackState*>(ud);
            if (!st) return 2;
            auto cbs = st->Snapshot();
            if (cbs && cbs->on_ecid_validate) {
                return cbs->on_ecid_validate(ecid, SafeStr(cur_json), SafeStr(new_json));
            }
        } catch (...) {
            return 2; /* EAC=2 busy */
        }
        return 0;
    }

    static void TrampolineEcidChanged(void* ud, uint32_t ecid, const char* new_json) noexcept {
        try {
            auto* st = static_cast<CallbackState*>(ud);
            if (!st) return;
            auto cbs = st->Snapshot();
            if (cbs && cbs->on_ecid_changed) {
                cbs->on_ecid_changed(ecid, SafeStr(new_json));
            }
        } catch (...) {
        }
    }

    static uint8_t TrampolineRecipeAction(void* ud, const char* action_type, const char* ppid,
                                          const uint8_t* body, uint32_t body_len) noexcept {
        try {
            auto* st = static_cast<CallbackState*>(ud);
            if (!st) return 1;
            auto cbs = st->Snapshot();
            if (cbs && cbs->on_recipe_action) {
                return cbs->on_recipe_action(SafeStr(action_type), SafeStr(ppid), body, static_cast<size_t>(body_len));
            }
        } catch (...) {
            return 1;
        }
        return 0;
    }

    static uint8_t TrampolineTerminalDisplay(void* ud, uint8_t tid, const char* lines_json) noexcept {
        try {
            auto* st = static_cast<CallbackState*>(ud);
            if (!st) return 1;
            auto cbs = st->Snapshot();
            if (cbs && cbs->on_terminal_display) {
                return cbs->on_terminal_display(tid, SafeStr(lines_json));
            }
        } catch (...) {
            return 1;
        }
        return 0;
    }

    static int32_t TrampolineOnlineGate(void* ud, int32_t proc_state) noexcept {
        try {
            auto* st = static_cast<CallbackState*>(ud);
            if (!st) return 0;
            auto cbs = st->Snapshot();
            if (cbs && cbs->on_online_request_gate) {
                return cbs->on_online_request_gate(static_cast<ProcessState>(proc_state)) ? 1 : 0;
            }
        } catch (...) {
            return 0;
        }
        return 1;
    }

    static void TrampolineLicenseEvent(void* ud, int32_t event_code, const char* detail_json) noexcept {
        try {
            auto* st = static_cast<CallbackState*>(ud);
            if (!st) return;
            auto cbs = st->Snapshot();
            if (cbs && cbs->on_license_event) {
                cbs->on_license_event(static_cast<LicenseEvent>(event_code), SafeStr(detail_json));
            }
        } catch (...) {
        }
    }

    static void TrampolineSmlLog(void* ud, const char* dir, uint8_t stream,
                                 uint8_t fn, const char* sml_text) noexcept {
        try {
            auto* st = static_cast<CallbackState*>(ud);
            if (!st) return;
            auto cbs = st->Snapshot();
            if (cbs && cbs->on_sml_log) {
                cbs->on_sml_log(SafeStr(dir), stream, fn, SafeStr(sml_text));
            }
        } catch (...) {
        }
    }

    static uint8_t TrampolineDateTimeSet(void* ud, const char* time_str) noexcept {
        try {
            auto* st = static_cast<CallbackState*>(ud);
            if (!st) return 1;
            auto cbs = st->Snapshot();
            if (cbs && cbs->on_date_time_set) {
                return cbs->on_date_time_set(SafeStr(time_str));
            }
        } catch (...) {
            return 1;
        }
        return 0;
    }

    static int32_t TrampolineCustomMessage(void* ud, uint8_t stream, uint8_t fn,
                                           int32_t wait_reply, uint32_t system_bytes,
                                           const secs_item_t* body_item, const char* body_typed_json,
                                           secs_item_t** out_reply_item) noexcept {
        if (out_reply_item != nullptr) {
            *out_reply_item = nullptr;
        }
        try {
            auto* st = static_cast<CallbackState*>(ud);
            if (!st) return 1;
            auto cbs = st->Snapshot();
            if (cbs && cbs->on_custom_message) {
                SecsItem body = SecsItem::Borrow(body_item);
                SecsItem out_reply;
                int32_t rc = cbs->on_custom_message(
                    stream, fn, wait_reply != 0, system_bytes, body, SafeStr(body_typed_json), out_reply);
                if (rc == 0 && out_reply_item != nullptr && out_reply.valid() && out_reply.owned()) {
                    *out_reply_item = out_reply.release();
                }
                return rc;
            }
        } catch (...) {
            return -1;
        }
        return 1;
    }

    uint64_t                       handle_ = 0;
    std::unique_ptr<CallbackState> cb_state_;
};

} // namespace secs
} // namespace gongmai

#endif /* GONGMAI_SECS_DRIVER_HPP */
