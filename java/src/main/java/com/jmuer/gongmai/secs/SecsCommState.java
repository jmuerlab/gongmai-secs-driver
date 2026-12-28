package com.jmuer.gongmai.secs;

/** GEM Communication state matching {@code secs_comm_state_t}. */
public enum SecsCommState {
    DISABLED(0),
    NOT_COMMUNICATING(1),
    COMMUNICATING(2);

    private final int value;

    SecsCommState(int value) {
        this.value = value;
    }

    public int getValue() {
        return value;
    }

    public static SecsCommState fromValue(int v) {
        for (SecsCommState s : values()) {
            if (s.value == v) {
                return s;
            }
        }
        return DISABLED;
    }
}
