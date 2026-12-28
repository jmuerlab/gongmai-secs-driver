package com.jmuer.gongmai.secs;

import com.sun.jna.Pointer;
import com.sun.jna.ptr.ByteByReference;
import com.sun.jna.ptr.IntByReference;
import com.sun.jna.ptr.LongByReference;
import com.sun.jna.ptr.PointerByReference;

import java.util.concurrent.atomic.AtomicLong;

/**
 * Commercial SEMI E5 / E30 / E37 (SECS/GEM) Equipment Driver for Java (JNA over C ABI v1).
 *
 * <p>Thread-safe for concurrent variable updates, events, alarms, and active host requests.
 * Always close instances via {@code try-with-resources} or {@link #close()}.
 */
public final class SecsDriver implements AutoCloseable {
    private final SecsLibrary lib;
    private final AtomicLong handle;
    // Strong reference preventing JVM GC from collecting native callback trampolines.
    private volatile SecsLibrary.NativeCallbacks pinnedCallbacks;

    public SecsDriver(SecsInitOptions options) {
        this(options, null);
    }

    public SecsDriver(SecsInitOptions options, String explicitLibraryPath) {
        if (options == null) {
            throw new SecsException(SecsErrorCode.INVALID_ARG.getCode(), "options must not be null");
        }
        this.lib = (explicitLibraryPath != null && !explicitLibraryPath.trim().isEmpty())
                ? SecsLibrary.Loader.load(explicitLibraryPath)
                : SecsLibrary.Loader.get();
        LongByReference outHandle = new LongByReference();
        int rc = lib.secs_create(options.toNative(), outHandle);
        if (rc != 0) {
            throw buildException(lib, 0L, rc, "secs_create");
        }
        this.handle = new AtomicLong(outHandle.getValue());
    }

    // ---------------- Static Diagnostics & Offline Licensing ----------------

    public static int getAbiVersion() {
        return SecsLibrary.Loader.get().secs_abi_version();
    }

    public static String getFingerprint() {
        SecsLibrary lib = SecsLibrary.Loader.get();
        PointerByReference out = new PointerByReference();
        int rc = lib.secs_get_fingerprint(out);
        if (rc != 0) {
            throw buildException(lib, 0L, rc, "secs_get_fingerprint");
        }
        return takeCString(lib, out.getValue());
    }

    public static String exportOfflineLicenseRequest(String cdkeyOrNull, int modelId) {
        SecsLibrary lib = SecsLibrary.Loader.get();
        PointerByReference out = new PointerByReference();
        int rc = lib.secs_license_export_offline_req(cdkeyOrNull, modelId, out);
        if (rc != 0) {
            throw buildException(lib, 0L, rc, "secs_license_export_offline_req");
        }
        return takeCString(lib, out.getValue());
    }

    public static String importOfflineLicenseFile(String dataDir, String lcl2Path) {
        SecsLibrary lib = SecsLibrary.Loader.get();
        PointerByReference out = new PointerByReference();
        int rc = lib.secs_license_import_file(dataDir, lcl2Path, out);
        if (rc != 0) {
            throw buildException(lib, 0L, rc, "secs_license_import_file");
        }
        return takeCString(lib, out.getValue());
    }

    // ---------------- Lifecycle, Callbacks & Metrics ----------------

