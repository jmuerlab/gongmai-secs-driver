package com.jmuer.gongmai.secs;

/** Error codes matching {@code secs_error_code_t} in {@code secs_driver.h}. */
public enum SecsErrorCode {
    OK(0),
    INVALID_ARG(-1),
    INVALID_HANDLE(-2),
    ABI_MISMATCH(-3),
    LICENSE_REQUIRED(-10),
    LICENSE_INVALID(-11),
    LICENSE_EXPIRED(-12),
    LICENSE_FEATURE(-13),
    LICENSE_QUOTA(-14),
    MODEL_INVALID(-20),
    PERSIST(-21),
    NOT_STARTED(-30),
    ALREADY_STARTED(-31),
    NOT_CONNECTED(-32),
    TIMEOUT(-33),
    VAR_NOT_FOUND(-40),
    TYPE_MISMATCH(-41),
    PROTOCOL(-42),
    UNSUPPORTED(-60),
    INTERNAL(-99);

    private final int code;

    SecsErrorCode(int code) {
        this.code = code;
    }

    public int getCode() {
        return code;
    }

    public static SecsErrorCode fromCode(int code) {
        for (SecsErrorCode v : values()) {
            if (v.code == code) {
                return v;
            }
        }
        return INTERNAL;
    }
}
