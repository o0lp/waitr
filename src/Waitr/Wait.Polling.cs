using System.Diagnostics;
using Waitr.Diagnostics;

namespace Waitr;

public static partial class Wait
{
    internal static Task<PollResult<bool>> PollAsync(
        Func<bool> condition,
        TimeSpan timeout,
        TimeSpan interval,
        Func<Exception, bool>? ignoreException,
        string? description,
        CancellationToken cancellationToken)
        => ReportAsync(progress => RunAsync(condition, timeout, interval, ignoreException, progress, cancellationToken), timeout, interval, description);

    internal static Task<PollResult<T>> PollValueAsync<T>(
        Func<CancellationToken, Task<T>> getValue,
        Func<T, bool> condition,
        TimeSpan timeout,
        TimeSpan interval,
        Func<Exception, bool>? ignoreException,
        string? description,
        CancellationToken cancellationToken)
        => ReportAsync(progress => RunValueAsync(getValue, condition, timeout, interval, ignoreException, progress, cancellationToken), timeout, interval, description);

    private static async Task<PollResult<T>> ReportAsync<T>(
        Func<WaitProgress, Task<PollResult<T>>> poll,
        TimeSpan timeout,
        TimeSpan interval,
        string? description)
    {
        var clock = Stopwatch.StartNew();
        var progress = new WaitProgress();
        PollResult<T> result;
        try
        {
            result = await poll(progress).ConfigureAwait(false);
        } catch (Exception exception)
        {
            if (WaitRecorder.IsActive)
            {
                WaitRecorder.Record(new WaitReport(description, timeout, interval, clock.Elapsed, false, progress, exception));
            }

            throw;
        }

        if (!result.Matched || WaitRecorder.IsActive)
        {
            var report = new WaitReport(description, timeout, interval, clock.Elapsed, result.Matched, progress, null);
            WaitRecorder.Record(report);
            return new PollResult<T>(result.Matched, result.Value, report);
        }

        return result;
    }

    private static async Task<PollResult<bool>> RunAsync(
        Func<bool> condition,
        TimeSpan timeout,
        TimeSpan interval,
        Func<Exception, bool>? ignoreException,
        WaitProgress progress,
        CancellationToken cancellationToken)
    {
        var clock = Stopwatch.StartNew();
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (progress.Attempts > 0 && timeout != Timeout.InfiniteTimeSpan && clock.Elapsed >= timeout)
            {
                return new PollResult<bool>(false, false, null);
            }

            progress.Attempts++;
            var matched = false;
            try
            {
                matched = condition();
                progress.LastException = null;
            } catch (Exception exception) when (ignoreException?.Invoke(exception) == true)
            {
                progress.LastException = exception;
            }

            cancellationToken.ThrowIfCancellationRequested();
            if (matched)
            {
                return new PollResult<bool>(true, true, null);
            }

            var delay = interval;
            if (timeout != Timeout.InfiniteTimeSpan)
            {
                var remaining = timeout - clock.Elapsed;
                if (remaining <= TimeSpan.Zero)
                {
                    return new PollResult<bool>(false, false, null);
                }

                if (remaining < delay)
                {
                    delay = remaining;
                }
            }

            await Task.Delay(delay, cancellationToken).ConfigureAwait(false);
        }
    }

    private static async Task<PollResult<T>> RunValueAsync<T>(
        Func<CancellationToken, Task<T>> getValue,
        Func<T, bool> condition,
        TimeSpan timeout,
        TimeSpan interval,
        Func<Exception, bool>? ignoreException,
        WaitProgress progress,
        CancellationToken cancellationToken)
    {
        using var timeoutSource = new CancellationTokenSource();
        if (timeout != Timeout.InfiniteTimeSpan)
        {
            timeoutSource.CancelAfter(timeout);
        }

        using var linked = CancellationTokenSource.CreateLinkedTokenSource(timeoutSource.Token, cancellationToken);
        try
        {
            while (true)
            {
                linked.Token.ThrowIfCancellationRequested();
                progress.Attempts++;
                try
                {
                    var value = await getValue(linked.Token).ConfigureAwait(false);
                    linked.Token.ThrowIfCancellationRequested();
                    progress.Saw(value);
                    var matched = condition(value);
                    linked.Token.ThrowIfCancellationRequested();
                    if (matched)
                    {
                        return new PollResult<T>(true, value, null);
                    }

                    progress.LastException = null;
                } catch (Exception exception) when (
                    !(exception is OperationCanceledException && linked.IsCancellationRequested)
                    && ignoreException?.Invoke(exception) == true)
                {
                    progress.LastException = exception;
                }

                await Task.Delay(interval, linked.Token).ConfigureAwait(false);
            }
        } catch (OperationCanceledException) when (timeoutSource.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
        {
            return new PollResult<T>(false, default!, null);
        }
    }

    internal readonly struct PollResult<T>(bool matched, T value, WaitReport? report)
    {
        public bool Matched { get; } = matched;

        public T Value { get; } = value;

        /// <summary>Always there when the condition was not met.</summary>
        public WaitReport? Report { get; } = report;
    }
}
