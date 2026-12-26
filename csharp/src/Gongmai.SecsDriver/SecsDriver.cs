using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace Gongmai.SecsDriver
{
    /// <summary>
    /// High-level IDisposable C# / .NET wrapper for the Gongmai SECS/GEM Driver C ABI v1.
    /// Pins all managed callback delegates for the full driver lifetime so the CLR GC cannot collect them
    /// while native Go/C worker threads are active.
    /// </summary>
    public sealed class SecsDriver : IDisposable
    {
        private sealed class CallbackPinBox
        {
            public NativeMethods.NativeStateChangeCallback CommState;
            public NativeMethods.NativeStateChangeCallback ControlState;
            public NativeMethods.NativeStateChangeCallback ProcessState;
            public NativeMethods.NativeRemoteCmdCallback RemoteCmd;
            public NativeMethods.NativeEcidValidateCallback EcidValidate;
            public NativeMethods.NativeEcidChangedCallback EcidChanged;
            public NativeMethods.NativeRecipeActionCallback RecipeAction;
            public NativeMethods.NativeTerminalDisplayCallback TerminalDisplay;
            public NativeMethods.NativeOnlineGateCallback OnlineGate;
            public NativeMethods.NativeLicenseEventCallback LicenseEvent;
            public NativeMethods.NativeSmlLogCallback SmlLog;
            public NativeMethods.NativeDateTimeSetCallback DateTimeSet;
            public NativeMethods.NativeCustomMsgCallback CustomMessage;
        }

        private long _handle;
        private readonly object _cbLock = new object();
        private CallbackPinBox _pinnedCallbacks;
        private GCHandle _cbRootHandle;

        public SecsDriver(SecsInitOptions options)
        {
            if (options == null)
            {
                throw new ArgumentNullException(nameof(options));
            }

            using (var bModelPath = new NativeMethods.Utf8StringBuffer(options.ModelConfigPath))
            using (var bModelInline = new NativeMethods.Utf8StringBuffer(options.ModelConfigInline))
            using (var bLicCred = new NativeMethods.Utf8StringBuffer(options.LicenseCredential))
            using (var bLicFile = new NativeMethods.Utf8StringBuffer(options.LicenseFilePath))
            using (var bLicDir = new NativeMethods.Utf8StringBuffer(options.LicenseDataDir))
            using (var bAddr = new NativeMethods.Utf8StringBuffer(options.AddressOverride))
            using (var bStateDb = new NativeMethods.Utf8StringBuffer(options.StateDbPath))
            using (var bRecipeDir = new NativeMethods.Utf8StringBuffer(options.RecipeDir))
            using (var bSmlDir = new NativeMethods.Utf8StringBuffer(options.SmlLogDir))
            using (var bSoftRev = new NativeMethods.Utf8StringBuffer(options.SoftRev))
            {
                var nativeOpts = new NativeMethods.NativeInitOptions
                {
                    AbiVersion = NativeMethods.SecsAbiVersion,
                    StructSize = (uint)Marshal.SizeOf<NativeMethods.NativeInitOptions>(),
                    ModelConfigPath = bModelPath.Pointer,
                    ModelConfigInline = bModelInline.Pointer,
                    LicenseCredential = bLicCred.Pointer,
                    LicenseFilePath = bLicFile.Pointer,
                    LicenseDataDir = bLicDir.Pointer,
                    AddressOverride = bAddr.Pointer,
                    StateDbPath = bStateDb.Pointer,
                    RecipeDir = bRecipeDir.Pointer,
                    SmlLogDir = bSmlDir.Pointer,
                    SoftRev = bSoftRev.Pointer
                };

                int rc = NativeMethods.secs_create(ref nativeOpts, out ulong outHandle);
                if (rc != (int)SecsErrorCode.Ok)
                {
                    throw new SecsException(
                        (SecsErrorCode)rc,
                        NativeMethods.TakeCString(NativeMethods.secs_last_error(0)));
                }
                _handle = unchecked((long)outHandle);
            }
        }

        ~SecsDriver()
        {
            Dispose(false);
        }

        public ulong Handle => unchecked((ulong)Interlocked.Read(ref _handle));

        public bool IsDisposed => Interlocked.Read(ref _handle) == 0;

        /* ---------------- Static Diagnostics & License Helpers ---------------- */

        public static uint AbiVersion => NativeMethods.secs_abi_version();

        public static string GetFingerprint()
        {
            int rc = NativeMethods.secs_get_fingerprint(out IntPtr outPtr);
            if (rc != (int)SecsErrorCode.Ok)
            {
                throw new SecsException(
                    (SecsErrorCode)rc,
                    NativeMethods.TakeCString(NativeMethods.secs_last_error(0)));
            }
            return NativeMethods.TakeCString(outPtr);
        }

        public static string ExportOfflineRequest(string cdkeyOrNull, uint modelId)
        {
            using (var bKey = new NativeMethods.Utf8StringBuffer(cdkeyOrNull))
            {
                int rc = NativeMethods.secs_license_export_offline_req(bKey.Pointer, modelId, out IntPtr outPtr);
                if (rc != (int)SecsErrorCode.Ok)
                {
                    throw new SecsException(
                        (SecsErrorCode)rc,
                        NativeMethods.TakeCString(NativeMethods.secs_last_error(0)));
                }
                return NativeMethods.TakeCString(outPtr);
            }
        }

        public static string ImportLicenseFile(string dataDir, string lcl2Path)
        {
            if (string.IsNullOrEmpty(lcl2Path))
            {
                throw new ArgumentNullException(nameof(lcl2Path));
            }
            using (var bDir = new NativeMethods.Utf8StringBuffer(dataDir))
            using (var bPath = new NativeMethods.Utf8StringBuffer(lcl2Path))
            {
                int rc = NativeMethods.secs_license_import_file(bDir.Pointer, bPath.Pointer, out IntPtr outPtr);
                if (rc != (int)SecsErrorCode.Ok)
                {
                    throw new SecsException(
                        (SecsErrorCode)rc,
                        NativeMethods.TakeCString(NativeMethods.secs_last_error(0)));
                }
                return NativeMethods.TakeCString(outPtr);
            }
        }

        /* ---------------- Lifecycle & Callbacks ---------------- */

        public void SetCallbacks(SecsCallbacks callbacks)
        {
            ulong h = EnsureOpen();
            lock (_cbLock)
            {
                if (callbacks == null)
                {
                    int clearRc = NativeMethods.secs_clear_callbacks(h, IntPtr.Zero);
                    ThrowIfError(clearRc, h, "secs_set_callbacks");
                    ReleasePinnedCallbacksLocked();
                    return;
                }

                var box = new CallbackPinBox();
                var nativeCbs = new NativeMethods.NativeCallbacks
                {
                    AbiVersion = NativeMethods.SecsAbiVersion,
                    StructSize = (uint)Marshal.SizeOf<NativeMethods.NativeCallbacks>(),
                    UserData = IntPtr.Zero
                };

                if (callbacks.OnCommStateChanged != null)
                {
                    var fn = callbacks.OnCommStateChanged;
                    box.CommState = (ud, fromS, toS) =>
                    {
                        try { fn((SecsCommState)fromS, (SecsCommState)toS); } catch { }
                    };
                    nativeCbs.OnCommStateChanged = Marshal.GetFunctionPointerForDelegate(box.CommState);
                }

                if (callbacks.OnControlStateChanged != null)
                {
                    var fn = callbacks.OnControlStateChanged;
                    box.ControlState = (ud, fromS, toS) =>
                    {
                        try { fn((SecsControlState)fromS, (SecsControlState)toS); } catch { }
                    };
                    nativeCbs.OnControlStateChanged = Marshal.GetFunctionPointerForDelegate(box.ControlState);
                }

                if (callbacks.OnProcessStateChanged != null)
                {
                    var fn = callbacks.OnProcessStateChanged;
                    box.ProcessState = (ud, fromS, toS) =>
                    {
                        try { fn((SecsProcessState)fromS, (SecsProcessState)toS); } catch { }
                    };
                    nativeCbs.OnProcessStateChanged = Marshal.GetFunctionPointerForDelegate(box.ProcessState);
                }

                if (callbacks.OnRemoteCommand != null)
                {
                    var fn = callbacks.OnRemoteCommand;
                    box.RemoteCmd = (ud, rcmdPtr, objPtr, pJsonPtr, pItemPtr) =>
                    {
                        try
                        {
                            using (SecsItem view = SecsItem.Borrow(pItemPtr))
                            {
                                return fn(
                                    NativeMethods.PtrToUtf8String(rcmdPtr),
                                    NativeMethods.PtrToUtf8String(objPtr),
                                    NativeMethods.PtrToUtf8String(pJsonPtr),
                                    view);
                            }
                        }
                        catch
                        {
                            return 2; // HCACK=2 cannot perform now
                        }
                    };
                    nativeCbs.OnRemoteCommand = Marshal.GetFunctionPointerForDelegate(box.RemoteCmd);
                }

                if (callbacks.OnEcidValidate != null)
                {
                    var fn = callbacks.OnEcidValidate;
                    box.EcidValidate = (ud, ecid, curPtr, newPtr) =>
                    {
                        try
                        {
                            return fn(
                                ecid,
                                NativeMethods.PtrToUtf8String(curPtr),
                                NativeMethods.PtrToUtf8String(newPtr));
                        }
                        catch
                        {
                            return 2; // EAC=2 busy
                        }
                    };
                    nativeCbs.OnEcidValidate = Marshal.GetFunctionPointerForDelegate(box.EcidValidate);
                }

                if (callbacks.OnEcidChanged != null)
                {
                    var fn = callbacks.OnEcidChanged;
                    box.EcidChanged = (ud, ecid, newPtr) =>
                    {
                        try { fn(ecid, NativeMethods.PtrToUtf8String(newPtr)); } catch { }
                    };
                    nativeCbs.OnEcidChanged = Marshal.GetFunctionPointerForDelegate(box.EcidChanged);
                }

                if (callbacks.OnRecipeAction != null)
                {
                    var fn = callbacks.OnRecipeAction;
                    box.RecipeAction = (ud, actPtr, ppidPtr, bodyPtr, bodyLen) =>
                    {
                        try
                        {
                            byte[] body;
                            if (bodyPtr != IntPtr.Zero && bodyLen > 0)
                            {
                                body = new byte[bodyLen];
                                Marshal.Copy(bodyPtr, body, 0, (int)bodyLen);
                            }
                            else
                            {
                                body = Array.Empty<byte>();
                            }
                            return fn(
                                NativeMethods.PtrToUtf8String(actPtr),
                                NativeMethods.PtrToUtf8String(ppidPtr),
                                body);
                        }
                        catch
                        {
                            return 1;
                        }
                    };
                    nativeCbs.OnRecipeAction = Marshal.GetFunctionPointerForDelegate(box.RecipeAction);
                }

                if (callbacks.OnTerminalDisplay != null)
                {
                    var fn = callbacks.OnTerminalDisplay;
                    box.TerminalDisplay = (ud, tid, linesPtr) =>
                    {
                        try { return fn(tid, NativeMethods.PtrToUtf8String(linesPtr)); } catch { return 1; }
                    };
                    nativeCbs.OnTerminalDisplay = Marshal.GetFunctionPointerForDelegate(box.TerminalDisplay);
                }

                if (callbacks.OnOnlineRequestGate != null)
                {
                    var fn = callbacks.OnOnlineRequestGate;
                    box.OnlineGate = (ud, procState) =>
                    {
                        try { return fn((SecsProcessState)procState) ? 1 : 0; } catch { return 0; }
                    };
                    nativeCbs.OnOnlineRequestGate = Marshal.GetFunctionPointerForDelegate(box.OnlineGate);
                }

                if (callbacks.OnLicenseEvent != null)
                {
                    var fn = callbacks.OnLicenseEvent;
                    box.LicenseEvent = (ud, code, detailPtr) =>
                    {
                        try { fn((SecsLicenseEvent)code, NativeMethods.PtrToUtf8String(detailPtr)); } catch { }
                    };
                    nativeCbs.OnLicenseEvent = Marshal.GetFunctionPointerForDelegate(box.LicenseEvent);
                }

                if (callbacks.OnSmlLog != null)
                {
                    var fn = callbacks.OnSmlLog;
                    box.SmlLog = (ud, dirPtr, stream, function, smlPtr) =>
                    {
                        try
                        {
                            fn(
                                NativeMethods.PtrToUtf8String(dirPtr),
                                stream,
                                function,
                                NativeMethods.PtrToUtf8String(smlPtr));
                        }
                        catch
                        {
                        }
                    };
                    nativeCbs.OnSmlLog = Marshal.GetFunctionPointerForDelegate(box.SmlLog);
                }

                if (callbacks.OnDateTimeSet != null)
                {
                    var fn = callbacks.OnDateTimeSet;
                    box.DateTimeSet = (ud, timePtr) =>
                    {
                        try { return fn(NativeMethods.PtrToUtf8String(timePtr)); } catch { return 1; }
                    };
                    nativeCbs.OnDateTimeSet = Marshal.GetFunctionPointerForDelegate(box.DateTimeSet);
                }

                if (callbacks.OnCustomMessage != null)
                {
                    var fn = callbacks.OnCustomMessage;
                    box.CustomMessage = (IntPtr ud, byte stream, byte function, int waitReply, uint systemBytes,
                        IntPtr bodyPtr, IntPtr bodyJsonPtr, out IntPtr outReplyItem) =>
                    {
                        outReplyItem = IntPtr.Zero;
                        try
                        {
                            using (SecsItem view = SecsItem.Borrow(bodyPtr))
                            {
                                int rc = fn(
                                    stream,
                                    function,
                                    waitReply != 0,
                                    systemBytes,
                                    view,
                                    NativeMethods.PtrToUtf8String(bodyJsonPtr),
                                    out SecsItem reply);
                                if (rc == 0 && reply != null)
                                {
                                    outReplyItem = reply.ReleaseRawPointer();
                                    reply.Dispose();
                                }
                                else if (reply != null)
                                {
                                    reply.Dispose();
                                }
                                return rc;
                            }
                        }
                        catch
                        {
                            outReplyItem = IntPtr.Zero;
                            return -1;
                        }
                    };
                    nativeCbs.OnCustomMessage = Marshal.GetFunctionPointerForDelegate(box.CustomMessage);
                }

                // Root the new delegate box BEFORE registering function pointers with native code.
                GCHandle newRoot = GCHandle.Alloc(box, GCHandleType.Normal);
                try
                {
                    int rc = NativeMethods.secs_set_callbacks(h, ref nativeCbs);
                    GC.KeepAlive(box);
                    ThrowIfError(rc, h, "secs_set_callbacks");
                }
                catch
                {
                    newRoot.Free();
                    throw;
                }

                ReleasePinnedCallbacksLocked();
                _pinnedCallbacks = box;
                _cbRootHandle = newRoot;
            }
        }

        public void Start()
        {
            ulong h = EnsureOpen();
            ThrowIfError(NativeMethods.secs_start(h), h, "secs_start");
        }

        public void Stop()
        {
            ulong h = EnsureOpen();
            ThrowIfError(NativeMethods.secs_stop(h), h, "secs_stop");
        }

        public string GetBoundAddr()
        {
            ulong h = EnsureOpen();
            ThrowIfError(NativeMethods.secs_get_bound_addr(h, out IntPtr outPtr), h, "secs_get_bound_addr");
            return NativeMethods.TakeCString(outPtr);
        }

        public string GetLicenseInfoJson()
        {
            ulong h = EnsureOpen();
            ThrowIfError(NativeMethods.secs_get_license_info(h, out IntPtr outPtr), h, "secs_get_license_info");
            return NativeMethods.TakeCString(outPtr);
        }

        /* ---------------- Track 1 & 2 Variables ---------------- */

        public void SetVar(uint vid, long value)
        {
            ulong h = EnsureOpen();
            ThrowIfError(NativeMethods.secs_set_var_i64(h, vid, value), h, "secs_set_var_i64");
        }

        public void SetVar(uint vid, int value) => SetVar(vid, (long)value);

        public void SetVar(uint vid, ulong value)
        {
            ulong h = EnsureOpen();
            ThrowIfError(NativeMethods.secs_set_var_u64(h, vid, value), h, "secs_set_var_u64");
        }

        public void SetVar(uint vid, uint value) => SetVar(vid, (ulong)value);

        public void SetVar(uint vid, double value)
        {
            ulong h = EnsureOpen();
            ThrowIfError(NativeMethods.secs_set_var_f64(h, vid, value), h, "secs_set_var_f64");
        }

        public void SetVar(uint vid, float value) => SetVar(vid, (double)value);

        public void SetVar(uint vid, bool value)
        {
            ulong h = EnsureOpen();
            ThrowIfError(NativeMethods.secs_set_var_bool(h, vid, value ? 1 : 0), h, "secs_set_var_bool");
        }

        public void SetVar(uint vid, string value)
        {
            ulong h = EnsureOpen();
            using (var buf = new NativeMethods.Utf8StringBuffer(value ?? string.Empty, emptyAsNull: false))
            {
                ThrowIfError(NativeMethods.secs_set_var_str(h, vid, buf.Pointer), h, "secs_set_var_str");
            }
        }

        public void SetVar(uint vid, byte[] data)
        {
            ulong h = EnsureOpen();
            byte[] buf = data ?? Array.Empty<byte>();
            ThrowIfError(
                NativeMethods.secs_set_var_bin(h, vid, buf.Length > 0 ? buf : null, (uint)buf.Length),
                h,
                "secs_set_var_bin");
        }

        public void SetVar(uint vid, SecsItem item)
        {
            if (item == null || !item.IsValid)
            {
                throw new ArgumentNullException(nameof(item));
            }
            ulong h = EnsureOpen();
            int rc = NativeMethods.secs_set_var_item(h, vid, item.DangerousRawPointer);
            GC.KeepAlive(item);
            ThrowIfError(rc, h, "secs_set_var_item");
        }

        public void SetVarsJson(string kvJson)
        {
            if (kvJson == null)
            {
                throw new ArgumentNullException(nameof(kvJson));
            }
            ulong h = EnsureOpen();
            using (var buf = new NativeMethods.Utf8StringBuffer(kvJson))
            {
                ThrowIfError(NativeMethods.secs_set_vars_json(h, buf.Pointer), h, "secs_set_vars_json");
            }
        }

        public string GetVarJson(uint vid)
        {
            ulong h = EnsureOpen();
            ThrowIfError(NativeMethods.secs_get_var_json(h, vid, out IntPtr outPtr), h, "secs_get_var_json");
            return NativeMethods.TakeCString(outPtr);
        }

        /* ---------------- Events, Alarms, States, Terminal ---------------- */

        public void TriggerEvent(uint ceid, string transientDvsJson = null)
        {
            ulong h = EnsureOpen();
            using (var buf = new NativeMethods.Utf8StringBuffer(transientDvsJson))
            {
                ThrowIfError(NativeMethods.secs_trigger_event(h, ceid, buf.Pointer), h, "secs_trigger_event");
            }
        }

        public void SetAlarm(uint alid, bool active)
        {
            ulong h = EnsureOpen();
            ThrowIfError(NativeMethods.secs_set_alarm(h, alid, active ? 1 : 0), h, "secs_set_alarm");
        }

        public void SetControlState(SecsControlState state)
        {
            ulong h = EnsureOpen();
            ThrowIfError(NativeMethods.secs_set_control_state(h, (int)state), h, "secs_set_control_state");
        }

        public void SetProcessState(SecsProcessState state)
        {
            ulong h = EnsureOpen();
            ThrowIfError(NativeMethods.secs_set_process_state(h, (int)state), h, "secs_set_process_state");
        }

        public SecsDriverStates GetStates()
        {
            ulong h = EnsureOpen();
            ThrowIfError(
                NativeMethods.secs_get_states(h, out int comm, out int ctrl, out int proc),
                h,
                "secs_get_states");
            return new SecsDriverStates((SecsCommState)comm, (SecsControlState)ctrl, (SecsProcessState)proc);
        }

        public byte SendTerminal(byte tid, string text)
        {
            ulong h = EnsureOpen();
            using (var buf = new NativeMethods.Utf8StringBuffer(text ?? string.Empty, emptyAsNull: false))
            {
                ThrowIfError(
                    NativeMethods.secs_send_terminal(h, tid, buf.Pointer, out byte ack),
                    h,
                    "secs_send_terminal");
                return ack;
            }
        }

        /* ---------------- Recipes ---------------- */

        public void RecipePut(string ppid, byte[] body)
        {
            if (string.IsNullOrEmpty(ppid))
            {
                throw new ArgumentNullException(nameof(ppid));
            }
            ulong h = EnsureOpen();
            byte[] data = body ?? Array.Empty<byte>();
            using (var bPpid = new NativeMethods.Utf8StringBuffer(ppid))
            {
                ThrowIfError(
                    NativeMethods.secs_recipe_put(h, bPpid.Pointer, data.Length > 0 ? data : null, (uint)data.Length),
                    h,
                    "secs_recipe_put");
            }
        }

        public byte[] RecipeGet(string ppid)
        {
            if (string.IsNullOrEmpty(ppid))
            {
                throw new ArgumentNullException(nameof(ppid));
            }
            ulong h = EnsureOpen();
            using (var bPpid = new NativeMethods.Utf8StringBuffer(ppid))
            {
                ThrowIfError(
                    NativeMethods.secs_recipe_get(h, bPpid.Pointer, out IntPtr outBody, out uint outLen),
                    h,
                    "secs_recipe_get");
                try
                {
                    if (outBody == IntPtr.Zero || outLen == 0)
                    {
                        return Array.Empty<byte>();
                    }
                    byte[] copy = new byte[outLen];
                    Marshal.Copy(outBody, copy, 0, (int)outLen);
                    return copy;
                }
                finally
                {
                    if (outBody != IntPtr.Zero)
                    {
                        NativeMethods.secs_free(outBody);
                    }
                }
            }
        }

        public void RecipeDelete(string ppid)
        {
            if (string.IsNullOrEmpty(ppid))
            {
                throw new ArgumentNullException(nameof(ppid));
            }
            ulong h = EnsureOpen();
            using (var bPpid = new NativeMethods.Utf8StringBuffer(ppid))
            {
                ThrowIfError(NativeMethods.secs_recipe_delete(h, bPpid.Pointer), h, "secs_recipe_delete");
            }
        }

        public string RecipeListJson()
        {
            ulong h = EnsureOpen();
            ThrowIfError(NativeMethods.secs_recipe_list_json(h, out IntPtr outJson), h, "secs_recipe_list_json");
            return NativeMethods.TakeCString(outJson);
        }

        /* ---------------- Operational & Telemetry APIs ---------------- */

        public void SetCommsEnabled(bool enable)
        {
            ulong h = EnsureOpen();
            ThrowIfError(NativeMethods.secs_set_comms_enabled(h, enable ? 1 : 0), h, "secs_set_comms_enabled");
        }

        public bool IsConnected()
        {
            ulong h = EnsureOpen();
            ThrowIfError(NativeMethods.secs_is_connected(h, out int connected), h, "secs_is_connected");
            return connected != 0;
        }

        public string GetSpoolStatusJson()
        {
            ulong h = EnsureOpen();
            ThrowIfError(NativeMethods.secs_get_spool_status(h, out IntPtr outJson), h, "secs_get_spool_status");
            return NativeMethods.TakeCString(outJson);
        }

        public void PurgeSpool()
        {
            ulong h = EnsureOpen();
            ThrowIfError(NativeMethods.secs_purge_spool(h), h, "secs_purge_spool");
        }

        public string GetMetricsJson()
        {
            ulong h = EnsureOpen();
            ThrowIfError(NativeMethods.secs_get_metrics_json(h, out IntPtr outJson), h, "secs_get_metrics_json");
            return NativeMethods.TakeCString(outJson);
        }

        /* ---------------- Equipment-Initiated S2/S7 Active Requests ---------------- */

        public string RequestDateTime()
        {
            ulong h = EnsureOpen();
            ThrowIfError(NativeMethods.secs_request_date_time(h, out IntPtr outTime), h, "secs_request_date_time");
            return NativeMethods.TakeCString(outTime);
        }

        public void SendLoopback(byte[] payload)
        {
            ulong h = EnsureOpen();
            byte[] data = payload ?? Array.Empty<byte>();
            ThrowIfError(
                NativeMethods.secs_send_loopback(h, data.Length > 0 ? data : null, (uint)data.Length),
                h,
                "secs_send_loopback");
        }

        public byte RecipeInquireLoad(string ppid, uint length)
        {
            if (string.IsNullOrEmpty(ppid))
            {
                throw new ArgumentNullException(nameof(ppid));
            }
            ulong h = EnsureOpen();
            using (var bPpid = new NativeMethods.Utf8StringBuffer(ppid))
            {
                ThrowIfError(
                    NativeMethods.secs_recipe_inquire_load(h, bPpid.Pointer, length, out byte ppgnt),
                    h,
                    "secs_recipe_inquire_load");
                return ppgnt;
            }
        }

        public byte RecipeUpload(string ppid, byte[] body)
        {
            if (string.IsNullOrEmpty(ppid))
            {
                throw new ArgumentNullException(nameof(ppid));
            }
            ulong h = EnsureOpen();
            byte[] data = body ?? Array.Empty<byte>();
            using (var bPpid = new NativeMethods.Utf8StringBuffer(ppid))
            {
                ThrowIfError(
                    NativeMethods.secs_recipe_upload(h, bPpid.Pointer, data.Length > 0 ? data : null, (uint)data.Length, out byte ackc7),
                    h,
                    "secs_recipe_upload");
                return ackc7;
            }
        }

        public byte[] RecipeDownload(string ppid)
        {
            if (string.IsNullOrEmpty(ppid))
            {
                throw new ArgumentNullException(nameof(ppid));
            }
            ulong h = EnsureOpen();
            using (var bPpid = new NativeMethods.Utf8StringBuffer(ppid))
            {
                ThrowIfError(
                    NativeMethods.secs_recipe_download(h, bPpid.Pointer, out IntPtr outBody, out uint outLen),
                    h,
                    "secs_recipe_download");
                try
                {
                    if (outBody == IntPtr.Zero || outLen == 0)
                    {
                        return Array.Empty<byte>();
                    }
                    byte[] copy = new byte[outLen];
                    Marshal.Copy(outBody, copy, 0, (int)outLen);
                    return copy;
                }
                finally
                {
                    if (outBody != IntPtr.Zero)
                    {
                        NativeMethods.secs_free(outBody);
                    }
                }
            }
        }

        public void RecipeVerifySend(string ppid, string errorsJson = null)
        {
            if (string.IsNullOrEmpty(ppid))
            {
                throw new ArgumentNullException(nameof(ppid));
            }
            ulong h = EnsureOpen();
            using (var bPpid = new NativeMethods.Utf8StringBuffer(ppid))
            using (var bErrors = new NativeMethods.Utf8StringBuffer(errorsJson))
            {
                ThrowIfError(
                    NativeMethods.secs_recipe_verify_send(h, bPpid.Pointer, bErrors.Pointer),
                    h,
                    "secs_recipe_verify_send");
            }
        }

        /* ---------------- Custom SECS-II ---------------- */

        public void RegisterCustomHandler(byte stream, byte function, bool enable = true)
        {
            ulong h = EnsureOpen();
            ThrowIfError(
                NativeMethods.secs_register_custom_handler(h, stream, function, enable ? 1 : 0),
                h,
                "secs_register_custom_handler");
        }

        public SecsItem SendCustomItem(byte stream, byte function, bool waitReply, SecsItem requestBody)
        {
            ulong h = EnsureOpen();
            IntPtr reqPtr = requestBody != null ? requestBody.DangerousRawPointer : IntPtr.Zero;
            IntPtr replyPtr = IntPtr.Zero;
            int rc = NativeMethods.secs_send_custom_item(
                h,
                stream,
                function,
                waitReply ? 1 : 0,
                reqPtr,
                ref replyPtr);
            GC.KeepAlive(requestBody);
            ThrowIfError(rc, h, "secs_send_custom_item");
            return waitReply && replyPtr != IntPtr.Zero ? SecsItem.Adopt(replyPtr) : null;
        }

        public string SendCustomJson(byte stream, byte function, bool waitReply, string requestTypedJson)
        {
            ulong h = EnsureOpen();
            using (var buf = new NativeMethods.Utf8StringBuffer(requestTypedJson))
            {
                IntPtr replyPtr = IntPtr.Zero;
                ThrowIfError(
                    NativeMethods.secs_send_custom_json(
                        h,
                        stream,
                        function,
                        waitReply ? 1 : 0,
                        buf.Pointer,
                        ref replyPtr),
                    h,
                    "secs_send_custom_json");
                return waitReply ? NativeMethods.TakeCString(replyPtr) : string.Empty;
            }
        }

        /* ---------------- Disposal & Helpers ---------------- */

        private ulong EnsureOpen()
        {
            long raw = Interlocked.Read(ref _handle);
            if (raw == 0)
            {
                throw new ObjectDisposedException(nameof(SecsDriver));
            }
            return unchecked((ulong)raw);
        }

        private static void ThrowIfError(int rc, ulong handle, string op)
        {
            if (rc == (int)SecsErrorCode.Ok)
            {
                return;
            }
            string detail = NativeMethods.TakeCString(NativeMethods.secs_last_error(handle));
            throw new SecsException((SecsErrorCode)rc, string.IsNullOrEmpty(detail) ? $"{op} failed" : detail);
        }

        private void ReleasePinnedCallbacksLocked()
        {
            if (_cbRootHandle.IsAllocated)
            {
                _cbRootHandle.Free();
            }
            _pinnedCallbacks = null;
        }

        private void Dispose(bool disposing)
        {
            long raw = Interlocked.Exchange(ref _handle, 0);
            if (raw != 0)
            {
                ulong h = unchecked((ulong)raw);
                // Clear callbacks BEFORE destroying handle and releasing delegate GC pins.
                try { NativeMethods.secs_clear_callbacks(h, IntPtr.Zero); } catch { }
                try { NativeMethods.secs_destroy(h); } catch { }
            }

            lock (_cbLock)
            {
                ReleasePinnedCallbacksLocked();
            }
        }

        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }
    }
}