    public void setCallbacks(SecsCallbacks callbacks) {
        long h = ensureOpen();
        if (callbacks == null) {
            check(h, lib.secs_set_callbacks(h, null), "secs_set_callbacks");
            this.pinnedCallbacks = null;
            return;
        }

        SecsLibrary.NativeCallbacks nativeCbs = new SecsLibrary.NativeCallbacks();
        if (callbacks.onCommStateChanged != null) {
            final SecsCallbacks.CommStateHandler fn = callbacks.onCommStateChanged;
            nativeCbs.on_comm_state_changed = new SecsLibrary.StateChangeCb() {
                @Override
                public void invoke(Pointer ud, int from, int to) {
                    try {
                        fn.onChanged(SecsCommState.fromValue(from), SecsCommState.fromValue(to));
                    } catch (Throwable ignored) {
                    }
                }
            };
        }
        if (callbacks.onControlStateChanged != null) {
            final SecsCallbacks.ControlStateHandler fn = callbacks.onControlStateChanged;
            nativeCbs.on_control_state_changed = new SecsLibrary.StateChangeCb() {
                @Override
                public void invoke(Pointer ud, int from, int to) {
                    try {
                        fn.onChanged(SecsControlState.fromValue(from), SecsControlState.fromValue(to));
                    } catch (Throwable ignored) {
                    }
                }
            };
        }
        if (callbacks.onProcessStateChanged != null) {
            final SecsCallbacks.ProcessStateHandler fn = callbacks.onProcessStateChanged;
            nativeCbs.on_process_state_changed = new SecsLibrary.StateChangeCb() {
                @Override
                public void invoke(Pointer ud, int from, int to) {
                    try {
                        fn.onChanged(SecsProcessState.fromValue(from), SecsProcessState.fromValue(to));
                    } catch (Throwable ignored) {
                    }
                }
            };
        }
        if (callbacks.onRemoteCommand != null) {
            final SecsCallbacks.RemoteCommandHandler fn = callbacks.onRemoteCommand;
            nativeCbs.on_remote_command = new SecsLibrary.RemoteCmdCb() {
                @Override
                public byte invoke(Pointer ud, String rcmd, String objspec, String paramsJson, Pointer paramsItem) {
                    try {
                        SecsItem borrowed = paramsItem != null ? SecsItem.borrow(lib, paramsItem) : null;
                        return (byte) (fn.onRemoteCommand(
                                rcmd != null ? rcmd : "",
                                objspec != null ? objspec : "",
                                paramsJson != null ? paramsJson : "",
                                borrowed) & 0xFF);
                    } catch (Throwable t) {
                        return 2; // HCACK Cannot perform now
                    }
                }
            };
        }
        if (callbacks.onEcidValidate != null) {
            final SecsCallbacks.EcidValidateHandler fn = callbacks.onEcidValidate;
            nativeCbs.on_ecid_validate = new SecsLibrary.EcidValidateCb() {
                @Override
                public byte invoke(Pointer ud, int ecid, String curValJson, String newValJson) {
                    try {
                        return (byte) (fn.onValidate(
                                ecid & 0xFFFFFFFFL,
                                curValJson != null ? curValJson : "",
                                newValJson != null ? newValJson : "") & 0xFF);
                    } catch (Throwable t) {
                        return 1;
                    }
                }
            };
        }
        if (callbacks.onEcidChanged != null) {
            final SecsCallbacks.EcidChangedHandler fn = callbacks.onEcidChanged;
            nativeCbs.on_ecid_changed = new SecsLibrary.EcidChangedCb() {
                @Override
                public void invoke(Pointer ud, int ecid, String newValJson) {
                    try {
                        fn.onChanged(ecid & 0xFFFFFFFFL, newValJson != null ? newValJson : "");
                    } catch (Throwable ignored) {
                    }
                }
            };
        }
        if (callbacks.onRecipeAction != null) {
            final SecsCallbacks.RecipeActionHandler fn = callbacks.onRecipeAction;
            nativeCbs.on_recipe_action = new SecsLibrary.RecipeActionCb() {
                @Override
                public byte invoke(Pointer ud, String actionType, String ppid, Pointer body, int bodyLen) {
                    try {
                        byte[] data = (body != null && bodyLen > 0) ? body.getByteArray(0, bodyLen) : new byte[0];
                        return (byte) (fn.onRecipeAction(
                                actionType != null ? actionType : "",
                                ppid != null ? ppid : "",
                                data) & 0xFF);
                    } catch (Throwable t) {
                        return 1;
                    }
                }
            };
        }
        if (callbacks.onTerminalDisplay != null) {
            final SecsCallbacks.TerminalDisplayHandler fn = callbacks.onTerminalDisplay;
            nativeCbs.on_terminal_display = new SecsLibrary.TerminalDisplayCb() {
                @Override
                public byte invoke(Pointer ud, byte tid, String linesJson) {
                    try {
                        return (byte) (fn.onTerminalDisplay(
                                tid & 0xFF,
                                linesJson != null ? linesJson : "") & 0xFF);
                    } catch (Throwable t) {
                        return 1;
                    }
                }
            };
        }
        if (callbacks.onOnlineRequestGate != null) {
            final SecsCallbacks.OnlineRequestGateHandler fn = callbacks.onOnlineRequestGate;
            nativeCbs.on_online_request_gate = new SecsLibrary.OnlineGateCb() {
                @Override
                public int invoke(Pointer ud, int processState) {
                    try {
                        return fn.allowOnline(SecsProcessState.fromValue(processState)) ? 1 : 0;
                    } catch (Throwable t) {
                        return 0;
                    }
                }
            };
        }
        if (callbacks.onLicenseEvent != null) {
            final SecsCallbacks.LicenseEventHandler fn = callbacks.onLicenseEvent;
            nativeCbs.on_license_event = new SecsLibrary.LicenseEventCb() {
                @Override
                public void invoke(Pointer ud, int eventCode, String detailJson) {
                    try {
                        fn.onLicenseEvent(SecsLicenseEvent.fromValue(eventCode), detailJson != null ? detailJson : "");
                    } catch (Throwable ignored) {
                    }
                }
            };
        }
        if (callbacks.onSmlLog != null) {
            final SecsCallbacks.SmlLogHandler fn = callbacks.onSmlLog;
            nativeCbs.on_sml_log = new SecsLibrary.SmlLogCb() {
                @Override
                public void invoke(Pointer ud, String direction, byte stream, byte function, String smlText) {
                    try {
                        fn.onSmlLog(
                                direction != null ? direction : "",
                                stream & 0xFF,
                                function & 0xFF,
                                smlText != null ? smlText : "");
                    } catch (Throwable ignored) {
                    }
                }
            };
        }
        if (callbacks.onDateTimeSet != null) {
            final SecsCallbacks.DateTimeSetHandler fn = callbacks.onDateTimeSet;
            nativeCbs.on_date_time_set = new SecsLibrary.DateTimeSetCb() {
                @Override
                public byte invoke(Pointer ud, String timeStr) {
                    try {
                        return (byte) (fn.onDateTimeSet(timeStr != null ? timeStr : "") & 0xFF);
                    } catch (Throwable t) {
                        return 1;
                    }
                }
            };
        }
        if (callbacks.onCustomMessage != null) {
            final SecsCallbacks.CustomMessageHandler fn = callbacks.onCustomMessage;
            nativeCbs.on_custom_message = new SecsLibrary.CustomMsgCb() {
                @Override
                public int invoke(Pointer ud, byte stream, byte function, int waitReply, int systemBytes,
                                  Pointer bodyItem, String bodyTypedJson, PointerByReference outReplyItem) {
                    if (outReplyItem != null) {
                        outReplyItem.setValue(null);
                    }
                    try {
                        SecsItem borrowed = bodyItem != null ? SecsItem.borrow(lib, bodyItem) : null;
                        SecsCallbacks.CustomReply reply = fn.onCustomMessage(
                                stream & 0xFF,
                                function & 0xFF,
                                waitReply != 0,
                                systemBytes & 0xFFFFFFFFL,
                                borrowed,
                                bodyTypedJson != null ? bodyTypedJson : "");
                        if (reply == null) {
                            return 1;
                        }
                        if (reply.getStatusCode() == 0 && outReplyItem != null && reply.getReplyItem() != null) {
                            Pointer released = reply.getReplyItem().release();
                            if (released != null) {
                                outReplyItem.setValue(released);
                            }
                        }
                        return reply.getStatusCode();
                    } catch (Throwable t) {
                        return -1;
                    }
                }
            };
        }

        // Pin BEFORE handing function pointers to native runtime.
        SecsLibrary.NativeCallbacks prev = this.pinnedCallbacks;
        this.pinnedCallbacks = nativeCbs;
        try {
            check(h, lib.secs_set_callbacks(h, nativeCbs), "secs_set_callbacks");
        } catch (RuntimeException ex) {
            this.pinnedCallbacks = prev;
            throw ex;
        }
    }

