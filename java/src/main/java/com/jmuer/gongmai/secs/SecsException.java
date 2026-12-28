package com.jmuer.gongmai.secs;

/** Exception thrown when a native Gongmai SECS/GEM Driver C ABI call returns an error code. */
public class SecsException extends RuntimeException {
    private static final long serialVersionUID = 1L;

    private final SecsErrorCode code;
    private final int rawCode;

    public SecsException(int rawCode, String message) {
        super(message + " (code=" + rawCode + ", " + SecsErrorCode.fromCode(rawCode) + ")");
        this.rawCode = rawCode;
        this.code = SecsErrorCode.fromCode(rawCode);
    }

    public SecsErrorCode getCode() {
        return code;
    }

    public int getRawCode() {
        return rawCode;
    }
}
