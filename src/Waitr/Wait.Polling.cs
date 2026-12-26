using System.Diagnostics;

namespace Waitr;

public static partial class Wait
{
    internal static async Task<PollResult<bool>> PollAsync(
        Func<bool> condition,
        TimeSpan timeout,
        TimeSpan interval,
        Func<Exception, bool>? ignoreException,
        CancellationToken cancellationToken)
    {
        var clock = Stopwatch.StartNew();
        var attempts = 0;
        Exception? lastException = null;
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (attempts > 0 && timeout != Timeout.InfiniteTimeSpan && clock.Elapsed >= timeout)
            {
                return new PollResult<bool>(false, false, attempts, lastException);
            }

            attempts++;
            var matched = false;
            try
            {
                matched = condition();
                lastException = null;
            } catch (Exception exception) when (ignoreException?.Invoke(exception) == true)
            {
                lastException = exception;
            }

            cancellationToken.ThrowIfCancellationRequested();
            if (matched)
            {
                return new PollResult<bool>(true, true, attempts, null);
            }

            var delay = interval;
            if (timeout != Timeout.InfiniteTimeSpan)
            {
                var remaining = timeout - clock.Elapsed;
                if (remaining <= TimeSpan.Zero)
                {
                    return new PollResult<bool>(false, false, attempts, lastException);
                }

                if (remaining < delay)
                {
                    delay = remaining;
                }
            }

            await Task.Delay(delay, cancellationToken).ConfigureAwait(false);
        }
    }

    internal static async Task<PollResult<T>> PollValueAsync<T>(
        Func<CancellationToken, Task<T>> getValue,
        Func<T, bool> condition,
        TimeSpan timeout,
        TimeSpan interval,
        Func<Exception, bool>? ignoreException,
        CancellationToken cancellationToken)
    {
        using var timeoutSource = new CancellationTokenSource();
        if (timeout != Timeout.InfiniteTimeSpan)
        {
            timeoutSource.CancelAfter(timeout);
        }

        using var linked = CancellationTokenSource.CreateLinkedTokenSource(timeoutSource.Token, cancellationToken);
        var attempts = 0;
        Exception? lastException = null;
        try
        {
            while (true)
            {
                linked.Token.ThrowIfCancellationRequested();
                attempts++;
                try
                {
                    var value = await getValue(linked.Token).ConfigureAwait(false);
                    linked.Token.ThrowIfCancellationRequested();
                    var matched = condition(value);
                    linked.Token.ThrowIfCancellationRequested();
                    if (matched)
                    {
                        return new PollResult<T>(true, value, attempts, null);
                    }

                    lastException = null;
                } catch (Exception exception) when (
                    !(exception is OperationCanceledException && linked.IsCancellationRequested)
                    && ignoreException?.Invoke(exception) == true)
                {
                    lastException = exception;
                }

                await Task.Delay(interval, linked.Token).ConfigureAwait(false);
            }
        } catch (OperationCanceledException) when (timeoutSource.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
        {
            return new PollResult<T>(false, default!, attempts, lastException);
        }
    }

    internal readonly struct PollResult<T>(bool matched, T value, int attempts, Exception? lastException)
    {
        public bool Matched { get; } = matched;

        public T Value { get; } = value;

        public int Attempts { get; } = attempts;

        public Exception? LastException { get; } = lastException;
    }
}
