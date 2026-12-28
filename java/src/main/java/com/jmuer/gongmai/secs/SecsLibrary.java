package com.jmuer.gongmai.secs;

import com.sun.jna.Callback;
import com.sun.jna.Library;
import com.sun.jna.Native;
import com.sun.jna.Platform;
import com.sun.jna.Pointer;
import com.sun.jna.Structure;
import com.sun.jna.ptr.ByteByReference;
import com.sun.jna.ptr.DoubleByReference;
import com.sun.jna.ptr.IntByReference;
import com.sun.jna.ptr.LongByReference;
import com.sun.jna.ptr.PointerByReference;

import java.io.File;
import java.util.ArrayList;
import java.util.Arrays;
import java.util.Collections;
import java.util.HashMap;
import java.util.List;
import java.util.Map;

/**
 * Low-level JNA mapping for all 66 frozen C ABI v1 symbols in {@code include/secs_driver.h}.
 *
 * <p>Application code should normally use {@link SecsDriver} and {@link SecsItem}.
 */
public interface SecsLibrary extends Library {
    int SECS_ABI_VERSION = 1;

    final class Loader {
        private static volatile SecsLibrary INSTANCE;

        private Loader() {
        }

        public static SecsLibrary get() {
            SecsLibrary lib = INSTANCE;
            if (lib == null) {
                synchronized (Loader.class) {
                    lib = INSTANCE;
                    if (lib == null) {
                        lib = load(null);
                        INSTANCE = lib;
                    }
                }
            }
            return lib;
        }

        public static SecsLibrary load(String explicitPath) {
            Map<String, Object> opts = new HashMap<String, Object>();
            opts.put(Library.OPTION_STRING_ENCODING, "UTF-8");

            String target = resolveLibraryPath(explicitPath);
            return Native.load(target, SecsLibrary.class, Collections.unmodifiableMap(opts));
        }

        static String resolveLibraryPath(String explicitPath) {
            if (explicitPath != null && !explicitPath.trim().isEmpty()) {
                return explicitPath.trim();
            }
            String sysProp = System.getProperty("secs.driver.lib");
            if (sysProp != null && !sysProp.trim().isEmpty()) {
                return sysProp.trim();
            }
            String envPath = System.getenv("SECS_DRIVER_LIB");
            if (envPath != null && !envPath.trim().isEmpty()) {
                return envPath.trim();
            }

            List<String> filenames = candidateFilenames();
            List<File> dirs = candidateDirectories();
            for (File dir : dirs) {
                if (dir == null || !dir.isDirectory()) {
                    continue;
                }
                for (String name : filenames) {
                    File f = new File(dir, name);
                    if (f.isFile()) {
                        return f.getAbsolutePath();
                    }
                }
            }
            return "secsdriver";
        }

        private static List<String> candidateFilenames() {
            if (Platform.isWindows()) {
                boolean is64 = Native.POINTER_SIZE == 8;
                return is64
                        ? Arrays.asList("secsdriver_x64.dll", "secsdriver.dll")
                        : Arrays.asList("secsdriver_x86.dll", "secsdriver.dll");
            }
            if (Platform.isMac()) {
                return Collections.singletonList("libsecsdriver.dylib");
            }
            return Collections.singletonList("libsecsdriver.so");
        }

        private static List<File> candidateDirectories() {
            List<File> dirs = new ArrayList<File>();
            File cwd = new File(System.getProperty("user.dir", ".")).getAbsoluteFile();
            String winSub = Native.POINTER_SIZE == 8 ? "windows-amd64" : "windows-386";
            String linuxSub = Platform.isARM() ? "linux-arm64" : "linux-amd64";

            File cur = cwd;
            for (int depth = 0; depth < 5 && cur != null; depth++) {
                dirs.add(cur);
                dirs.add(new File(cur, "native"));
                dirs.add(new File(new File(cur, "native"), winSub));
                dirs.add(new File(new File(cur, "native"), linuxSub));
                dirs.add(new File(cur, "dist"));
                dirs.add(new File(new File(cur, "dist"), winSub));
                dirs.add(new File(new File(cur, "dist"), linuxSub));
                cur = cur.getParentFile();
            }
            return dirs;
        }
    }

    // ---------------- Native Structs ----------------

