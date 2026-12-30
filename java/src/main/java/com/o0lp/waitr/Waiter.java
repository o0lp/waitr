package com.o0lp.waitr;

import java.time.Duration;
import java.util.Objects;
import java.util.function.Predicate;

/**
 * Checks a condition until it is met, and when time runs out says what was awaited and what it saw last.
 *
 * <pre>{@code
 * Order order = Waiter.upTo(Duration.ofSeconds(30))
 *         .describedAs("order 42 to ship")
 *         .until(() -> shop.getOrder(42), it -> it.status().equals("Shipped"));
 * }</pre>
 *
 * <p>There is always at least one attempt. The condition runs in your own thread. When time runs out during an attempt,
 * the thread is interrupted, which ends calls that wait, such as a request of {@code HttpClient}. A call that ignores
 * interrupts runs to its end. With a timeout of zero there is one attempt, which takes as long as it needs.
 *
 * <p>A waiter never changes, so it can be kept in a constant and used by several threads.
 */
public final class Waiter {
    /** Waits without an end. Use it only when something else limits the test. */
    public static final Duration FOREVER = Duration.ofSeconds(Long.MAX_VALUE);

    private static final Duration LONGEST = Duration.ofNanos(Long.MAX_VALUE / 2);

    private final Duration timeout;
    private final Duration interval;
    private final String description;
    private final Predicate<? super Exception> ignore;

    private Waiter(Duration timeout, Duration interval, String description, Predicate<? super Exception> ignore) {
        this.timeout = timeout;
        this.interval = interval;
        this.description = description;
        this.ignore = ignore;
    }

    /**
     * Makes a waiter that checks every 200 milliseconds.
     *
     * @param timeout the longest wait, or {@link #FOREVER}
     * @return the waiter
     */
    public static Waiter upTo(Duration timeout) {
        if (timeout.isNegative() || timeout.compareTo(LONGEST) > 0 && !timeout.equals(FOREVER))
            throw new IllegalArgumentException("The timeout has to be 0 or more, or FOREVER, not " + timeout + ".");
        return new Waiter(timeout, Duration.ofMillis(200), "", error -> false);
    }

    /**
     * Sets the time between two attempts.
     *
     * @param interval at least a millisecond
     * @return a new waiter
     */
    public Waiter every(Duration interval) {
        if (interval.compareTo(Duration.ofMillis(1)) < 0 || interval.compareTo(LONGEST) > 0)
            throw new IllegalArgumentException("The interval has to be at least a millisecond, not " + interval + ".");
        return new Waiter(timeout, interval, description, ignore);
    }

    /**
     * Says what the wait is for. It is in the message of a timeout, so put no secret in it.
     *
     * @param description such as "order 42 to ship"
     * @return a new waiter
     */
    public Waiter describedAs(String description) {
        return new Waiter(timeout, interval, description.strip(), ignore);
    }

    /**
     * Makes an exception of this type count as an attempt that did not succeed. Keep it narrow. All others end the wait
     * at once.
     *
     * @param type the type, which includes its subclasses
     * @return a new waiter, which also ignores what this one ignores
     */
    public Waiter ignoring(Class<? extends Exception> type) {
        return ignoring(type::isInstance);
    }

    /**
     * Makes some exceptions count as an attempt that did not succeed. Keep it narrow. All others end the wait at once.
     *
     * @param test says whether to ignore an exception
     * @return a new waiter, which also ignores what this one ignores
     */
    public Waiter ignoring(Predicate<? super Exception> test) {
        Objects.requireNonNull(test);
        var before = ignore;
        return new Waiter(timeout, interval, description, error -> before.test(error) || test.test(error));
    }

    /**
     * Waits until the condition is true.
     *
     * @param <X> what the condition can throw
     * @param condition is called for each attempt
     * @throws X what the condition throws, unless it is ignored
     * @throws WaitTimeoutException when time ran out
     */
    public <X extends Exception> void until(Condition<X> condition) throws X {
        Objects.requireNonNull(condition);
        this.<Boolean, X>run("the condition", condition::check, value -> value).valueOrThrow();
    }

    /**
     * Waits for a value that passes a test. The report of a timeout shows the last one that did not.
     *
     * @param <T> the type of the value
     * @param <X> what reading the value can throw
     * @param source is called for each attempt
     * @param test says whether this is the value to wait for
     * @return the first value that passes
     * @throws X what reading the value throws, unless it is ignored
     * @throws WaitTimeoutException when time ran out
     */
    public <T, X extends Exception> T until(ValueSource<T, X> source, Predicate<? super T> test) throws X {
        Objects.requireNonNull(source);
        Objects.requireNonNull(test);
        return run("the condition", source, test).valueOrThrow();
    }

    /**
     * Waits for a value that isn't null.
     *
     * @param <T> the type of the value
     * @param <X> what reading the value can throw
     * @param source is called for each attempt
     * @return the first value that isn't null
     * @throws X what reading the value throws, unless it is ignored
     * @throws WaitTimeoutException when time ran out
     */
    public <T, X extends Exception> T untilFound(ValueSource<T, X> source) throws X {
        return until(source, Objects::nonNull);
    }

    /**
     * Waits until the condition is false.
     *
     * @param <X> what the condition can throw
     * @param condition is called for each attempt
     * @throws X what the condition throws, unless it is ignored
     * @throws WaitTimeoutException when time ran out
     */
    public <X extends Exception> void whileTrue(Condition<X> condition) throws X {
        Objects.requireNonNull(condition);
        this.<Boolean, X>run("the condition to end", condition::check, value -> !value)
                .valueOrThrow();
    }

    /**
     * As {@link #until(Condition)}, but running out of time is no exception.
     *
     * @param <X> what the condition can throw
     * @param condition is called for each attempt
     * @return whether the condition was met
     * @throws X what the condition throws, unless it is ignored
     */
    public <X extends Exception> boolean tryUntil(Condition<X> condition) throws X {
        Objects.requireNonNull(condition);
        return this.<Boolean, X>run("the condition", condition::check, value -> value)
                .report()
                .succeeded();
    }

    private <T, X extends Exception> Poll<T> run(
            String description, ValueSource<T, X> source, Predicate<? super T> test) throws X {
        var name = this.description.isEmpty() ? description : this.description;
        return new Poll<T>(timeout, interval, name, ignore).run(source, test);
    }
}
