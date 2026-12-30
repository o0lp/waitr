package com.o0lp.waitr;

import static org.junit.jupiter.api.Assertions.assertEquals;
import static org.junit.jupiter.api.Assertions.assertFalse;
import static org.junit.jupiter.api.Assertions.assertInstanceOf;
import static org.junit.jupiter.api.Assertions.assertSame;
import static org.junit.jupiter.api.Assertions.assertThrows;
import static org.junit.jupiter.api.Assertions.assertTrue;

import java.io.IOException;
import java.time.Duration;
import java.util.ArrayDeque;
import java.util.ArrayList;
import java.util.Arrays;
import java.util.List;
import java.util.Map;
import java.util.Optional;
import java.util.concurrent.CountDownLatch;
import java.util.concurrent.Executors;
import java.util.concurrent.atomic.AtomicInteger;
import java.util.concurrent.atomic.AtomicReference;
import org.junit.jupiter.api.Test;
import org.junit.jupiter.api.Timeout;

@Timeout(20)
class WaiterTest {
    record Order(String status) {}

    private static final Waiter PATIENT = Waiter.upTo(Duration.ofSeconds(10)).every(Duration.ofMillis(1));
    private static final Waiter ONCE = Waiter.upTo(Duration.ZERO);

    private static boolean hang() throws InterruptedException {
        Thread.sleep(60_000);
        return true;
    }

    private static Duration timeOf(Runnable action) {
        var start = System.nanoTime();
        action.run();
        return Duration.ofNanos(System.nanoTime() - start);
    }

    @Test
    void theValueComesBack() {
        var orders = new ArrayDeque<>(List.of("New", "Packed", "Shipped"));
        var order = PATIENT.until(
                () -> new Order(orders.remove()), it -> it.status().equals("Shipped"));
        assertEquals("Shipped", order.status());
        var calls = new AtomicInteger();
        assertEquals("found", PATIENT.untilFound(() -> calls.incrementAndGet() < 3 ? null : "found"));
        assertEquals(3, calls.get());
    }

    @Test
    void theTimeIsKept() {
        var waiter = Waiter.upTo(Duration.ofMillis(100)).every(Duration.ofMinutes(1));
        var time = timeOf(() -> {
            var error = assertThrows(WaitTimeoutException.class, () -> waiter.until(() -> false));
            assertEquals("Timed out after 0.1s waiting for the condition (attempts: 2).", error.getMessage());
        });
        assertTrue(time.toMillis() >= 90 && time.toMillis() < 5000, time.toString());
    }

    @Test
    void tryingReturnsTheResultAndHidesNoOtherTimeout() {
        assertTrue(PATIENT.tryUntil(() -> true));
        assertFalse(ONCE.tryUntil(() -> false));
        var inner = ONCE.describedAs("inner");
        var error = assertThrows(
                WaitTimeoutException.class,
                () -> PATIENT.tryUntil(() -> {
                    inner.until(() -> false);
                    return true;
                }));
        assertTrue(error.getMessage().contains("inner"));
    }

    @Test
    void aCallThatHangsIsInterrupted() {
        var waiter = Waiter.upTo(Duration.ofMillis(100)).describedAs("the service");
        var error = assertThrows(WaitTimeoutException.class, () -> waiter.until(WaiterTest::hang));
        assertEquals("Timed out after 0.1s waiting for the service (attempts: 1).", error.getMessage());
        // The interrupt is over, so that the next call of the test works.
        assertFalse(Thread.currentThread().isInterrupted());
    }

    @Test
    void aCallThatSucceedsAtTheLastMomentCounts() {
        var waiter = Waiter.upTo(Duration.ofMillis(50));
        waiter.until(() -> {
            try {
                return hang();
            } catch (InterruptedException late) {
                return true;
            }
        });
        assertFalse(Thread.currentThread().isInterrupted());
    }

    @Test
    void oneAttemptHasTheTimeItNeeds() throws InterruptedException {
        ONCE.until(() -> {
            Thread.sleep(50);
            return true;
        });
    }

    @Test
    void anInterruptFromOutsideEndsTheWait() throws InterruptedException {
        for (Condition<InterruptedException> condition :
                List.<Condition<InterruptedException>>of(() -> false, WaiterTest::hang)) {
            var ready = new CountDownLatch(1);
            var error = new AtomicReference<Exception>();
            var waits = new ArrayList<WaitReport>();
            var thread = new Thread(() -> {
                try (var recorder = WaitRecorder.start(waits::add)) {
                    ready.countDown();
                    Waiter.upTo(Waiter.FOREVER).every(Duration.ofMinutes(1)).until(condition);
                } catch (Exception thrown) {
                    error.set(thrown);
                }
            });
            thread.start();
            ready.await();
            Thread.sleep(50);
            thread.interrupt();
            thread.join();
            var isInterrupt =
                    error.get() instanceof WaitInterruptedException || error.get() instanceof InterruptedException;
            assertTrue(isInterrupt, String.valueOf(error.get()));
            assertFalse(waits.get(0).succeeded() || waits.get(0).timedOut());
        }
    }

