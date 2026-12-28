package com.jmuer.gongmai.secs;

/** Runtime license event codes matching {@code secs_license_event_t}. */
public enum SecsLicenseEvent {
    VALID(1),
    GRACE(2),
    EXPIRED(3),
    DEGRADED(4);

    private final int value;

    SecsLicenseEvent(int value) {
        this.value = value;
    }

    public int getValue() {
        return value;
    }

    public static SecsLicenseEvent fromValue(int v) {
        for (SecsLicenseEvent e : values()) {
            if (e.value == v) {
                return e;
            }
        }
        return DEGRADED;
    }
}
