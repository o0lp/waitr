package com.o0lp.waitr;

/** The condition was not met in time. The cause is the ignored exception of the last attempt, if any. */
public final class WaitTimeoutException extends RuntimeException {
    private static final long serialVersionUID = 1;

    /** Not a part of a serialized exception. */
    private final transient WaitReport report;

    WaitTimeoutException(String message, WaitReport report, Throwable cause) {
        super(message, cause);
        this.report = report;
    }

    /**
     * What the wait saw. Its {@link WaitReport#toBugReport()} can be pasted into a bug tracker.
     *
     * @return the report
     */
    public WaitReport report() {
        return report;
    }
}
