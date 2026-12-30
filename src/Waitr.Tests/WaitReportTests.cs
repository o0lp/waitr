using Microsoft.VisualStudio.TestTools.UnitTesting;
using Softly.Extensions;
using Softly.Logging;
using Waitr.Diagnostics;

namespace Waitr.Tests;

[TestClass]
public sealed class WaitReportTests
{
    private static readonly TimeSpan Tick = TimeSpan.FromMilliseconds(1);
    private static readonly TimeSpan Short = TimeSpan.FromMilliseconds(50);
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
    public async Task ATimeoutHasAReportWithTheLastValueAndError()
    {
        var calls = 0;
        var waiter = new Waiter(Short, Tick)
        {
            Description = "order 42 to ship",
            IgnoreException = error => error is InvalidOperationException,
        };
        var error = await Catch(() => waiter.UntilValueAsync(
            _ => ++calls == 1 ? Task.FromResult(new Order("Packed", 42)) : throw new InvalidOperationException("the service is busy"),
            order => order.Status == "Shipped"));

        error.Message.StartsWithText("Timed out after 00:00:00.0500000 waiting for order 42 to ship (attempts: ", "the message is as before");
        var report = WaitReport.From(new InvalidOperationException("outer", error))!;
        report.Description.IsEqualTo("order 42 to ship");
        report.Timeout.IsEqualTo(Short);
        report.Interval.IsEqualTo(Tick);
        report.Attempts.IsEqualTo(calls);
        report.Succeeded.IsEqualTo(false);
        report.TimedOut.IsEqualTo(true);
        (report.Elapsed >= TimeSpan.FromMilliseconds(40)).IsEqualTo(true);
        report.ToBugReport().IsEqualTo($$"""
            # Timed out waiting for order 42 to ship

            ## Steps to reproduce

            Wait for order 42 to ship, for at most 50 ms. Check every 1 ms.

            ## Expected result

            The wait for order 42 to ship succeeds within 50 ms.

            ## Actual result

            The wait timed out after {{Milliseconds(report)}}, {{calls}} attempts.

            **Last value:**

            ```text
            Order { Status = Packed, Number = 42 }
            ```

            **Last error:**

            ```text
            InvalidOperationException: the service is busy
            ```
            """.Replace("\r", "", StringComparison.Ordinal));
        report.ToString().IsEqualTo($"Waited for order 42 to ship: timed out after {Milliseconds(report)}, {calls} attempts. Last value: Order {{ Status = Packed, Number = 42 }}\nLast error: InvalidOperationException: the service is busy");
    }

    [TestMethod]
    public async Task EveryThrowingWaitHasAReport()
    {
        var waiter = new Waiter(Short, Tick);
        foreach (var wait in new Func<Task>[]
        {
            () => Wait.UntilAsync(() => false, Short, Tick),
            () => Wait.WhileAsync(() => true, Short, Tick),
            () => Wait.UntilValueAsync(_ => Task.FromResult(1), value => value == 2, Short, Tick),
            () => waiter.UntilAsync(() => false),
            () => waiter.UntilAsync(_ => Task.FromResult(false)),
            () => waiter.WhileAsync(() => true),
            () => waiter.WhileAsync(_ => Task.FromResult(true)),
        })
        {
            var report = WaitReport.From(await Catch(wait));
            (report?.Description).IsEqualTo("the condition");
        }

        (WaitReport.From(null) is null).IsEqualTo(true);
        (WaitReport.From(new TimeoutException()) is null).IsEqualTo(true, "a timeout from somewhere else");
        await ((Func<Task>)(() => Wait.UntilAsync(null!, Short, Tick))).ThrowsExactlyAsync<ArgumentNullException>();
        await ((Func<Task>)(() => Wait.UntilAsync(() => true, Short, TimeSpan.Zero))).ThrowsExactlyAsync<ArgumentOutOfRangeException>();
    }

