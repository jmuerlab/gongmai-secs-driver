package com.jmuer.gongmai.secs;

/** GEM Processing state matching {@code secs_process_state_t}. */
public enum SecsProcessState {
    INIT(0),
    IDLE(1),
    SETUP(2),
    READY(3),
    EXECUTING(4),
    PAUSED(5);

    private final int value;

    SecsProcessState(int value) {
        this.value = value;
    }

    public int getValue() {
        return value;
    }

    public static SecsProcessState fromValue(int v) {
        for (SecsProcessState s : values()) {
            if (s.value == v) {
                return s;
            }
        }
        return INIT;
    }
}