    public void start() {
        long h = ensureOpen();
        check(h, lib.secs_start(h), "secs_start");
    }

    public void stop() {
        long h = ensureOpen();
        check(h, lib.secs_stop(h), "secs_stop");
    }

    public String getBoundAddr() {
        long h = ensureOpen();
        PointerByReference out = new PointerByReference();
        check(h, lib.secs_get_bound_addr(h, out), "secs_get_bound_addr");
        return takeCString(lib, out.getValue());
    }

    public boolean isConnected() {
        long h = ensureOpen();
        IntByReference out = new IntByReference();
        check(h, lib.secs_is_connected(h, out), "secs_is_connected");
        return out.getValue() != 0;
    }

    public void setCommsEnabled(boolean enable) {
        long h = ensureOpen();
        check(h, lib.secs_set_comms_enabled(h, enable ? 1 : 0), "secs_set_comms_enabled");
    }

    public String getLicenseInfoJson() {
        long h = ensureOpen();
        PointerByReference out = new PointerByReference();
        check(h, lib.secs_get_license_info(h, out), "secs_get_license_info");
        return takeCString(lib, out.getValue());
    }

    public String getMetricsJson() {
        long h = ensureOpen();
        PointerByReference out = new PointerByReference();
        check(h, lib.secs_get_metrics_json(h, out), "secs_get_metrics_json");
        return takeCString(lib, out.getValue());
    }