    [TestMethod]
    public async Task ValuesAreWrittenOnlyWhenTheyHaveAText()
    {
        (await LastValue("a\r\nb ```")).IsEqualTo("a\r\nb ```");
        (await LastValue("")).IsEqualTo("an empty text");
        (await LastValue<string?>(null)).IsEqualTo("null");
        (await LastValue(1.5m)).IsEqualTo("1.5");
        (await LastValue(new List<int>())).IsEqualTo("0 items");
        (await LastValue(new List<int> { 1 })).IsEqualTo("1 item: 1");
        (await LastValue(Enumerable.Range(1, 12).ToArray())).IsEqualTo("12 items: 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, …");
        (await LastValue(new[] { new object() })).IsEqualTo("1 item");
        (await LastValue(new object())).IsEqualTo<string?>(null, "only the name of its type");
        (await LastValue(false)).IsEqualTo<string?>(null, "says nothing");
        (await LastValue(new Broken())).IsEqualTo<string?>(null, "a value that cannot be written never hides the timeout");
        (await LastValue(new string('x', 2000)))!.Length.IsEqualTo(1007);

        var report = WaitReport.From(await Catch(() => Wait.UntilValueAsync(_ => Task.FromResult("a\r\nb ```"), _ => false, Short, Tick)))!;
        report.ToBugReport().ContainsText("````text\na\nb ```\n````");

        static async Task<string?> LastValue<T>(T value)
            => WaitReport.From(await Catch(() => Wait.UntilValueAsync(_ => Task.FromResult(value), _ => false, TimeSpan.FromMilliseconds(20), Tick)))!.LastValue;
    }

    [TestMethod]
    public async Task ARecordingSeesEveryWaitOfItsOwnFlow()
    {
        var outer = new List<WaitReport>();
        var inner = new List<WaitReport>();
        _ = await Wait.TryUntilAsync(() => true, Short, Tick);
        using (WaitRecorder.Start(outer.Add))
        {
            _ = await Wait.TryUntilAsync(() => true, Timeout.InfiniteTimeSpan, Tick);
            _ = await Wait.TryUntilAsync(() => false, TimeSpan.Zero, Tick);
            var recording = WaitRecorder.Start(inner.Add);
            _ = await Wait.UntilValueAsync(_ => Task.FromResult(3), value => value == 3, TimeSpan.FromSeconds(30), Tick);
            await Task.Run(recording.Dispose);
            await ((Func<Task>)(() => new Waiter(Short, Tick) { Description = "a\nb" }.UntilAsync(() => true, new CancellationToken(true)))).ThrowsExactlyAsync<OperationCanceledException>();
            await ((Func<Task>)(() => Wait.UntilAsync(() => throw new InvalidOperationException("broken"), Short, Tick))).ThrowsExactlyAsync<InvalidOperationException>();
        }

        _ = await Wait.TryUntilAsync(() => true, Short, Tick);

        string.Join("|", outer.Select(report => $"{report.Succeeded} {report.TimedOut} {report.Attempts}")).IsEqualTo("True False 1|False True 1|False False 0|False False 1");
        inner.Count.IsEqualTo(1);
        inner[0].LastValue.IsEqualTo<string?>(null, "a success needs none");
        outer[0].ToBugReport().StartsWithText("# Waited for the condition\n\n## Steps to reproduce\n\nWait for the condition, without a limit. Check every 1 ms.\n\n## Expected result\n\nThe wait for the condition succeeds.\n");
        outer[2].ToBugReport().StartsWithText("# Stopped waiting for a b\n");
        outer[3].LastError.IsEqualTo("InvalidOperationException: broken");
        outer[3].ToString().ContainsText("was stopped after ");
        _ = ((Action)(() => WaitRecorder.Start(null!))).ThrowsExactly<ArgumentNullException>();
    }

    private static string Milliseconds(WaitReport report) => report.Elapsed.TotalMilliseconds.ToString("0", System.Globalization.CultureInfo.InvariantCulture) + " ms";

    private static async Task<TimeoutException> Catch(Func<Task> wait)
    {
        try
        {
            await wait();
        } catch (TimeoutException exception)
        {
            return exception;
        }

        throw new InvalidOperationException("The wait did not time out.");
    }

    private sealed record Order(string Status, int Number);

    private sealed class Broken
    {
        public override string ToString() => throw new InvalidOperationException("no text");
    }
}
