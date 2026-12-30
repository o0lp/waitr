package com.o0lp.waitr;

/** Somebody interrupted the thread between two attempts. The thread is still marked as interrupted. */
public final class WaitInterruptedException extends RuntimeException {
    private static final long serialVersionUID = 1;

    WaitInterruptedException(String message, InterruptedException cause) {
        super(message, cause);
    }
}
