using Microsoft.VisualStudio.TestTools.UnitTesting;
using Softly.Extensions;
using Softly.Exceptions;
using Softly.Logging;

[assembly: Parallelize(Scope = ExecutionScope.MethodLevel)]

namespace Waitr.Tests;

[TestClass]
public sealed class WaitTests
{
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
    public async Task UntilPollsAndReturnsTheOutcome()
    {
        var calls = 0;
        var result = await Wait.TryUntilAsync(() => ++calls == 2, TimeSpan.FromSeconds(1), TimeSpan.FromMilliseconds(1));
        result.IsEqualTo(true);
        calls.IsEqualTo(2);
        (await Wait.TryUntilAsync(() => false, TimeSpan.Zero, TimeSpan.FromMilliseconds(1))).IsEqualTo(false);
    }

    [TestMethod]
    public async Task UntilAndWhileReportTimeoutAndSuccess()
    {
        await Wait.UntilAsync(() => true, TimeSpan.Zero, TimeSpan.FromMilliseconds(1));
        await Wait.WhileAsync(() => false, TimeSpan.Zero, TimeSpan.FromMilliseconds(1));
        _ = await ((Func<Task>)(() => Wait.UntilAsync(() => false, TimeSpan.Zero, TimeSpan.FromMilliseconds(1)))).ThrowsExactlyAsync<TimeoutException>();
        _ = await ((Func<Task>)(() => Wait.WhileAsync(() => true, TimeSpan.Zero, TimeSpan.FromMilliseconds(1)))).ThrowsExactlyAsync<TimeoutException>();
    }

    [TestMethod]
    public async Task ValueWaitReturnsMatchingValueAndPropagatesFailures()
    {
        var calls = 0;
        var result = await Wait.UntilValueAsync(_ => Task.FromResult(++calls), value => value == 2, TimeSpan.FromSeconds(1), TimeSpan.FromMilliseconds(1));
        result.IsEqualTo(2);
        _ = await ((Func<Task>)(() =>
            Wait.UntilValueAsync<int>(_ => throw new InvalidOperationException(), _ => true, TimeSpan.FromSeconds(1), TimeSpan.FromMilliseconds(1)))).ThrowsExactlyAsync<InvalidOperationException>();
    }

    [TestMethod]
    public async Task ValueWaitCancelsProviderOnTimeoutAndHonorsCallerCancellation()
    {
        _ = await ((Func<Task>)(() =>
            Wait.UntilValueAsync(async token =>
            {
                await Task.Delay(Timeout.Infinite, token);
                return 1;
            }, _ => true, TimeSpan.FromMilliseconds(20), TimeSpan.FromMilliseconds(1)))).ThrowsExactlyAsync<TimeoutException>();
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();
        _ = await ((Func<Task>)(() =>
            Wait.UntilValueAsync(_ => Task.FromResult(1), _ => true, Timeout.InfiniteTimeSpan, TimeSpan.FromMilliseconds(1), cts.Token))).ThrowsExactlyAsync<OperationCanceledException>();
        _ = await ((Func<Task>)(() =>
            Wait.TryUntilAsync(() => true, Timeout.InfiniteTimeSpan, TimeSpan.FromMilliseconds(1), cts.Token))).ThrowsExactlyAsync<OperationCanceledException>();
    }

