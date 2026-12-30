# Waitr for Java

Tests that sleep are slow or flaky. Waitr checks a condition until it is met, and when time runs out it says what was awaited and what it saw last.

> **Not released yet.** The package will be `com.o0lp:waitr` on Maven Central. Until then, build it from a copy of this repository: run `mvn install` in `java`.

```xml
<dependency>
  <groupId>com.o0lp</groupId>
  <artifactId>waitr</artifactId>
  <version>0.1.0</version>
  <scope>test</scope>
</dependency>
```

```java
import com.o0lp.waitr.Waiter;

Order order = Waiter.upTo(Duration.ofSeconds(30))
        .describedAs("order 42 to be paid")
        .untilFound(() -> shop.findPaidOrder(42));
```

It returns the first value that isn't null. When time runs out, it throws a `WaitTimeoutException`:

```text
Timed out after 30s waiting for order 42 to be paid (attempts: 148).
```

Waitr needs Java 17 or later and no other library. It works with JUnit, TestNG and every other test framework.

## A timeout you can paste into a bug

Wait for a value that passes a test, and the exception can also say what it saw last:

```java
try {
    Waiter.upTo(Duration.ofSeconds(30))
            .describedAs("order 42 to ship")
            .until(() -> shop.getOrder(42), order -> order.status().equals("Shipped"));
} catch (WaitTimeoutException error) {
    System.out.println(error.report().toBugReport());
    throw error;
}
```

````markdown
# Timed out waiting for order 42 to ship

## Steps to reproduce

Wait for order 42 to ship, for at most 30 s. Check every 200 ms.

## Expected result

The wait for order 42 to ship succeeds within 30 s.

## Actual result

The wait timed out after 30 s, 148 attempts.

**Last value:**

```text
Order[number=42, status=Packed]
```
````

`WaitRecorder` lists every wait of a test, also the ones that succeeded:

```java
try (var recorder = WaitRecorder.start()) {
    runTheCheckout();
    recorder.waits().forEach(System.out::println); // Waited for order 42 to ship: succeeded after 4.2 s, 21 attempts.
}
```

The last value and the last error are **not masked**. Don't wait for a value that has a secret in it, or keep the report out of your logs then.

## The methods

A `Waiter` never changes, so keep one with your usual times in a constant.

| Method | What it does |
|---|---|
| `Waiter.upTo(timeout)` | The longest wait. `Waiter.FOREVER` has no end. |
| `every(interval)` | The time between two attempts, 200 milliseconds by default |
| `describedAs(text)` | What the wait is for. It is in the exception, so put no secret in it. |
| `ignoring(type)`, `ignoring(test)` | Which exceptions count as an attempt that did not succeed |
| `until(condition)` | Waits until the condition is true |
| `until(source, test)` | Waits for a value that passes the test, and returns it |
| `untilFound(source)` | Waits for a value that isn't null, and returns it |
| `whileTrue(condition)` | Waits until the condition is false |
| `tryUntil(condition)` | Returns `true` or `false`, for a condition that may stay unmet |

## Good to know

- **Exceptions show at once.** Only one that `ignoring` accepts counts as an attempt. Keep it narrow, for example `ignoring(ConnectException.class)` while a server starts. The last ignored exception is the cause of the timeout.
- **Checked exceptions need no wrapping.** When the condition throws an `IOException`, so does the wait.
- **There is always one attempt,** also with a timeout of zero.
- **A call that hangs is interrupted** when time runs out, for example `HttpClient.send` or `Thread.sleep`. A call that ignores interrupts runs to its end. The condition always runs in the thread of your test.
- **In Playwright and Selenium,** prefer their own waits for what is on the page. Use Waitr for the rest, such as an order in a database.

## Working on it

```shell
cd java
mvn spotless:check verify
```

[`spec/`](https://github.com/o0lp/waitr/tree/main/spec) has the cases that Waitr must pass in every language. Read it before you change how a wait works.
