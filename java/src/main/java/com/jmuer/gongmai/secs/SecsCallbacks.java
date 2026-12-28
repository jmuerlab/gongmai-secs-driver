package com.jmuer.gongmai.secs;

/**
 * Unified callback configuration for {@link SecsDriver}.
 *
 * <p>Synchronous return codes directly drive SECS-II Secondary replies (HCACK / EAC / ACKC7 /
 * ACKC10 / TIACK). Re-entrant calls to {@link SecsDriver#triggerEvent} or {@link SecsDriver#setAlarm}
 * inside inbound callbacks are safely deferred by the runtime so the Secondary reply transmits first.
 */
public final class SecsCallbacks {

    @FunctionalInterface
    public interface CommStateHandler {
        void onChanged(SecsCommState from, SecsCommState to);
    }

    @FunctionalInterface
    public interface ControlStateHandler {
        void onChanged(SecsControlState from, SecsControlState to);
    }

    @FunctionalInterface
    public interface ProcessStateHandler {
        void onChanged(SecsProcessState from, SecsProcessState to);
    }

    @FunctionalInterface
    public interface RemoteCommandHandler {
        /** Return HCACK (0=Confirmed, 1=Unknown, 2=CannotDoNow, 3=InvalidParam, 4=Async, 6=Rejected). */
        int onRemoteCommand(String rcmd, String objspec, String paramsJson, SecsItem paramsItem);
    }

    @FunctionalInterface
    public interface EcidValidateHandler {
        /** Return EAC (0=OK, 1=Denied, 2=Busy, 3=OutOfRange). */
        int onValidate(long ecid, String currentValueJson, String newValueJson);
    }

    @FunctionalInterface
    public interface EcidChangedHandler {
        void onChanged(long ecid, String newValueJson);
    }

    @FunctionalInterface
    public interface RecipeActionHandler {
        /** Return ACKC7 / PPGNT (0=Accepted). */
        int onRecipeAction(String actionType, String ppid, byte[] body);
    }

    @FunctionalInterface
    public interface TerminalDisplayHandler {
        /** Return ACKC10 (0=Accepted). */
        int onTerminalDisplay(int tid, String linesJson);
    }

    @FunctionalInterface
    public interface OnlineRequestGateHandler {
        /** Return true to allow Host S1F17 Online request, false to deny. */
        boolean allowOnline(SecsProcessState processState);
    }

    @FunctionalInterface
    public interface LicenseEventHandler {
        void onLicenseEvent(SecsLicenseEvent event, String detailJson);
    }

    @FunctionalInterface
    public interface SmlLogHandler {
        void onSmlLog(String direction, int stream, int function, String smlText);
    }

    @FunctionalInterface
    public interface DateTimeSetHandler {
        /** Return TIACK (0=OK, non-zero=Reject). */
        int onDateTimeSet(String timeStr);
    }

    /** Result returned by {@link CustomMessageHandler}. */
    public static final class CustomReply {
        private final int statusCode;
        private final SecsItem replyItem;

        private CustomReply(int statusCode, SecsItem replyItem) {
            this.statusCode = statusCode;
            this.replyItem = replyItem;
        }

        /** Handled (code=0) with optional owned {@link SecsItem} reply body (ownership transfers to runtime). */
        public static CustomReply handled(SecsItem replyItem) {
            return new CustomReply(0, replyItem);
        }

        /** Handled (code=0) with empty reply body. */
        public static CustomReply handledEmpty() {
            return new CustomReply(0, null);
        }

        /** Unhandled (code=1): fall through to standard S9F3/S9F5. */
        public static CustomReply unhandled() {
            return new CustomReply(1, null);
        }

        /** Abort (code=2): send SxF0 if W-bit is set. */
        public static CustomReply abort() {
            return new CustomReply(2, null);
        }

        /** Error (code=-1): send S9F7 if W-bit is set. */
        public static CustomReply error() {
            return new CustomReply(-1, null);
        }

        public int getStatusCode() {
            return statusCode;
        }

        public SecsItem getReplyItem() {
            return replyItem;
        }
    }

