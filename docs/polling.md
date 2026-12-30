# Polling and task operations

## Conditions and timeouts

`Wait.TryUntilAsync` returns `true` when the synchronous predicate succeeds
and `false` on timeout. `Wait.UntilAsync` and `Wait.WhileAsync` throw
`TimeoutException` instead. A zero timeout evaluates the synchronous condition
once; `Timeout.InfiniteTimeSpan` waits without a deadline.

```csharp
await Wait.WhileAsync(
    () => service.IsBusy,
    TimeSpan.FromSeconds(30),
    TimeSpan.FromMilliseconds(200),
    cancellationToken);
```

The poll interval must be between one millisecond and 2,147,483,647
milliseconds. A finite timeout must be nonnegative and no greater than
2,147,483,647 milliseconds. Predicate exceptions and cancellation propagate.
Synchronous predicates cannot be interrupted while executing and a successful
predicate can finish after the deadline. The first call occurs on the caller's
context; subsequent calls are not guaranteed to use it.

## Waiter

`Waiter` (since 1.1) holds a timeout and interval and has the same polling methods as
`Wait`, with more control over conditions and failures.

```csharp
var waiter = new Waiter(TimeSpan.FromSeconds(30), TimeSpan.FromMilliseconds(200))
{
    Description = "the API to become healthy",
    IgnoreException = error => error is HttpRequestException,
};

await waiter.UntilAsync(async token =>
{
    using var response = await client.GetAsync("/health", token);
    return response.IsSuccessStatusCode;
}, cancellationToken);
```

- **Asynchronous conditions.** `TryUntilAsync`, `UntilAsync` and `WhileAsync` accept
  `Func<CancellationToken, Task<bool>>` as well as `Func<bool>`. Pass the token on,
  because it is what lets the timeout interrupt a call in progress.
- **`Description`** completes the timeout message:
  `Timed out after 00:00:30 waiting for the API to become healthy (attempts: 148).`
  Do not put secrets in it, since the message usually reaches test logs.
- For a report with the last value, see [Bug reports](bug-reports.md).
- **`IgnoreException`** returns true for exceptions that count as an unsuccessful
  attempt. If the last completed attempt threw one, it is the `InnerException` of
  the `TimeoutException`. Keep the filter narrow so real failures still surface at
  once. It never suppresses caller cancellation.

`Waiter` validates its durations when it is created, using the limits above.
A wait reads the settings when it starts, so one instance can be shared.
Synchronous conditions keep the soft deadline described above. Asynchronous ones
follow the `UntilValueAsync` rules below.

## Asynchronous values

```csharp
var status = await Wait.UntilValueAsync(
    token => service.GetStatusAsync(token),
    value => value.IsReady,
    TimeSpan.FromSeconds(30),
    TimeSpan.FromMilliseconds(200),
    cancellationToken);
```

The method returns the first matching value, throws `TimeoutException` on
timeout, and propagates provider and predicate exceptions. The provider must
honor its token to interrupt an in-flight call. Caller cancellation takes
precedence over timeout when both are observed. A zero timeout may expire
before the provider is called.

`Wait.DelayAsync(duration, cancellationToken)` delegates to `Task.Delay`;
it does not block the calling thread.

## Asynchronous actions over a collection

`TaskOperations.ForEachAsync(items, action)` snapshots the input, invokes an
action for each item, and awaits all actions. Actions may run concurrently, so
their shared state must be safe for concurrent use. The returned list preserves
input order; exceptions propagate through `Task.WhenAll`.
