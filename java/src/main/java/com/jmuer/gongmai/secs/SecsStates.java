package com.jmuer.gongmai.secs;

/** Immutable snapshot of GEM Comm, Control, and Processing states. */
public final class SecsStates {
    private final SecsCommState commState;
    private final SecsControlState controlState;
    private final SecsProcessState processState;

    public SecsStates(SecsCommState commState, SecsControlState controlState, SecsProcessState processState) {
        this.commState = commState;
        this.controlState = controlState;
        this.processState = processState;
    }

    public SecsCommState getCommState() {
        return commState;
    }

    public SecsControlState getControlState() {
        return controlState;
    }

    public SecsProcessState getProcessState() {
        return processState;
    }

    @Override
    public String toString() {
        return "SecsStates{comm=" + commState + ", control=" + controlState + ", process=" + processState + "}";
    }
}
