using System;

namespace Gongmai.SecsDriver
{
    public enum SecsErrorCode : int
    {
        Ok = 0,
        InvalidArg = -1,
        InvalidHandle = -2,
        AbiMismatch = -3,

        LicenseRequired = -10,
        LicenseInvalid = -11,
        LicenseExpired = -12,
        LicenseFeature = -13,
        LicenseQuota = -14,

        ModelInvalid = -20,
        Persist = -21,

        NotStarted = -30,
        AlreadyStarted = -31,
        NotConnected = -32,
        Timeout = -33,

        VarNotFound = -40,
        TypeMismatch = -41,
        Protocol = -42,
        Unsupported = -60,
        Internal = -99
    }

    public enum SecsFormat : int
    {
        List = 0x00,
        Binary = 0x20,
        Boolean = 0x24,
        Ascii = 0x40,
        Jis8 = 0x44,
        I8 = 0x60,
        I1 = 0x64,
        I2 = 0x68,
        I4 = 0x70,
        F8 = 0x80,
        F4 = 0x90,
        U8 = 0xA0,
        U1 = 0xA4,
        U2 = 0xA8,
        U4 = 0xB0
    }

    public enum SecsCommState : int
    {
        Disabled = 0,
        NotCommunicating = 1,
        Communicating = 2
    }

    public enum SecsControlState : int
    {
        Offline = 0,
        OnlineLocal = 1,
        OnlineRemote = 2,
        EquipmentOffline = 3,
        HostOffline = 4,
        AttemptOnline = 5
    }

    public enum SecsProcessState : int
    {
        Init = 0,
        Idle = 1,
        Setup = 2,
        Ready = 3,
        Executing = 4,
        Paused = 5
    }

    public enum SecsLicenseEvent : int
    {
        Valid = 1,
        Grace = 2,
        Expired = 3,
        Degraded = 4
    }

    public sealed class SecsException : Exception
    {
        public SecsErrorCode Code { get; }
        public string Detail { get; }

        public SecsException(SecsErrorCode code, string detail)
            : base(BuildMessage(code, detail))
        {
            Code = code;
            Detail = detail ?? string.Empty;
        }

        private static string BuildMessage(SecsErrorCode code, string detail)
        {
            string baseMsg = $"SecsException(code={(int)code}/{code})";
            return string.IsNullOrEmpty(detail) ? baseMsg : $"{baseMsg}: {detail}";
        }
    }

    public sealed class SecsDriverStates
    {
        public SecsCommState Comm { get; }
        public SecsControlState Control { get; }
        public SecsProcessState Process { get; }

        public SecsDriverStates(SecsCommState comm, SecsControlState control, SecsProcessState process)
        {
            Comm = comm;
            Control = control;
            Process = process;
        }
    }

    public sealed class SecsInitOptions
    {
        public string ModelConfigPath { get; set; }
        public string ModelConfigInline { get; set; }

        public string LicenseCredential { get; set; }
        public string LicenseFilePath { get; set; }
        public string LicenseDataDir { get; set; }

        public string AddressOverride { get; set; }
        public string StateDbPath { get; set; }
        public string RecipeDir { get; set; }
        public string SmlLogDir { get; set; }
        public string SoftRev { get; set; }
    }

    public sealed class SecsCallbacks
    {
        public Action<SecsCommState, SecsCommState> OnCommStateChanged { get; set; }
        public Action<SecsControlState, SecsControlState> OnControlStateChanged { get; set; }
        public Action<SecsProcessState, SecsProcessState> OnProcessStateChanged { get; set; }

        /// <summary>
        /// Synchronous S2F41/S2F49 handler. Return HCACK (0=OK, 1=Unknown, 2=Cannot perform now, 3=Param invalid).
        /// The provided SecsItem is a borrowed read-only view valid only for the duration of the callback.
        /// </summary>
        public Func<string, string, string, SecsItem, byte> OnRemoteCommand { get; set; }

        /// <summary>
        /// Synchronous S2F15 ECID validation hook. Return EAC (0=OK, 1=Denied, 2=Busy, 3=Out of range).
        /// </summary>
        public Func<uint, string, string, byte> OnEcidValidate { get; set; }

        public Action<uint, string> OnEcidChanged { get; set; }

        /// <summary>
        /// Synchronous recipe action hook (actionType, ppid, bodyBytes). Return SEMI ACK (0=OK).
        /// </summary>
        public Func<string, string, byte[], byte> OnRecipeAction { get; set; }

        /// <summary>
        /// Synchronous S10F3/S10F5 terminal display hook (tid, linesJson). Return ACKC10 (0=OK).
        /// </summary>
        public Func<byte, string, byte> OnTerminalDisplay { get; set; }

        /// <summary>
        /// Synchronous S1F17 Online Request gate. Return true to allow ON-LINE, false to deny (ONLACK=1).
        /// </summary>
        public Func<SecsProcessState, bool> OnOnlineRequestGate { get; set; }

        public Action<SecsLicenseEvent, string> OnLicenseEvent { get; set; }

        /// <summary>
        /// Real-time SML/SECS-II audit hook (direction, stream, function, smlText).
        /// </summary>
        public Action<string, byte, byte, string> OnSmlLog { get; set; }

        /// <summary>
        /// Synchronous S2F31 Date and Time Set hook (timeStr). Return TIACK (0=OK, non-zero=reject).
        /// </summary>
        public Func<string, byte> OnDateTimeSet { get; set; }

        /// <summary>
        /// Synchronous inbound custom SECS-II Primary message handler (registered via RegisterCustomHandler).
        /// </summary>
        public SecsCustomMessageHandler OnCustomMessage { get; set; }
    }

    /// <summary>
    /// Synchronous inbound custom SECS-II Primary message callback delegate.
    /// Return 0 = handled (assign an owned SecsItem to outReplyItem, or null for empty reply),
    /// 1 = unhandled (S9F3/S9F5), 2 = abort (SxF0), &lt;0 = error (S9F7).
    /// When returning 0 with a non-null owned outReplyItem, native ownership transfers to the SDK.
    /// </summary>
    public delegate int SecsCustomMessageHandler(
        byte stream,
        byte function,
        bool waitReply,
        uint systemBytes,
        SecsItem bodyItem,
        string bodyTypedJson,
        out SecsItem outReplyItem);
}
