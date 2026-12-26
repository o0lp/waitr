using Microsoft.VisualStudio.TestTools.UnitTesting;
using Softly.Extensions;
using Softly.Logging;

namespace Waitr.Tests;

[TestClass]
public sealed class WaiterTests
{
    private static readonly TimeSpan Tick = TimeSpan.FromMilliseconds(1);
    private static readonly Waiter Short = new(TimeSpan.FromMilliseconds(50), Tick);
    private static readonly Waiter Long = new(TimeSpan.FromSeconds(30), Tick);
    private TestLogScope scope = null!;

    [TestInitialize]
    public void Initialize() => scope = TestLogs.BeginScope(TextWriter.Null);

    [TestCleanup]
    public void Cleanup()
    {
        try
        {
            scope.Log.ThrowIfFailed();
        } finally
        {
            scope.Dispose();
        }
    }

    [TestMethod]
    public void WaiterKeepsDurationsAndRejectsInvalidOnes()
    {
        Long.Timeout.IsEqualTo(TimeSpan.FromSeconds(30));
        Long.Interval.IsEqualTo(Tick);
        _ = new Waiter(Timeout.InfiniteTimeSpan, Tick);
        _ = ((Action)(() => _ = new Waiter(TimeSpan.FromMilliseconds(-2), Tick))).ThrowsExactly<ArgumentOutOfRangeException>();
        _ = ((Action)(() => _ = new Waiter(TimeSpan.Zero, TimeSpan.Zero))).ThrowsExactly<ArgumentOutOfRangeException>();
    }

    [TestMethod]
    public async Task SynchronousConditionsPollUntilTheyMatch()
    {
        var calls = 0;
        (await Long.TryUntilAsync(() => ++calls == 3)).IsEqualTo(true);
        calls.IsEqualTo(3);
        await Long.UntilAsync(() => ++calls == 5);
        calls.IsEqualTo(5);
        await Long.WhileAsync(() => ++calls < 7);
        calls.IsEqualTo(7);
        (await new Waiter(TimeSpan.Zero, Tick).TryUntilAsync(() => false)).IsEqualTo(false);
    }

    [TestMethod]
    public async Task AsynchronousConditionsPollUntilTheyMatch()
    {
        var calls = 0;
        (await Long.TryUntilAsync(async _ =>
        {
            await Task.Yield();
            return ++calls == 3;
        })).IsEqualTo(true);
        calls.IsEqualTo(3);
        await Long.UntilAsync(_ => Task.FromResult(++calls == 5));
        calls.IsEqualTo(5);
        await Long.WhileAsync(_ => Task.FromResult(++calls < 7));
        calls.IsEqualTo(7);
        (await Long.UntilValueAsync(_ => Task.FromResult(++calls), value => value == 9)).IsEqualTo(9);
        (await Short.TryUntilAsync(_ => Task.FromResult(false))).IsEqualTo(false);
    }

    [TestMethod]
    public async Task TimeoutInterruptsAnInFlightAsynchronousCondition()
    {
        _ = await ((Func<Task>)(() => Short.UntilAsync(async token =>
        {
            await Task.Delay(Timeout.Infinite, token);
            return true;
        }))).ThrowsExactlyAsync<TimeoutException>();
    }

    [TestMethod]
    public async Task TimeoutMessageNamesTheDescriptionTimeoutAndAttempts()
    {
        var waiter = new Waiter(TimeSpan.Zero, Tick) { Description = "order 42 to ship" };
        var described = await ((Func<Task>)(() => waiter.UntilAsync(() => false))).ThrowsExactlyAsync<TimeoutException>();
        described!.Message.IsEqualTo("Timed out after 00:00:00 waiting for order 42 to ship (attempts: 1).");
        (described.InnerException is null).IsEqualTo(true);

        var plain = await ((Func<Task>)(() => new Waiter(TimeSpan.Zero, Tick).WhileAsync(() => true))).ThrowsExactlyAsync<TimeoutException>();
        plain!.Message.IsEqualTo("Timed out after 00:00:00 waiting for the condition (attempts: 1).");
    }

