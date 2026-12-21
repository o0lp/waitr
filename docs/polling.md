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