    // ---------------- Track 1, 2 & 3 Variables ----------------

    public void setVarI64(long vid, long value) {
        long h = ensureOpen();
        check(h, lib.secs_set_var_i64(h, (int) vid, value), "secs_set_var_i64");
    }

    public void setVarU64(long vid, long value) {
        long h = ensureOpen();
        check(h, lib.secs_set_var_u64(h, (int) vid, value), "secs_set_var_u64");
    }

    public void setVarF64(long vid, double value) {
        long h = ensureOpen();
        check(h, lib.secs_set_var_f64(h, (int) vid, value), "secs_set_var_f64");
    }

    public void setVarBool(long vid, boolean value) {
        long h = ensureOpen();
        check(h, lib.secs_set_var_bool(h, (int) vid, value ? 1 : 0), "secs_set_var_bool");
    }

    public void setVarString(long vid, String value) {
        long h = ensureOpen();
        check(h, lib.secs_set_var_str(h, (int) vid, value != null ? value : ""), "secs_set_var_str");
    }

    public void setVarBinary(long vid, byte[] data) {
        long h = ensureOpen();
        byte[] raw = data != null ? data : new byte[0];
        check(h, lib.secs_set_var_bin(h, (int) vid, raw.length > 0 ? raw : null, raw.length), "secs_set_var_bin");
    }

    public void setVar(long vid, double value) {
        setVarF64(vid, value);
    }

    public void setVar(long vid, long value) {
        if (value < 0) {
            setVarI64(vid, value);
        } else {
            setVarU64(vid, value);
        }
    }

    public void setVar(long vid, boolean value) {
        setVarBool(vid, value);
    }

    public void setVar(long vid, String value) {
        setVarString(vid, value);
    }

    public void setVar(long vid, byte[] value) {
        setVarBinary(vid, value);
    }

    public void setVar(long vid, SecsItem item) {
        long h = ensureOpen();
        if (item == null || !item.isValid()) {
            throw new SecsException(SecsErrorCode.INVALID_ARG.getCode(), "item must be non-null and valid");
        }
        check(h, lib.secs_set_var_item(h, (int) vid, item.rawPtr()), "secs_set_var_item");
    }

    public void setVarsJson(String kvJson) {
        long h = ensureOpen();
        check(h, lib.secs_set_vars_json(h, kvJson), "secs_set_vars_json");
    }

    public String getVarJson(long vid) {
        long h = ensureOpen();
        PointerByReference out = new PointerByReference();
        check(h, lib.secs_get_var_json(h, (int) vid, out), "secs_get_var_json");
        return takeCString(lib, out.getValue());
    }

    // ---------------- Events, Alarms, States, Terminal & Spool ----------------

