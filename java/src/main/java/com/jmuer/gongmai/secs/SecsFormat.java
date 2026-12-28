package com.jmuer.gongmai.secs;

/** SEMI E5 SECS-II item format codes matching {@code secs_format_t}. */
public enum SecsFormat {
    LIST(0x00),
    BINARY(0x20),
    BOOLEAN(0x24),
    ASCII(0x40),
    JIS8(0x44),
    I8(0x60),
    I1(0x64),
    I2(0x68),
    I4(0x70),
    F8(0x80),
    F4(0x90),
    U8(0xA0),
    U1(0xA4),
    U2(0xA8),
    U4(0xB0);

    private final int code;

    SecsFormat(int code) {
        this.code = code;
    }

    public int getCode() {
        return code;
    }

    public static SecsFormat fromCode(int code) {
        for (SecsFormat v : values()) {
            if (v.code == code) {
                return v;
            }
        }
        throw new IllegalArgumentException("Unknown SECS format code: 0x" + Integer.toHexString(code));
    }
}