    @Structure.FieldOrder({
            "abi_version",
            "struct_size",
            "model_config_path",
            "model_config_inline",
            "license_credential",
            "license_file_path",
            "license_data_dir",
            "address_override",
            "state_db_path",
            "recipe_dir",
            "sml_log_dir",
            "soft_rev"
    })
    final class NativeInitOptions extends Structure {
        public int abi_version;
        public int struct_size;
        public String model_config_path;
        public String model_config_inline;
        public String license_credential;
        public String license_file_path;
        public String license_data_dir;
        public String address_override;
        public String state_db_path;
        public String recipe_dir;
        public String sml_log_dir;
        public String soft_rev;

        public NativeInitOptions() {
            super();
            this.abi_version = SECS_ABI_VERSION;
            this.struct_size = size();
        }
    }

    // ---------------- Native Callback Interfaces ----------------

    interface StateChangeCb extends Callback {
        void invoke(Pointer userData, int fromState, int toState);
    }

    interface RemoteCmdCb extends Callback {
        byte invoke(Pointer userData, String rcmd, String objspec, String paramsJson, Pointer paramsItem);
    }

    interface EcidValidateCb extends Callback {
        byte invoke(Pointer userData, int ecid, String curValJson, String newValJson);
    }

    interface EcidChangedCb extends Callback {
        void invoke(Pointer userData, int ecid, String newValJson);
    }

    interface RecipeActionCb extends Callback {
        byte invoke(Pointer userData, String actionType, String ppid, Pointer body, int bodyLen);
    }

    interface TerminalDisplayCb extends Callback {
        byte invoke(Pointer userData, byte tid, String linesJson);
    }

    interface OnlineGateCb extends Callback {
        int invoke(Pointer userData, int processState);
    }

    interface LicenseEventCb extends Callback {
        void invoke(Pointer userData, int eventCode, String detailJson);
    }

    interface SmlLogCb extends Callback {
        void invoke(Pointer userData, String direction, byte stream, byte function, String smlText);
    }

    interface DateTimeSetCb extends Callback {
        byte invoke(Pointer userData, String timeStr);
    }

    interface CustomMsgCb extends Callback {
        int invoke(Pointer userData, byte stream, byte function, int waitReply, int systemBytes,
                   Pointer bodyItem, String bodyTypedJson, PointerByReference outReplyItem);
    }

    @Structure.FieldOrder({
            "abi_version",
            "struct_size",
            "user_data",
            "on_comm_state_changed",
            "on_control_state_changed",
            "on_process_state_changed",
            "on_remote_command",
            "on_ecid_validate",
            "on_ecid_changed",
            "on_recipe_action",
            "on_terminal_display",
            "on_online_request_gate",
            "on_license_event",
            "on_sml_log",
            "on_date_time_set",
            "on_custom_message"
    })
    final class NativeCallbacks extends Structure {
        public int abi_version;
        public int struct_size;
        public Pointer user_data;

        public StateChangeCb on_comm_state_changed;
        public StateChangeCb on_control_state_changed;
        public StateChangeCb on_process_state_changed;
        public RemoteCmdCb on_remote_command;
        public EcidValidateCb on_ecid_validate;
        public EcidChangedCb on_ecid_changed;
        public RecipeActionCb on_recipe_action;
        public TerminalDisplayCb on_terminal_display;
        public OnlineGateCb on_online_request_gate;
        public LicenseEventCb on_license_event;
        public SmlLogCb on_sml_log;
        public DateTimeSetCb on_date_time_set;
        public CustomMsgCb on_custom_message;

        public NativeCallbacks() {
            super();
            this.abi_version = SECS_ABI_VERSION;
            this.struct_size = size();
        }
    }

    // ---------------- A. Version, Memory, Diagnostics & Offline Licensing (7) ----------------

    int secs_abi_version();

    void secs_free(Pointer ptr);

    Pointer secs_last_error(long handle);

    int secs_get_fingerprint(PointerByReference outFingerprintHex);

    int secs_license_export_offline_req(String cdkeyOrNull, int modelId, PointerByReference outLcq2);

    int secs_license_import_file(String dataDir, String lcl2Path, PointerByReference outInfoJson);

    int secs_get_license_info(long handle, PointerByReference outInfoJson);

    // ---------------- B. Driver Lifecycle, Callbacks & Operational Metrics (9) ----------------

    int secs_create(NativeInitOptions opts, LongByReference outHandle);