    public void triggerEvent(long ceid) {
        triggerEvent(ceid, null);
    }

    public void triggerEvent(long ceid, String transientDvsJson) {
        long h = ensureOpen();
        check(h, lib.secs_trigger_event(h, (int) ceid, transientDvsJson), "secs_trigger_event");
    }

    public void setAlarm(long alid, boolean active) {
        long h = ensureOpen();
        check(h, lib.secs_set_alarm(h, (int) alid, active ? 1 : 0), "secs_set_alarm");
    }

    public void setControlState(SecsControlState state) {
        long h = ensureOpen();
        check(h, lib.secs_set_control_state(h, state.getValue()), "secs_set_control_state");
    }

    public void setProcessState(SecsProcessState state) {
        long h = ensureOpen();
        check(h, lib.secs_set_process_state(h, state.getValue()), "secs_set_process_state");
    }

    public SecsStates getStates() {
        long h = ensureOpen();
        IntByReference comm = new IntByReference();
        IntByReference ctrl = new IntByReference();
        IntByReference proc = new IntByReference();
        check(h, lib.secs_get_states(h, comm, ctrl, proc), "secs_get_states");
        return new SecsStates(
                SecsCommState.fromValue(comm.getValue()),
                SecsControlState.fromValue(ctrl.getValue()),
                SecsProcessState.fromValue(proc.getValue()));
    }

    public int sendTerminal(int tid, String text) {
        long h = ensureOpen();
        ByteByReference ack = new ByteByReference();
        check(h, lib.secs_send_terminal(h, (byte) (tid & 0xFF), text != null ? text : "", ack), "secs_send_terminal");
        return ack.getValue() & 0xFF;
    }

    public String getSpoolStatusJson() {
        long h = ensureOpen();
        PointerByReference out = new PointerByReference();
        check(h, lib.secs_get_spool_status(h, out), "secs_get_spool_status");
        return takeCString(lib, out.getValue());
    }

    public void purgeSpool() {
        long h = ensureOpen();
        check(h, lib.secs_purge_spool(h), "secs_purge_spool");
    }

    // ---------------- Local Recipes ----------------

    public void recipePut(String ppid, byte[] body) {
        long h = ensureOpen();
        byte[] raw = body != null ? body : new byte[0];
        check(h, lib.secs_recipe_put(h, ppid, raw.length > 0 ? raw : null, raw.length), "secs_recipe_put");
    }

    public byte[] recipeGet(String ppid) {
        long h = ensureOpen();
        PointerByReference outPtr = new PointerByReference();
        IntByReference outLen = new IntByReference();
        check(h, lib.secs_recipe_get(h, ppid, outPtr, outLen), "secs_recipe_get");
        return takeByteArray(lib, outPtr.getValue(), outLen.getValue());
    }

    public void recipeDelete(String ppid) {
        long h = ensureOpen();
        check(h, lib.secs_recipe_delete(h, ppid), "secs_recipe_delete");
    }

    public String recipeListJson() {
        long h = ensureOpen();
        PointerByReference out = new PointerByReference();
        check(h, lib.secs_recipe_list_json(h, out), "secs_recipe_list_json");
        return takeCString(lib, out.getValue());
    }

    // ---------------- Equipment-Initiated S2 / S7 Active Requests ----------------

    public String requestDateTime() {
        long h = ensureOpen();
        PointerByReference out = new PointerByReference();
        check(h, lib.secs_request_date_time(h, out), "secs_request_date_time");
        return takeCString(lib, out.getValue());
    }

    public void sendLoopback(byte[] payload) {
        long h = ensureOpen();
        byte[] raw = payload != null ? payload : new byte[0];
        check(h, lib.secs_send_loopback(h, raw.length > 0 ? raw : null, raw.length), "secs_send_loopback");
    }

    public int recipeInquireLoad(String ppid, int length) {
        long h = ensureOpen();
        ByteByReference ppgnt = new ByteByReference();
        check(h, lib.secs_recipe_inquire_load(h, ppid, length, ppgnt), "secs_recipe_inquire_load");
        return ppgnt.getValue() & 0xFF;
    }

