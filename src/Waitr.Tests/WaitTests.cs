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
}
