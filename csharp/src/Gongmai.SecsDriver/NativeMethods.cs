using System;
using System.IO;
#if NET8_0_OR_GREATER
using System.Reflection;
#endif
using System.Runtime.InteropServices;
using System.Text;

namespace Gongmai.SecsDriver
{
    /// <summary>
    /// Low-level P/Invoke declarations matching `include/secs_driver.h` (C ABI v1) field-for-field.
    /// All native entry points and reverse callbacks use `CallingConvention.Cdecl`.
    /// </summary>
    public static class NativeMethods
    {
        public const uint SecsAbiVersion = 1u;
        public const string LibraryName = "secsdriver";

        static NativeMethods()
        {
#if NET8_0_OR_GREATER
            NativeLibrary.SetDllImportResolver(typeof(NativeMethods).Assembly, ResolveNativeLibrary);
#else
            TryAutoPreloadNetStandard();
#endif
        }

#if NET8_0_OR_GREATER
        private static IntPtr ResolveNativeLibrary(string libraryName, Assembly assembly, DllImportSearchPath? searchPath)
        {
            if (!string.Equals(libraryName, LibraryName, StringComparison.Ordinal))
            {
                return IntPtr.Zero;
            }

            string envPath = Environment.GetEnvironmentVariable("SECS_DRIVER_LIB");
            if (!string.IsNullOrWhiteSpace(envPath) && NativeLibrary.TryLoad(envPath, out IntPtr envHandle))
            {
                return envHandle;
            }

            string[] candidates = GetPlatformLibraryCandidates();
            string baseDir = AppContext.BaseDirectory ?? Directory.GetCurrentDirectory();
            string cwd = Directory.GetCurrentDirectory();
            var searchDirs = new System.Collections.Generic.List<string>
            {
                baseDir,
                Path.Combine(baseDir, "runtimes", GetRid(), "native"),
                cwd,
                Path.Combine(cwd, "native"),
                Path.Combine(cwd, "dist")
            };
            string walk = baseDir;
            string winSubdir = RuntimeInformation.IsOSPlatform(OSPlatform.Windows)
                ? (IntPtr.Size == 8 ? "windows-amd64" : "windows-386")
                : null;
            for (int depth = 0; depth < 8 && !string.IsNullOrEmpty(walk); depth++)
            {
                searchDirs.Add(Path.Combine(walk, "native"));
                searchDirs.Add(Path.Combine(walk, "dist"));
                if (!string.IsNullOrEmpty(winSubdir))
                {
                    searchDirs.Add(Path.Combine(walk, "native", winSubdir));
                    searchDirs.Add(Path.Combine(walk, "dist", winSubdir));
                }
                walk = Path.GetDirectoryName(walk);
            }

            foreach (string dir in searchDirs)
            {
                if (string.IsNullOrEmpty(dir)) continue;
                foreach (string file in candidates)
                {
                    string fullPath = Path.Combine(dir, file);
                    if (File.Exists(fullPath) && NativeLibrary.TryLoad(fullPath, out IntPtr handle))
                    {
                        return handle;
                    }
                }
            }

            foreach (string file in candidates)
            {
                if (NativeLibrary.TryLoad(file, assembly, searchPath, out IntPtr handle))
                {
                    return handle;
                }
            }

            return IntPtr.Zero;
        }

        private static string GetRid()
        {
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                return IntPtr.Size == 8 ? "win-x64" : "win-x86";
            }
            if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
            {
                return RuntimeInformation.OSArchitecture == Architecture.Arm64 ? "osx-arm64" : "osx-x64";
            }
            return RuntimeInformation.OSArchitecture == Architecture.Arm64 ? "linux-arm64" : "linux-x64";
        }

        private static string[] GetPlatformLibraryCandidates()
        {
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                return IntPtr.Size == 8
                    ? new[] { "secsdriver_x64.dll", "secsdriver.dll" }
                    : new[] { "secsdriver_x86.dll", "secsdriver.dll" };
            }
            if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
            {
                return new[] { "libsecsdriver.dylib" };
            }
            return new[] { "libsecsdriver.so" };
        }