    public int recipeUpload(String ppid, byte[] body) {
        long h = ensureOpen();
        byte[] raw = body != null ? body : new byte[0];
        ByteByReference ack = new ByteByReference();
        check(h, lib.secs_recipe_upload(h, ppid, raw.length > 0 ? raw : null, raw.length, ack), "secs_recipe_upload");
        return ack.getValue() & 0xFF;
    }

    public byte[] recipeDownload(String ppid) {
        long h = ensureOpen();
        PointerByReference outPtr = new PointerByReference();
        IntByReference outLen = new IntByReference();
        check(h, lib.secs_recipe_download(h, ppid, outPtr, outLen), "secs_recipe_download");
        return takeByteArray(lib, outPtr.getValue(), outLen.getValue());
    }

    public void recipeVerifySend(String ppid, String errorsJson) {
        long h = ensureOpen();
        check(h, lib.secs_recipe_verify_send(h, ppid, errorsJson), "secs_recipe_verify_send");
    }

    // ---------------- Bidirectional Custom SECS-II (feat_custom_msg) ----------------

    public void registerCustomHandler(int stream, int function, boolean enable) {
        long h = ensureOpen();
        check(h, lib.secs_register_custom_handler(
                h, (byte) (stream & 0xFF), (byte) (function & 0xFF), enable ? 1 : 0),
                "secs_register_custom_handler");
    }

    public SecsItem sendCustomItem(int stream, int function, boolean waitReply, SecsItem reqBody) {
        long h = ensureOpen();
        PointerByReference out = waitReply ? new PointerByReference() : null;
        Pointer reqPtr = (reqBody != null && reqBody.isValid()) ? reqBody.rawPtr() : null;
        check(h, lib.secs_send_custom_item(
                h, (byte) (stream & 0xFF), (byte) (function & 0xFF), waitReply ? 1 : 0, reqPtr, out),
                "secs_send_custom_item");
        if (waitReply && out != null && out.getValue() != null) {
            return SecsItem.adopt(lib, out.getValue());
        }
        return null;
    }

    public String sendCustomJson(int stream, int function, boolean waitReply, String reqTypedJson) {
        long h = ensureOpen();
        PointerByReference out = waitReply ? new PointerByReference() : null;
        check(h, lib.secs_send_custom_json(
                h, (byte) (stream & 0xFF), (byte) (function & 0xFF), waitReply ? 1 : 0, reqTypedJson, out),
                "secs_send_custom_json");
        return (waitReply && out != null) ? takeCString(lib, out.getValue()) : "";
    }

    // ---------------- Close & Helpers ----------------

    @Override
    public void close() {
        long h = handle.getAndSet(0L);
        if (h == 0L) {
            return;
        }
        try {
            lib.secs_set_callbacks(h, null);
            lib.secs_destroy(h);
        } finally {
            this.pinnedCallbacks = null;
        }
    }

    private long ensureOpen() {
        long h = handle.get();
        if (h == 0L) {
            throw new SecsException(SecsErrorCode.INVALID_HANDLE.getCode(), "SecsDriver has been closed");
        }
        return h;
    }

    private void check(long h, int rc, String op) {
        if (rc != 0) {
            throw buildException(lib, h, rc, op);
        }
    }

    private static SecsException buildException(SecsLibrary lib, long h, int rc, String op) {
        String detail = null;
        if (h != 0L) {
            Pointer p = lib.secs_last_error(h);
            if (p != null) {
                detail = takeCString(lib, p);
            }
        }
        String msg = (detail != null && !detail.isEmpty()) ? (op + ": " + detail) : (op + " failed");
        return new SecsException(rc, msg);
    }

    static String takeCString(SecsLibrary lib, Pointer p) {
        if (p == null) {
            return "";
        }
        try {
            return p.getString(0, "UTF-8");
        } finally {
            lib.secs_free(p);
        }
    }

    private static byte[] takeByteArray(SecsLibrary lib, Pointer p, int len) {
        if (p == null) {
            return new byte[0];
        }
        try {
            if (len <= 0) {
                return new byte[0];
            }
            return p.getByteArray(0, len);
        } finally {
            lib.secs_free(p);
        }
    }
}
