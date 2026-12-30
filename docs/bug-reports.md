# Bug reports

Since 1.2, each timeout from `Wait` and `Waiter` carries a report that can be pasted into a bug
tracker without editing. The exception, its message and its timing are the same as before.

```csharp
using Waitr;
using Waitr.Diagnostics;

var waiter = new Waiter(TimeSpan.FromSeconds(30), TimeSpan.FromMilliseconds(200))
{
    Description = "order 42 to ship",
};
try
{
    await waiter.UntilValueAsync(token => orders.GetAsync(42, token), order => order.Status == "Shipped");
}
catch (TimeoutException exception)
{
    Console.WriteLine(WaitReport.From(exception)?.ToBugReport());
    throw;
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
Order { Status = Packed, Number = 42 }
```
````

## Get a good report

- **Give the wait a `Description`.** Without one, the report can only say "the condition". It completes
  "waiting for ...".
- **Wait for a value, not for true or false.** `UntilValueAsync` lets the report show the last value.
  "It was still Packed" explains more than "it was false".
- **Return a record, a text, a number or a list.** A class without its own `ToString` has no text, so the report
  leaves its value out. A list shows its first 10 items, and a text is cut at 1000 characters.
- An exception that `IgnoreException` accepted is shown as the last error, when the last completed attempt threw it.

The last value and the last error are **not masked**. Do not wait for a value that contains a secret, or keep the
report out of your logs then.

## Record every wait of a test

```csharp
var waits = new List<WaitReport>();
using (WaitRecorder.Start(waits.Add))
{
    // Every wait of this test, also one that succeeded or was cancelled.
}
```

- Nothing is recorded unless a test asks for it.
- Tests that run in parallel don't see each other's waits. When one test waits for several things at once, use a
  thread-safe collection.
- `ToString()` writes a wait as one line for a log: `Waited for order 42 to ship: timed out after 30 s, 148 attempts.`
- `Wait.DelayAsync`, `TaskOperations`, and the waits of the Selenium and Playwright packages are not recorded, because
  Selenium and Playwright write their own messages.

[Softly.Automation](https://automation-framework.o0lp.com) 0.8 does this for each test, and puts the waits
into the bug report of a failed test. No code is needed there.
