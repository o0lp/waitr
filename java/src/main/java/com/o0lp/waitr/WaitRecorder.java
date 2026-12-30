package com.o0lp.waitr;

import java.util.ArrayList;
import java.util.List;
import java.util.concurrent.CopyOnWriteArrayList;
import java.util.function.Consumer;

/**
 * Lists every wait of a test, also one that succeeded or was interrupted.
 *
 * <pre>{@code
 * try (var recorder = WaitRecorder.start()) {
 *     runTheCheckout();
 *     recorder.waits().forEach(System.out::println);
 * }
 * }</pre>
 *
 * <p>It sees the waits of its own thread and of the threads that this one starts later, so tests that run at the same
 * time don't see each other's waits. A thread of a pool that existed before isn't seen. A recording inside another one
 * takes its place until it ends.
 */
public final class WaitRecorder implements AutoCloseable {
    private static final InheritableThreadLocal<WaitRecorder> CURRENT = new InheritableThreadLocal<>();
    private static final List<Consumer<? super WaitReport>> LISTENERS = new CopyOnWriteArrayList<>();

    private final WaitRecorder outer = CURRENT.get();
    private final List<WaitReport> waits = new ArrayList<>();
    private final Consumer<? super WaitReport> onWait;
    private volatile boolean closed;

    private WaitRecorder(Consumer<? super WaitReport> onWait) {
        this.onWait = onWait;
    }

    /**
     * Starts to record.
     *
     * @return the recorder, to close at the end of the test
     */
    public static WaitRecorder start() {
        return start(wait -> {});
    }

    /**
     * Starts to record, and calls a function for each wait when it ends.
     *
     * @param onWait gets each wait
     * @return the recorder, to close at the end of the test
     */
    public static WaitRecorder start(Consumer<? super WaitReport> onWait) {
        var recorder = new WaitRecorder(onWait);
        CURRENT.set(recorder);
        return recorder;
    }

    /**
     * Calls a function for every wait of the process, for the setup of a test framework. It doesn't see the ones that
     * a recorder of a test gets.
     *
     * @param onWait gets each wait
     * @return stops it
     */
    public static Runnable recordAll(Consumer<? super WaitReport> onWait) {
        LISTENERS.add(onWait);
        return () -> LISTENERS.remove(onWait);
    }

    static void record(WaitReport wait) {
        var recorder = CURRENT.get();
        // A thread of the test can outlive its recording.
        if (recorder == null || recorder.closed) {
            LISTENERS.forEach(it -> it.accept(wait));
            return;
        }
        synchronized (recorder.waits) {
            recorder.waits.add(wait);
        }
        recorder.onWait.accept(wait);
    }

    /**
     * The waits so far, in the order in which they ended.
     *
     * @return a copy of the list
     */
    public List<WaitReport> waits() {
        synchronized (waits) {
            return List.copyOf(waits);
        }
    }

    /** Ends the recording. Close it in the thread that started it. */
    @Override
    public void close() {
        closed = true;
        if (CURRENT.get() != this) return;
        if (outer == null) CURRENT.remove();
        else CURRENT.set(outer);
    }
}
