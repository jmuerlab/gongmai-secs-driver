package com.jmuer.gongmai.secs;

/** GEM Control state matching {@code secs_control_state_t}. */
public enum SecsControlState {
    OFFLINE(0),
    ONLINE_LOCAL(1),
    ONLINE_REMOTE(2),
    EQUIPMENT_OFFLINE(3),
    HOST_OFFLINE(4),
    ATTEMPT_ONLINE(5);

    private final int value;

    SecsControlState(int value) {
        this.value = value;
    }

    public int getValue() {
        return value;
    }

    public static SecsControlState fromValue(int v) {
        for (SecsControlState s : values()) {
            if (s.value == v) {
                return s;
            }
        }
        return OFFLINE;
    }
}