    @Test
    void onlySomeExceptionsAreIgnored() throws IOException {
        var calls = new AtomicInteger();
        var waiter = PATIENT.ignoring(IOException.class).ignoring(error -> "busy".equals(error.getMessage()));
        waiter.until(() -> {
            switch (calls.incrementAndGet()) {
                case 1 -> throw new IOException("no answer");
                case 2 -> throw new IllegalStateException("busy");
                default -> {
                    return true;
                }
            }
        });
        assertEquals(3, calls.get());
        assertThrows(
                IllegalStateException.class,
                () -> waiter.until(() -> {
                    throw new IllegalStateException("broken");
                }));
        // An Error, such as a failed assertion, is never ignored.
        var all = PATIENT.ignoring(error -> true);
        assertThrows(
                AssertionError.class,
                () -> all.until(() -> {
                    throw new AssertionError();
                }));
        // A mistake in the test of the value isn't ignored either.
        assertThrows(NullPointerException.class, () -> all.until(() -> (String) null, String::isEmpty));
    }

    @Test
    void impossibleTimesAreRefused() {
        assertThrows(IllegalArgumentException.class, () -> Waiter.upTo(Duration.ofMillis(-1)));
        assertThrows(IllegalArgumentException.class, () -> Waiter.upTo(Duration.ofDays(1_000_000)));
        assertThrows(IllegalArgumentException.class, () -> PATIENT.every(Duration.ZERO));
        assertThrows(IllegalArgumentException.class, () -> PATIENT.every(Waiter.FOREVER));
    }

    @Test
    void valuesAreWrittenSoThatPeopleCanReadThem() {
        var broken = new Object() {
            @Override
            public String toString() {
                throw new IllegalStateException();
            }
        };
        var cases = new ArrayList<Map.Entry<Object, Optional<String>>>();
        cases.add(Map.entry(new Order("Packed"), Optional.of("Order[status=Packed]")));
        cases.add(Map.entry(List.of(new Order("New"), "b"), Optional.of("2 items: Order[status=New], b")));
        cases.add(Map.entry(new Integer[] {1}, Optional.of("1 item: 1")));
        cases.add(Map.entry(Arrays.asList("a", null), Optional.of("2 items: a, null")));
        cases.add(Map.entry(List.of(true), Optional.of("1 item")));
        cases.add(Map.entry(1.5, Optional.of("1.5")));
        cases.add(Map.entry(true, Optional.empty()));
        cases.add(Map.entry(new Object(), Optional.empty()));
        cases.add(Map.entry(broken, Optional.empty()));
        cases.add(Map.entry("x".repeat(2000), Optional.of("x".repeat(1000) + "… (cut)")));
        for (var item : cases) {
            var error = assertThrows(WaitTimeoutException.class, () -> ONCE.until(item::getKey, value -> false));
            assertEquals(item.getValue(), error.report().lastValue());
        }
        var nothing = assertThrows(WaitTimeoutException.class, () -> ONCE.untilFound(() -> null));
        assertEquals(Optional.of("null"), nothing.report().lastValue());
    }

    @Test
    void eachRecordingHasItsOwnWaits() throws Exception {
        var pool = Executors.newFixedThreadPool(2);
        try {
            var names = List.of("a", "b");
            var results = pool.invokeAll(names.stream()
                    .map(name -> (java.util.concurrent.Callable<List<String>>) () -> {
                        try (var recorder = WaitRecorder.start()) {
                            for (var count = 0; count < 3; count++)
                                ONCE.describedAs(name).until(() -> true);
                            // A thread that the test starts belongs to it.
                            var thread = new Thread(() -> ONCE.describedAs(name).until(() -> true));
                            thread.start();
                            thread.join();
                            return recorder.waits().stream()
                                    .map(WaitReport::description)
                                    .toList();
                        }
                    })
                    .toList());
            assertEquals(List.of("a", "a", "a", "a"), results.get(0).get());
            assertEquals(List.of("b", "b", "b", "b"), results.get(1).get());
        } finally {
            pool.shutdown();
        }
    }

    @Test
    void aRecordingInsideAnotherOneTakesItsPlace() {
        try (var outer = WaitRecorder.start()) {
            try (var inner = WaitRecorder.start()) {
                ONCE.until(() -> true);
                assertEquals(1, inner.waits().size());
            }
            assertEquals(0, outer.waits().size());
            ONCE.until(() -> true);
            assertEquals(1, outer.waits().size());
        }
    }

    @Test
    void aSetupGetsTheWaitsOutsideOfARecorder() {
        var waits = new ArrayList<String>();
        var stop = WaitRecorder.recordAll(it -> waits.add(it.description()));
        try (var recorder = WaitRecorder.start()) {
            ONCE.describedAs("inside").until(() -> true);
        }
        ONCE.describedAs("outside").until(() -> true);
        stop.run();
        ONCE.describedAs("later").until(() -> true);
        assertEquals(List.of("outside"), waits);
    }

    @Test
    void theCauseIsTheLastIgnoredException() {
        var busy = new IllegalStateException("busy");
        var error = assertThrows(
                WaitTimeoutException.class,
                () -> ONCE.ignoring(IllegalStateException.class).until(() -> {
                    throw busy;
                }));
        assertSame(busy, assertInstanceOf(IllegalStateException.class, error.getCause()));
        assertEquals(Optional.of("IllegalStateException: busy"), error.report().lastError());
    }
}