#else
        [DllImport("kernel32", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern IntPtr LoadLibraryW(string lpFileName);

        [DllImport("kernel32", SetLastError = true, CharSet = CharSet.Unicode)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetDllDirectoryW(string lpPathName);

        /// <summary>
        /// Auto-preloads the native Windows DLL on .NET Framework 4.7.2+ / netstandard2.0 hosts,
        /// where <c>NativeLibrary.SetDllImportResolver</c> is unavailable and <c>[DllImport("secsdriver")]</c>
        /// resolves strictly to a module named <c>secsdriver.dll</c>.
        /// Rename <c>secsdriver_x64.dll</c> (or <c>secsdriver_x86.dll</c>) to <c>secsdriver.dll</c> and place
        /// it in one of the searched locations (or set <c>SECS_DRIVER_LIB</c>):
        /// 1. <c>{baseDir}/runtimes/{win-x64|win-x86}/native/secsdriver.dll</c>
        /// 2. <c>{baseDir}/{x64|x86}/secsdriver.dll</c>
        /// 3. <c>{baseDir}/secsdriver.dll</c>
        /// </summary>
        private static void TryAutoPreloadNetStandard()
        {
            if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                return;
            }
            string envPath = Environment.GetEnvironmentVariable("SECS_DRIVER_LIB");
            if (!string.IsNullOrWhiteSpace(envPath) && File.Exists(envPath))
            {
                if (LoadLibraryW(envPath) != IntPtr.Zero)
                {
                    return;
                }
            }
            string baseDir = AppContext.BaseDirectory;
            if (string.IsNullOrEmpty(baseDir))
            {
                return;
            }
            bool is64 = IntPtr.Size == 8;
            string rid = is64 ? "win-x64" : "win-x86";
            string arch = is64 ? "x64" : "x86";

            string[] candidates = new[]
            {
                Path.Combine(baseDir, "runtimes", rid, "native", "secsdriver.dll"),
                Path.Combine(baseDir, arch, "secsdriver.dll"),
                Path.Combine(baseDir, "secsdriver.dll")
            };

            foreach (string candidate in candidates)
            {
                if (File.Exists(candidate) && LoadLibraryW(candidate) != IntPtr.Zero)
                {
                    return;
                }
            }

            string[] fallbackDirs = new[]
            {
                Path.Combine(baseDir, "runtimes", rid, "native"),
                Path.Combine(baseDir, arch)
            };
            foreach (string dir in fallbackDirs)
            {
                if (Directory.Exists(dir))
                {
                    SetDllDirectoryW(dir);
                    return;
                }
            }
        }

        /// <summary>
        /// Explicitly preloads the native Windows DLL on .NET Framework / netstandard2.0 hosts.
        /// </summary>
        public static bool PreloadWindowsLibrary(string fullDllPath)
        {
            if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows) || string.IsNullOrWhiteSpace(fullDllPath))
            {
                return false;
            }
            return LoadLibraryW(fullDllPath) != IntPtr.Zero;
        }