    int secs_set_callbacks(long handle, NativeCallbacks cbs);

    int secs_start(long handle);

    int secs_stop(long handle);

    int secs_destroy(long handle);

    int secs_get_bound_addr(long handle, PointerByReference outAddr);

    int secs_is_connected(long handle, IntByReference outConnected);

    int secs_set_comms_enabled(long handle, int enable);

    int secs_get_metrics_json(long handle, PointerByReference outJson);

    // ---------------- C. Track 1: Scalar & Batch Variable Updates (9) ----------------

    int secs_set_var_i64(long handle, int vid, long val);

    int secs_set_var_u64(long handle, int vid, long val);

    int secs_set_var_f64(long handle, int vid, double val);

    int secs_set_var_bool(long handle, int vid, int val);

    int secs_set_var_str(long handle, int vid, String val);

    int secs_set_var_bin(long handle, int vid, byte[] data, int len);

    int secs_set_var_item(long handle, int vid, Pointer item);

    int secs_set_vars_json(long handle, String kvJson);

    int secs_get_var_json(long handle, int vid, PointerByReference outValJson);

    // ---------------- D. Track 2: Native SECS-II Item Tree (20) ----------------

    Pointer secs_item_new_list();

    Pointer secs_item_new_ascii(byte[] s, int len);

    Pointer secs_item_new_binary(byte[] data, int len);

    Pointer secs_item_new_bool(int v);

    Pointer secs_item_new_int(int fmt, long v);

    Pointer secs_item_new_uint(int fmt, long v);

    Pointer secs_item_new_float(int fmt, double v);

    int secs_item_list_append(Pointer list, Pointer child);

    void secs_item_free(Pointer root);

    int secs_item_format(Pointer it);

    int secs_item_count(Pointer it);

    Pointer secs_item_at(Pointer list, int idx);

    int secs_item_as_i64(Pointer it, LongByReference out);

    int secs_item_as_u64(Pointer it, LongByReference out);

    int secs_item_as_f64(Pointer it, DoubleByReference out);

    int secs_item_as_bool(Pointer it, IntByReference out);

    int secs_item_as_bytes(Pointer it, PointerByReference outPtr, IntByReference outLen);

    int secs_item_to_json(Pointer it, PointerByReference outTypedJson);

    int secs_item_from_json(String typedJson, PointerByReference outItem);

    int secs_item_to_sml(Pointer it, PointerByReference outSml);

    // ---------------- E. Events, Alarms, States, Terminal, Spool, Recipes, Active S2/S7 & Custom (21) ----------------

    int secs_trigger_event(long handle, int ceid, String transientDvsJson);

    int secs_set_alarm(long handle, int alid, int active);

    int secs_set_control_state(long handle, int state);

    int secs_set_process_state(long handle, int state);

    int secs_get_states(long handle, IntByReference outComm, IntByReference outCtrl, IntByReference outProc);

    int secs_send_terminal(long handle, byte tid, String text, ByteByReference outAckc10);

    int secs_get_spool_status(long handle, PointerByReference outJson);

    int secs_purge_spool(long handle);

    int secs_recipe_put(long handle, String ppid, byte[] body, int len);

    int secs_recipe_get(long handle, String ppid, PointerByReference outBody, IntByReference outLen);

    int secs_recipe_delete(long handle, String ppid);

    int secs_recipe_list_json(long handle, PointerByReference outJson);

    int secs_request_date_time(long handle, PointerByReference outTimeStr);

    int secs_send_loopback(long handle, byte[] payload, int len);

    int secs_recipe_inquire_load(long handle, String ppid, int length, ByteByReference outPpgnt);

    int secs_recipe_upload(long handle, String ppid, byte[] body, int len, ByteByReference outAckc7);

    int secs_recipe_download(long handle, String ppid, PointerByReference outBody, IntByReference outLen);

    int secs_recipe_verify_send(long handle, String ppid, String errorsJson);

    int secs_register_custom_handler(long handle, byte stream, byte fn, int enable);

    int secs_send_custom_item(long handle, byte stream, byte fn, int waitReply,
                              Pointer reqBody, PointerByReference outReplyBody);

    int secs_send_custom_json(long handle, byte stream, byte fn, int waitReply,
                              String reqTypedJson, PointerByReference outReplyTypedJson);
}
