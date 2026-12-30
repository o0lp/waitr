package com.o0lp.waitr;

import java.util.concurrent.Future;
import java.util.concurrent.ScheduledThreadPoolExecutor;
import java.util.concurrent.TimeUnit;

/** Interrupts the thread that set it when time is up, so that a call that waits ends. */
final class Alarm {
    private static final ScheduledThreadPoolExecutor CLOCK = createClock();

    private final Thread thread = Thread.currentThread();
    private Future<?> timer;
    private boolean stopped;
    private boolean rang;

    private Alarm() {}

    private static ScheduledThreadPoolExecutor createClock() {
        var clock = new ScheduledThreadPoolExecutor(1, task -> {
            var thread = new Thread(task, "waitr-clock");
            thread.setDaemon(true);
            return thread;
        });
        clock.setRemoveOnCancelPolicy(true);
        return clock;
    }

    /** Without time, or without an end, it never rings. */
    static Alarm set(long nanoseconds) {
        var alarm = new Alarm();
        if (nanoseconds > 0 && nanoseconds < Long.MAX_VALUE)
            alarm.timer = CLOCK.schedule(alarm::ring, nanoseconds, TimeUnit.NANOSECONDS);
        return alarm;
    }

    private synchronized void ring() {
        if (stopped) return;
        rang = true;
        thread.interrupt();
    }

    /** Stops it, and says whether it rang. The code after the attempt never sees an interrupt of this alarm. */
    synchronized boolean stop() {
        stopped = true;
        if (timer != null) timer.cancel(false);
        if (rang) Thread.interrupted();
        return rang;
    }
}