    [TestMethod]
    public async Task DelayAndInvalidArgumentsAreHandled()
    {
        await Wait.DelayAsync(TimeSpan.Zero);
        _ = await ((Func<Task>)(() => Wait.TryUntilAsync(null!, TimeSpan.Zero, TimeSpan.FromMilliseconds(1)))).ThrowsExactlyAsync<ArgumentNullException>();
        _ = ((Action)(() => Wait.WhileAsync(null!, TimeSpan.Zero, TimeSpan.FromMilliseconds(1)))).ThrowsExactly<ArgumentNullException>();
        _ = await ((Func<Task>)(() => Wait.UntilValueAsync<int>(null!, _ => true, TimeSpan.Zero, TimeSpan.FromMilliseconds(1)))).ThrowsExactlyAsync<ArgumentNullException>();
        _ = await ((Func<Task>)(() => Wait.UntilValueAsync(_ => Task.FromResult(1), null!, TimeSpan.Zero, TimeSpan.FromMilliseconds(1)))).ThrowsExactlyAsync<ArgumentNullException>();
        _ = await ((Func<Task>)(() => Wait.TryUntilAsync(() => true, TimeSpan.FromMilliseconds(-2), TimeSpan.FromMilliseconds(1)))).ThrowsExactlyAsync<ArgumentOutOfRangeException>();
        _ = await ((Func<Task>)(() => Wait.TryUntilAsync(() => true, TimeSpan.Zero, TimeSpan.Zero))).ThrowsExactlyAsync<ArgumentOutOfRangeException>();
        _ = await ((Func<Task>)(() => Wait.TryUntilAsync(() => true, TimeSpan.Zero, TimeSpan.FromTicks(1)))).ThrowsExactlyAsync<ArgumentOutOfRangeException>();
        _ = await ((Func<Task>)(() => Wait.TryUntilAsync(() => true, TimeSpan.FromDays(30), TimeSpan.FromMilliseconds(1)))).ThrowsExactlyAsync<ArgumentOutOfRangeException>();
        _ = await ((Func<Task>)(() => Wait.TryUntilAsync(() => true, TimeSpan.Zero, TimeSpan.FromDays(30)))).ThrowsExactlyAsync<ArgumentOutOfRangeException>();
    }

    [TestMethod]
    public void SoftlyFailuresAreFinalizedPerScope()
    {
        var failed = false;
        using (var inner = TestLogs.BeginScope(TextWriter.Null))
        {
            1.IsEqualTo(2);
            try
            {
                inner.Log.ThrowIfFailed();
            } catch (SoftlyException)
            {
                failed = true;
            }
        }

        failed.IsEqualTo(true);
    }

    [TestMethod]
    public async Task ForEachRunsAndAwaitsAllActions()
    {
        var started = 0;
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var pending = TaskOperations.ForEachAsync(new[] { 1, 2 }, async _ =>
        {
            Interlocked.Increment(ref started);
            await release.Task;
        });
        started.IsEqualTo(2);
        pending.IsCompleted.IsEqualTo(false);
        release.SetResult();
        var items = await pending;
        items.Count.IsEqualTo(2);
        items[0].IsEqualTo(1);
        items[1].IsEqualTo(2);
        _ = await ((Func<Task>)(() => TaskOperations.ForEachAsync<int>(null!, _ => Task.CompletedTask))).ThrowsExactlyAsync<ArgumentNullException>();
        _ = await ((Func<Task>)(() => TaskOperations.ForEachAsync(new[] { 1 }, null!))).ThrowsExactlyAsync<ArgumentNullException>();
        _ = await ((Func<Task>)(() => TaskOperations.ForEachAsync(new[] { 1 }, _ => throw new InvalidOperationException()))).ThrowsExactlyAsync<InvalidOperationException>();
    }

    [TestMethod]
    public async Task CancellationRequestedByPredicateWinsOverSuccess()
    {
        using var cts = new CancellationTokenSource();
        _ = await ((Func<Task>)(() => Wait.TryUntilAsync(() =>
        {
            cts.Cancel();
            return true;
        }, Timeout.InfiniteTimeSpan, TimeSpan.FromMilliseconds(1), cts.Token))).ThrowsExactlyAsync<OperationCanceledException>();
    }

    [TestMethod]
    public async Task SynchronousDeadlineIsSoftAndDoesNotStartAnotherPollAfterExpiry()
    {
        var calls = 0;
        (await Wait.TryUntilAsync(() =>
        {
            calls++;
            Thread.Sleep(30);
            return true;
        }, TimeSpan.FromMilliseconds(1), TimeSpan.FromMilliseconds(1))).IsEqualTo(true);
        calls.IsEqualTo(1);

        calls = 0;
        (await Wait.TryUntilAsync(() =>
        {
            calls++;
            Thread.Sleep(30);
            return false;
        }, TimeSpan.FromMilliseconds(1), TimeSpan.FromMilliseconds(1))).IsEqualTo(false);
        calls.IsEqualTo(1);
        (await Wait.TryUntilAsync(() => true, TimeSpan.Zero, TimeSpan.FromMilliseconds(1))).IsEqualTo(true);
    }

