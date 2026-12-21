using System.Diagnostics;

namespace Waitr;

/// <summary>Asynchronous, cancellation-aware polling helpers.</summary>
public static class Wait
{
    /// <summary>Waits asynchronously for the specified duration.</summary>
    /// <param name="duration">The delay, or <see cref="Timeout.InfiniteTimeSpan"/>.</param>
    /// <param name="cancellationToken">Cancels the delay.</param>
    /// <returns>A task representing the delay.</returns>
    public static Task DelayAsync(TimeSpan duration, CancellationToken cancellationToken = default)
    {
        return Task.Delay(duration, cancellationToken);
    }

    /// <summary>Polls until the condition succeeds or the timeout expires.</summary>
    /// <remarks>The first evaluation is immediate, including for a zero timeout. The deadline is soft: a synchronous condition cannot be interrupted and may succeed after it. Caller cancellation is checked before and after each evaluation and takes precedence over success.</remarks>
    /// <param name="condition">The condition to evaluate.</param>
    /// <param name="timeout">Maximum wait, or <see cref="Timeout.InfiniteTimeSpan"/>.</param>
    /// <param name="interval">Delay between evaluations; at least one millisecond.</param>
    /// <param name="cancellationToken">Cancels the wait.</param>
    /// <returns>True when the condition succeeds; otherwise false on timeout.</returns>
    public static async Task<bool> TryUntilAsync(
        Func<bool> condition,
        TimeSpan timeout,
        TimeSpan interval,
        CancellationToken cancellationToken = default)
    {
#if NET8_0_OR_GREATER
        ArgumentNullException.ThrowIfNull(condition);
#else
        if (condition is null)
        {
            throw new ArgumentNullException(nameof(condition));
        }
#endif

        Validate(timeout, interval);
        var clock = Stopwatch.StartNew();
        var first = true;
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!first && timeout != Timeout.InfiniteTimeSpan && clock.Elapsed >= timeout)
            {
                return false;
            }

            first = false;
            var matched = condition();
            cancellationToken.ThrowIfCancellationRequested();
            if (matched)
            {
                return true;
            }

            var delay = interval;
            if (timeout != Timeout.InfiniteTimeSpan)
            {
                var remaining = timeout - clock.Elapsed;
                if (remaining <= TimeSpan.Zero)
                {
                    return false;
                }

                if (remaining < delay)
                {
                    delay = remaining;
                }
            }

            await Task.Delay(delay, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>Polls until the condition succeeds, throwing if the timeout expires.</summary>
    /// <param name="condition">The condition to evaluate.</param>
    /// <param name="timeout">Maximum wait, or <see cref="Timeout.InfiniteTimeSpan"/>.</param>
    /// <param name="interval">Delay between evaluations; at least one millisecond.</param>
    /// <param name="cancellationToken">Cancels the wait.</param>
    /// <returns>A task representing the wait.</returns>
    /// <exception cref="TimeoutException">The condition did not succeed in time.</exception>
    public static async Task UntilAsync(
        Func<bool> condition,
        TimeSpan timeout,
        TimeSpan interval,
        CancellationToken cancellationToken = default)
    {
        if (!await TryUntilAsync(condition, timeout, interval, cancellationToken).ConfigureAwait(false))
        {
            throw new TimeoutException("The condition did not succeed before the timeout.");
        }
    }

    /// <summary>Polls while the condition remains true.</summary>
    /// <param name="condition">The condition to evaluate.</param>
    /// <param name="timeout">Maximum wait, or <see cref="Timeout.InfiniteTimeSpan"/>.</param>
    /// <param name="interval">Delay between evaluations; at least one millisecond.</param>
    /// <param name="cancellationToken">Cancels the wait.</param>
    /// <returns>A task representing the wait.</returns>
    /// <exception cref="TimeoutException">The condition remained true until timeout.</exception>
    public static Task WhileAsync(
        Func<bool> condition,
        TimeSpan timeout,
        TimeSpan interval,
        CancellationToken cancellationToken = default)
    {
#if NET8_0_OR_GREATER
        ArgumentNullException.ThrowIfNull(condition);
#else
        if (condition is null)
        {
            throw new ArgumentNullException(nameof(condition));
        }
#endif

        return UntilAsync(() => !condition(), timeout, interval, cancellationToken);
    }

    /// <summary>Polls an asynchronous value until it satisfies a predicate.</summary>
    /// <remarks>The value provider must honor the supplied token for the timeout to interrupt it. Calls are sequential. A zero timeout can expire before the first evaluation. Caller cancellation takes precedence over timeout; provider and predicate exceptions are not retried.</remarks>
    /// <typeparam name="T">The type of the value to poll.</typeparam>
    /// <param name="getValue">A cancellation-aware asynchronous value provider.</param>
    /// <param name="condition">The predicate evaluated for each value.</param>
    /// <param name="timeout">Maximum wait, or <see cref="Timeout.InfiniteTimeSpan"/>.</param>
    /// <param name="interval">Delay between evaluations; at least one millisecond.</param>
    /// <param name="cancellationToken">Cancels the wait.</param>
    /// <returns>The first value satisfying the predicate.</returns>
    /// <exception cref="TimeoutException">The predicate did not succeed in time.</exception>
    public static async Task<T> UntilValueAsync<T>(
        Func<CancellationToken, Task<T>> getValue,
        Func<T, bool> condition,
        TimeSpan timeout,
        TimeSpan interval,
        CancellationToken cancellationToken = default)
    {
#if NET8_0_OR_GREATER
        ArgumentNullException.ThrowIfNull(getValue);
        ArgumentNullException.ThrowIfNull(condition);
#else
        if (getValue is null)
        {
            throw new ArgumentNullException(nameof(getValue));
        }

        if (condition is null)
        {
            throw new ArgumentNullException(nameof(condition));
        }
#endif

        Validate(timeout, interval);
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
                var value = await getValue(linked.Token).ConfigureAwait(false);
                linked.Token.ThrowIfCancellationRequested();
                var matched = condition(value);
                linked.Token.ThrowIfCancellationRequested();
                if (matched)
                {
                    return value;
                }

                await Task.Delay(interval, linked.Token).ConfigureAwait(false);
            }
        } catch (OperationCanceledException) when (timeoutSource.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException("The condition did not succeed before the timeout.");
        }
    }

    private static void Validate(TimeSpan timeout, TimeSpan interval)
    {
        if ((timeout < TimeSpan.Zero && timeout != Timeout.InfiniteTimeSpan) || timeout.TotalMilliseconds > int.MaxValue)
        {
            throw new ArgumentOutOfRangeException(nameof(timeout));
        }

        if (interval < TimeSpan.FromMilliseconds(1) || interval.TotalMilliseconds > int.MaxValue)
        {
            throw new ArgumentOutOfRangeException(nameof(interval));
        }
    }
}