    [TestMethod]
    public async Task ExceptionsPropagateUnlessTheFilterIgnoresThem()
    {
        var calls = 0;
        _ = await ((Func<Task>)(() => Long.UntilAsync(() => ++calls > 0 ? throw new InvalidOperationException() : true))).ThrowsExactlyAsync<InvalidOperationException>();
        calls.IsEqualTo(1);

        var waiter = new Waiter(TimeSpan.FromSeconds(30), Tick) { IgnoreException = error => error is InvalidOperationException };
        await waiter.UntilAsync(() => ++calls < 4 ? throw new InvalidOperationException() : true);
        calls.IsEqualTo(4);
        await waiter.UntilAsync(_ => ++calls < 7 ? throw new InvalidOperationException() : Task.FromResult(true));
        calls.IsEqualTo(7);
        (await waiter.UntilValueAsync(_ => Task.FromResult(++calls), value => value < 9 ? throw new InvalidOperationException() : true)).IsEqualTo(9);
        _ = await ((Func<Task>)(() => waiter.UntilAsync(() => throw new FormatException()))).ThrowsExactlyAsync<FormatException>();
        _ = await ((Func<Task>)(() => waiter.UntilAsync(_ => throw new FormatException()))).ThrowsExactlyAsync<FormatException>();
    }

    [TestMethod]
    public async Task TimeoutCarriesTheIgnoredExceptionOfTheLastCompletedAttempt()
    {
        var error = new InvalidOperationException("still starting");
        var waiter = new Waiter(TimeSpan.FromMilliseconds(50), Tick) { IgnoreException = _ => true };
        var synchronous = await ((Func<Task>)(() => waiter.UntilAsync(() => throw error))).ThrowsExactlyAsync<TimeoutException>();
        ReferenceEquals(error, synchronous!.InnerException).IsEqualTo(true);
        var asynchronous = await ((Func<Task>)(() => waiter.UntilAsync(_ => throw error))).ThrowsExactlyAsync<TimeoutException>();
        ReferenceEquals(error, asynchronous!.InnerException).IsEqualTo(true);

        var calls = 0;
        var inFlight = await ((Func<Task>)(() => waiter.UntilAsync(async token =>
        {
            if (++calls == 1)
            {
                throw error;
            }

            await Task.Delay(Timeout.Infinite, token);
            return true;
        }))).ThrowsExactlyAsync<TimeoutException>();
        ReferenceEquals(error, inFlight!.InnerException).IsEqualTo(true);

        calls = 0;
        var recovered = await ((Func<Task>)(() => waiter.UntilAsync(() => ++calls == 1 ? throw error : false))).ThrowsExactlyAsync<TimeoutException>();
        (calls > 1).IsEqualTo(true);
        (recovered!.InnerException is null).IsEqualTo(true);
    }

    [TestMethod]
    public async Task IgnoringEveryExceptionDoesNotSuppressCallerCancellation()
    {
        var waiter = new Waiter(Timeout.InfiniteTimeSpan, Tick) { IgnoreException = _ => true };
        using var synchronous = new CancellationTokenSource();
        _ = await ((Func<Task>)(() => waiter.UntilAsync(() =>
        {
            synchronous.Cancel();
            throw new InvalidOperationException();
        }, synchronous.Token))).ThrowsAsync<OperationCanceledException>();

        using var asynchronous = new CancellationTokenSource();
        _ = await ((Func<Task>)(() => waiter.TryUntilAsync(async token =>
        {
            await asynchronous.CancelAsync();
            token.ThrowIfCancellationRequested();
            return true;
        }, asynchronous.Token))).ThrowsAsync<OperationCanceledException>();
    }

    [TestMethod]
    public async Task NullArgumentsAreRejected()
    {
        Func<bool> condition = () => true;
        Func<CancellationToken, Task<bool>> asyncCondition = _ => Task.FromResult(true);
        Func<Task>[] calls =
        [
            () => Long.TryUntilAsync((Func<bool>)null!),
            () => Long.TryUntilAsync((Func<CancellationToken, Task<bool>>)null!),
            () => Long.UntilAsync((Func<bool>)null!),
            () => Long.UntilAsync((Func<CancellationToken, Task<bool>>)null!),
            () => Long.WhileAsync((Func<bool>)null!),
            () => Long.WhileAsync((Func<CancellationToken, Task<bool>>)null!),
            () => Long.UntilValueAsync<int>(null!, _ => true),
            () => Long.UntilValueAsync(_ => Task.FromResult(1), null!),
        ];
        foreach (var call in calls)
        {
            _ = await call.ThrowsExactlyAsync<ArgumentNullException>();
        }
    }
}