    [TestMethod]
    public async Task SynchronousPollingPropagatesPredicateErrorsAndCancellationDuringDelay()
    {
        var error = new InvalidOperationException("predicate");
        var actual = await ((Func<Task>)(() => Wait.TryUntilAsync(
            () => throw error, TimeSpan.FromSeconds(1), TimeSpan.FromMilliseconds(1)))).ThrowsExactlyAsync<InvalidOperationException>();
        ReferenceEquals(error, actual).IsEqualTo(true);

        using var cts = new CancellationTokenSource();
        var pending = Wait.TryUntilAsync(() => false, Timeout.InfiniteTimeSpan, TimeSpan.FromSeconds(10), cts.Token);
        await cts.CancelAsync();
        _ = await ((Func<Task>)(() => pending)).ThrowsAsync<OperationCanceledException>();
    }

    [TestMethod]
    public async Task AsynchronousValuesAreSequentialAndCallerCancellationWinsOverSuccess()
    {
        var release = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        var calls = 0;
        var pending = Wait.UntilValueAsync(_ =>
        {
            calls++;
            return release.Task;
        }, value => value == 42, Timeout.InfiniteTimeSpan, TimeSpan.FromMilliseconds(1));
        calls.IsEqualTo(1);
        pending.IsCompleted.IsEqualTo(false);
        release.SetResult(42);
        (await pending).IsEqualTo(42);
        calls.IsEqualTo(1);

        using var cts = new CancellationTokenSource();
        _ = await ((Func<Task>)(() => Wait.UntilValueAsync(_ => Task.FromResult(1), _ =>
        {
            cts.Cancel();
            return true;
        }, Timeout.InfiniteTimeSpan, TimeSpan.FromMilliseconds(1), cts.Token))).ThrowsExactlyAsync<OperationCanceledException>();
    }

    [TestMethod]
    public async Task ValueWaitDoesNotAcceptLateSuccessOrRetryUnrelatedCancellation()
    {
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        var deadline = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var pending = Wait.UntilValueAsync(async token =>
        {
            using var registration = token.Register(() => deadline.TrySetResult());
            started.SetResult();
            return await release.Task;
        }, _ => true, TimeSpan.FromMilliseconds(200), TimeSpan.FromMilliseconds(1));
        await started.Task;
        await deadline.Task.WaitAsync(TimeSpan.FromSeconds(5));
        pending.IsCompleted.IsEqualTo(false);
        release.SetResult(42);
        _ = await ((Func<Task>)(() => pending)).ThrowsExactlyAsync<TimeoutException>();

        var error = new OperationCanceledException("provider");
        var actual = await ((Func<Task>)(() => Wait.UntilValueAsync<int>(
            _ => throw error, _ => true, Timeout.InfiniteTimeSpan, TimeSpan.FromMilliseconds(1)))).ThrowsExactlyAsync<OperationCanceledException>();
        ReferenceEquals(error, actual).IsEqualTo(true);
        _ = await ((Func<Task>)(() => Wait.UntilValueAsync(
            _ => Task.FromResult(1), _ => throw new InvalidOperationException(),
            Timeout.InfiniteTimeSpan, TimeSpan.FromMilliseconds(1)))).ThrowsExactlyAsync<InvalidOperationException>();
    }

    [TestMethod]
    public async Task PollingClampsTheDelayToTheRemainingDeadline()
    {
        var pending = Wait.TryUntilAsync(() => false, TimeSpan.FromMilliseconds(20), TimeSpan.FromSeconds(10));
        (await pending.WaitAsync(TimeSpan.FromSeconds(5))).IsEqualTo(false);
    }
}
