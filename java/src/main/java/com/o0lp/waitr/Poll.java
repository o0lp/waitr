package com.o0lp.waitr;

import java.time.Duration;
import java.util.Optional;
import java.util.concurrent.TimeUnit;
import java.util.function.Predicate;

/** One wait, and what it has seen so far. */
final class Poll<T> {
    private final Duration timeout;
    private final Duration interval;
    private final String description;
    private final Predicate<? super Exception> ignore;
    private final long start = System.nanoTime();
    private int attempts;
    private boolean hasValue;
    private T value;
    private Throwable lastError;
    private WaitReport report;

    Poll(Duration timeout, Duration interval, String description, Predicate<? super Exception> ignore) {
        this.timeout = timeout;
        this.interval = interval;
        this.description = description;
        this.ignore = ignore;
    }

    <X extends Exception> Poll<T> run(ValueSource<T, X> source, Predicate<? super T> test) throws X {
        boolean matched;
        try {
            matched = poll(source, test);
        } catch (Throwable error) {
            lastError = error;
            finish(false, false);
            throw error;
        }
        finish(matched, !matched);
        return this;
    }

    WaitReport report() {
        return report;
    }

    T valueOrThrow() {
        if (report.succeeded()) return value;
        var message = "Timed out after %ss waiting for %s (attempts: %d)."
                .formatted(Texts.seconds(timeout, 3), description, attempts);
        throw new WaitTimeoutException(message, report, lastError);
    }

    private void finish(boolean succeeded, boolean timedOut) {
        report = new WaitReport(
                description,
                timeout,
                interval,
                Duration.ofNanos(System.nanoTime() - start),
                attempts,
                succeeded,
                timedOut,
                hasValue && !succeeded ? Texts.describeValue(value) : Optional.empty(),
                succeeded ? Optional.empty() : Optional.ofNullable(lastError).map(Texts::describeError));
        WaitRecorder.record(report);
    }

    private <X extends Exception> boolean poll(ValueSource<T, X> source, Predicate<? super T> test) throws X {
        while (true) {
            attempts++;
            var alarm = Alarm.set(left());
            var rang = false;
            T current = null;
            Exception error = null;
            try {
                current = source.get();
            } catch (Exception thrown) {
                error = thrown;
            } finally {
                rang = alarm.stop();
            }
            if (error == null) {
                value = current;
                hasValue = true;
                lastError = null;
                // A test that throws is a mistake in the test, so nothing ignores that.
                if (test.test(current)) return true;
            } else if (!rang) {
                if (!ignore.test(error)) throw Poll.<X>as(error);
                lastError = error;
            }
            if (rang || left() <= 0) return false;
            sleep(Math.min(interval.toNanos(), left()));
        }
    }

    /** The source can only throw X or something unchecked, so this is safe. */
    @SuppressWarnings("unchecked")
    private static <X extends Exception> X as(Exception error) {
        return (X) error;
    }

    /** The nanoseconds that are left. */
    private long left() {
        if (timeout.equals(Waiter.FOREVER)) return Long.MAX_VALUE;
        return timeout.toNanos() - (System.nanoTime() - start);
    }

    private void sleep(long nanoseconds) {
        try {
            TimeUnit.NANOSECONDS.sleep(nanoseconds);
        } catch (InterruptedException error) {
            Thread.currentThread().interrupt();
            var message = "Interrupted while waiting for %s (attempts: %d).".formatted(description, attempts);
            throw new WaitInterruptedException(message, error);
        }
    }
}