    @FunctionalInterface
    public interface CustomMessageHandler {
        CustomReply onCustomMessage(int stream, int function, boolean waitReply, long systemBytes,
                                    SecsItem bodyItem, String bodyTypedJson);
    }

    final CommStateHandler onCommStateChanged;
    final ControlStateHandler onControlStateChanged;
    final ProcessStateHandler onProcessStateChanged;
    final RemoteCommandHandler onRemoteCommand;
    final EcidValidateHandler onEcidValidate;
    final EcidChangedHandler onEcidChanged;
    final RecipeActionHandler onRecipeAction;
    final TerminalDisplayHandler onTerminalDisplay;
    final OnlineRequestGateHandler onOnlineRequestGate;
    final LicenseEventHandler onLicenseEvent;
    final SmlLogHandler onSmlLog;
    final DateTimeSetHandler onDateTimeSet;
    final CustomMessageHandler onCustomMessage;

    private SecsCallbacks(Builder b) {
        this.onCommStateChanged = b.onCommStateChanged;
        this.onControlStateChanged = b.onControlStateChanged;
        this.onProcessStateChanged = b.onProcessStateChanged;
        this.onRemoteCommand = b.onRemoteCommand;
        this.onEcidValidate = b.onEcidValidate;
        this.onEcidChanged = b.onEcidChanged;
        this.onRecipeAction = b.onRecipeAction;
        this.onTerminalDisplay = b.onTerminalDisplay;
        this.onOnlineRequestGate = b.onOnlineRequestGate;
        this.onLicenseEvent = b.onLicenseEvent;
        this.onSmlLog = b.onSmlLog;
        this.onDateTimeSet = b.onDateTimeSet;
        this.onCustomMessage = b.onCustomMessage;
    }

    public static Builder builder() {
        return new Builder();
    }

    public static final class Builder {
        private CommStateHandler onCommStateChanged;
        private ControlStateHandler onControlStateChanged;
        private ProcessStateHandler onProcessStateChanged;
        private RemoteCommandHandler onRemoteCommand;
        private EcidValidateHandler onEcidValidate;
        private EcidChangedHandler onEcidChanged;
        private RecipeActionHandler onRecipeAction;
        private TerminalDisplayHandler onTerminalDisplay;
        private OnlineRequestGateHandler onOnlineRequestGate;
        private LicenseEventHandler onLicenseEvent;
        private SmlLogHandler onSmlLog;
        private DateTimeSetHandler onDateTimeSet;
        private CustomMessageHandler onCustomMessage;

        public Builder onCommStateChanged(CommStateHandler h) {
            this.onCommStateChanged = h;
            return this;
        }

        public Builder onControlStateChanged(ControlStateHandler h) {
            this.onControlStateChanged = h;
            return this;
        }

        public Builder onProcessStateChanged(ProcessStateHandler h) {
            this.onProcessStateChanged = h;
            return this;
        }

        public Builder onRemoteCommand(RemoteCommandHandler h) {
            this.onRemoteCommand = h;
            return this;
        }

        public Builder onEcidValidate(EcidValidateHandler h) {
            this.onEcidValidate = h;
            return this;
        }

        public Builder onEcidChanged(EcidChangedHandler h) {
            this.onEcidChanged = h;
            return this;
        }

        public Builder onRecipeAction(RecipeActionHandler h) {
            this.onRecipeAction = h;
            return this;
        }

        public Builder onTerminalDisplay(TerminalDisplayHandler h) {
            this.onTerminalDisplay = h;
            return this;
        }

        public Builder onOnlineRequestGate(OnlineRequestGateHandler h) {
            this.onOnlineRequestGate = h;
            return this;
        }

        public Builder onLicenseEvent(LicenseEventHandler h) {
            this.onLicenseEvent = h;
            return this;
        }

        public Builder onSmlLog(SmlLogHandler h) {
            this.onSmlLog = h;
            return this;
        }

        public Builder onDateTimeSet(DateTimeSetHandler h) {
            this.onDateTimeSet = h;
            return this;
        }

        public Builder onCustomMessage(CustomMessageHandler h) {
            this.onCustomMessage = h;
            return this;
        }

        public SecsCallbacks build() {
            return new SecsCallbacks(this);
        }
    }
}