#endif

        /* ====================================================================
         * UTF-8 Marshaling Helpers (identical behavior on net8.0 & netstandard2.0)
         * ================================================================== */

        internal static string PtrToUtf8String(IntPtr ptr)
        {
            if (ptr == IntPtr.Zero)
            {
                return string.Empty;
            }
#if NET8_0_OR_GREATER
            return Marshal.PtrToStringUTF8(ptr) ?? string.Empty;
#else
            int len = 0;
            while (Marshal.ReadByte(ptr, len) != 0)
            {
                len++;
            }
            if (len == 0)
            {
                return string.Empty;
            }
            byte[] buf = new byte[len];
            Marshal.Copy(ptr, buf, 0, len);
            return Encoding.UTF8.GetString(buf);
#endif
        }

        internal static string TakeCString(IntPtr ptr)
        {
            if (ptr == IntPtr.Zero)
            {
                return string.Empty;
            }
            try
            {
                return PtrToUtf8String(ptr);
            }
            finally
            {
                secs_free(ptr);
            }
        }

        internal sealed class Utf8StringBuffer : IDisposable
        {
            public IntPtr Pointer { get; private set; }

            public Utf8StringBuffer(string value, bool emptyAsNull = true)
            {
                if (value == null || (emptyAsNull && value.Length == 0))
                {
                    Pointer = IntPtr.Zero;
                    return;
                }
                byte[] bytes = Encoding.UTF8.GetBytes(value);
                IntPtr mem = Marshal.AllocHGlobal(bytes.Length + 1);
                if (bytes.Length > 0)
                {
                    Marshal.Copy(bytes, 0, mem, bytes.Length);
                }
                Marshal.WriteByte(mem, bytes.Length, 0);
                Pointer = mem;
            }

            public void Dispose()
            {
                if (Pointer != IntPtr.Zero)
                {
                    Marshal.FreeHGlobal(Pointer);
                    Pointer = IntPtr.Zero;
                }
            }
        }

        /* ====================================================================
         * Native Structures (exact binary layout matching include/secs_driver.h)
         * ================================================================== */

        [StructLayout(LayoutKind.Sequential)]
        internal struct NativeInitOptions
        {
            public uint AbiVersion;
            public uint StructSize;
            public IntPtr ModelConfigPath;
            public IntPtr ModelConfigInline;
            public IntPtr LicenseCredential;
            public IntPtr LicenseFilePath;
            public IntPtr LicenseDataDir;
            public IntPtr AddressOverride;
            public IntPtr StateDbPath;
            public IntPtr RecipeDir;
            public IntPtr SmlLogDir;
            public IntPtr SoftRev;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct NativeCallbacks
        {
            public uint AbiVersion;
            public uint StructSize;
            public IntPtr UserData;
            public IntPtr OnCommStateChanged;
            public IntPtr OnControlStateChanged;
            public IntPtr OnProcessStateChanged;
            public IntPtr OnRemoteCommand;
            public IntPtr OnEcidValidate;
            public IntPtr OnEcidChanged;
            public IntPtr OnRecipeAction;
            public IntPtr OnTerminalDisplay;
            public IntPtr OnOnlineRequestGate;
            public IntPtr OnLicenseEvent;
            public IntPtr OnSmlLog;
            public IntPtr OnDateTimeSet;
            public IntPtr OnCustomMessage;
        }

        /* ====================================================================
         * Reverse P/Invoke Callback Delegates (all CallingConvention.Cdecl)
         * ================================================================== */

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        internal delegate void NativeStateChangeCallback(IntPtr userData, int fromState, int toState);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        internal delegate byte NativeRemoteCmdCallback(
            IntPtr userData,
            IntPtr rcmd,
            IntPtr objspec,
            IntPtr paramsJson,
            IntPtr paramsItem);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        internal delegate byte NativeEcidValidateCallback(
            IntPtr userData,
            uint ecid,
            IntPtr curValJson,
            IntPtr newValJson);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        internal delegate void NativeEcidChangedCallback(
            IntPtr userData,
            uint ecid,
            IntPtr newValJson);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        internal delegate byte NativeRecipeActionCallback(
            IntPtr userData,
            IntPtr actionType,
            IntPtr ppid,
            IntPtr body,
            uint bodyLen);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        internal delegate byte NativeTerminalDisplayCallback(
            IntPtr userData,
            byte tid,
            IntPtr linesJson);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        internal delegate int NativeOnlineGateCallback(
            IntPtr userData,
            int processState);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        internal delegate void NativeLicenseEventCallback(
            IntPtr userData,
            int eventCode,
            IntPtr detailJson);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        internal delegate void NativeSmlLogCallback(
            IntPtr userData,
            IntPtr direction,
            byte stream,
            byte function,
            IntPtr smlText);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        internal delegate byte NativeDateTimeSetCallback(
            IntPtr userData,
            IntPtr timeStr);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        internal delegate int NativeCustomMsgCallback(
            IntPtr userData,
            byte stream,
            byte function,
            int waitReply,
            uint systemBytes,
            IntPtr bodyItem,
            IntPtr bodyTypedJson,
            out IntPtr outReplyItem);

        /* ====================================================================
         * A. Version, Memory, Diagnostics & Offline License Management
         * ================================================================== */

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
        internal static extern uint secs_abi_version();

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
        internal static extern void secs_free(IntPtr ptr);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
        internal static extern IntPtr secs_last_error(ulong handle);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int secs_get_fingerprint(out IntPtr outFingerprintHex);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int secs_license_export_offline_req(
            IntPtr cdkeyOrNull,
            uint modelId,
            out IntPtr outLcq2);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int secs_license_import_file(
            IntPtr dataDir,
            IntPtr lcl2Path,
            out IntPtr outInfoJson);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int secs_get_license_info(ulong handle, out IntPtr outInfoJson);

        /* ====================================================================
         * B. Driver Lifecycle & Callbacks
         * ================================================================== */

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int secs_create(ref NativeInitOptions opts, out ulong outHandle);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int secs_set_callbacks(ulong handle, ref NativeCallbacks cbs);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl, EntryPoint = "secs_set_callbacks")]
        internal static extern int secs_clear_callbacks(ulong handle, IntPtr nullCallbacks);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int secs_start(ulong handle);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int secs_stop(ulong handle);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int secs_destroy(ulong handle);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int secs_get_bound_addr(ulong handle, out IntPtr outAddr);

        /* ====================================================================
         * C. Track 1: High-Speed Scalar Variable Updates & Atomic Batch JSON
         * ================================================================== */

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int secs_set_var_i64(ulong handle, uint vid, long val);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int secs_set_var_u64(ulong handle, uint vid, ulong val);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int secs_set_var_f64(ulong handle, uint vid, double val);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int secs_set_var_bool(ulong handle, uint vid, int val);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int secs_set_var_str(ulong handle, uint vid, IntPtr val);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int secs_set_var_bin(ulong handle, uint vid, byte[] data, uint len);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int secs_set_var_item(ulong handle, uint vid, IntPtr item);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int secs_set_vars_json(ulong handle, IntPtr kvJson);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int secs_get_var_json(ulong handle, uint vid, out IntPtr outValJson);

        /* ====================================================================
         * D. Track 2: Native SECS-II Item Tree Builder & Zero-Cursor Reader
         * ================================================================== */

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
        internal static extern IntPtr secs_item_new_list();

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
        internal static extern IntPtr secs_item_new_ascii(byte[] s, uint len);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
        internal static extern IntPtr secs_item_new_binary(byte[] data, uint len);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
        internal static extern IntPtr secs_item_new_bool(int v);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
        internal static extern IntPtr secs_item_new_int(SecsFormat fmt, long v);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
        internal static extern IntPtr secs_item_new_uint(SecsFormat fmt, ulong v);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
        internal static extern IntPtr secs_item_new_float(SecsFormat fmt, double v);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int secs_item_list_append(IntPtr list, IntPtr child);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
        internal static extern void secs_item_free(IntPtr root);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
        internal static extern SecsFormat secs_item_format(IntPtr it);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
        internal static extern uint secs_item_count(IntPtr it);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
        internal static extern IntPtr secs_item_at(IntPtr list, uint idx);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int secs_item_as_i64(IntPtr it, out long outVal);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int secs_item_as_u64(IntPtr it, out ulong outVal);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int secs_item_as_f64(IntPtr it, out double outVal);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int secs_item_as_bool(IntPtr it, out int outVal);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int secs_item_as_bytes(IntPtr it, out IntPtr outPtr, out uint outLen);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int secs_item_to_json(IntPtr it, out IntPtr outTypedJson);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int secs_item_from_json(IntPtr typedJson, out IntPtr outItem);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int secs_item_to_sml(IntPtr it, out IntPtr outSml);

        /* ====================================================================
         * E. Events, Alarms, States, Terminal, Recipes & Operational APIs
         * ================================================================== */

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int secs_trigger_event(ulong handle, uint ceid, IntPtr transientDvsJson);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int secs_set_alarm(ulong handle, uint alid, int active);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int secs_set_control_state(ulong handle, int state);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int secs_set_process_state(ulong handle, int state);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int secs_get_states(
            ulong handle,
            out int outComm,
            out int outCtrl,
            out int outProc);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int secs_send_terminal(
            ulong handle,
            byte tid,
            IntPtr text,
            out byte outAckC10);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int secs_recipe_put(ulong handle, IntPtr ppid, byte[] body, uint len);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int secs_recipe_get(
            ulong handle,
            IntPtr ppid,
            out IntPtr outBody,
            out uint outLen);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int secs_recipe_delete(ulong handle, IntPtr ppid);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int secs_recipe_list_json(ulong handle, out IntPtr outJson);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int secs_request_date_time(ulong handle, out IntPtr outTimeStr);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int secs_send_loopback(ulong handle, byte[] payload, uint len);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int secs_recipe_inquire_load(
            ulong handle,
            IntPtr ppid,
            uint length,
            out byte outPpgnt);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int secs_recipe_upload(
            ulong handle,
            IntPtr ppid,
            byte[] body,
            uint len,
            out byte outAckC7);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int secs_recipe_download(
            ulong handle,
            IntPtr ppid,
            out IntPtr outBody,
            out uint outLen);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int secs_recipe_verify_send(
            ulong handle,
            IntPtr ppid,
            IntPtr errorsJson);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int secs_register_custom_handler(
            ulong handle,
            byte stream,
            byte fn,
            int enable);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int secs_send_custom_item(
            ulong handle,
            byte stream,
            byte fn,
            int waitReply,
            IntPtr reqBody,
            ref IntPtr outReplyBody);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int secs_send_custom_json(
            ulong handle,
            byte stream,
            byte fn,
            int waitReply,
            IntPtr reqTypedJson,
            ref IntPtr outReplyTypedJson);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int secs_set_comms_enabled(ulong handle, int enable);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int secs_is_connected(ulong handle, out int outConnected);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int secs_get_spool_status(ulong handle, out IntPtr outJson);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int secs_purge_spool(ulong handle);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int secs_get_metrics_json(ulong handle, out IntPtr outJson);
    }
}
