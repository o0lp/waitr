using System.Globalization;
using Waitr.Diagnostics;

namespace Waitr;

/// <summary>A reusable, configurable wait that accepts asynchronous conditions and reports what timed out.</summary>
/// <remarks>Settings are read when a wait starts, so one instance can be shared by several waits.</remarks>
public sealed class Waiter
{
    /// <summary>Creates a waiter with the given timeout and polling interval.</summary>
    /// <param name="timeout">Maximum wait, or <see cref="System.Threading.Timeout.InfiniteTimeSpan"/>.</param>
    /// <param name="interval">Delay between evaluations; at least one millisecond.</param>
    /// <exception cref="ArgumentOutOfRangeException">A duration is outside the supported range.</exception>
    public Waiter(TimeSpan timeout, TimeSpan interval)
    {
        Wait.Validate(timeout, interval);
        Timeout = timeout;
        Interval = interval;
    }

    /// <summary>Gets the maximum wait.</summary>
    public TimeSpan Timeout { get; }

    /// <summary>Gets the delay between evaluations.</summary>
    public TimeSpan Interval { get; }

    /// <summary>Gets or sets what is being waited for, such as "order 42 to ship". It completes "waiting for ..." in the timeout message.</summary>
    public string? Description { get; set; }

    /// <summary>Gets or sets a filter that returns true for exceptions that count as an unsuccessful attempt. By default every exception propagates.</summary>
    /// <remarks>The filter applies to exceptions from the condition, value provider and predicate. It never suppresses caller cancellation or the timeout.</remarks>
    public Func<Exception, bool>? IgnoreException { get; set; }

    /// <summary>Polls until the condition succeeds or the timeout expires.</summary>
    /// <remarks>Timing and cancellation match <see cref="Wait.TryUntilAsync(Func{bool}, TimeSpan, TimeSpan, CancellationToken)"/>.</remarks>
    /// <param name="condition">The condition to evaluate.</param>
    /// <param name="cancellationToken">Cancels the wait.</param>
    /// <returns>True when the condition succeeds; otherwise false on timeout.</returns>
    public async Task<bool> TryUntilAsync(
        Func<bool> condition,
        CancellationToken cancellationToken = default)
    {
        ThrowIfNull(condition, nameof(condition));
        var result = await Wait.PollAsync(condition, Timeout, Interval, IgnoreException, Description, cancellationToken).ConfigureAwait(false);
        return result.Matched;
    }

    /// <summary>Polls an asynchronous condition until it succeeds or the timeout expires.</summary>
    /// <remarks>Calls are sequential. The condition must honor the supplied token for the timeout to interrupt it, and a zero timeout can expire before the first evaluation.</remarks>
    /// <param name="condition">A cancellation-aware asynchronous condition.</param>
    /// <param name="cancellationToken">Cancels the wait.</param>
    /// <returns>True when the condition succeeds; otherwise false on timeout.</returns>
    public async Task<bool> TryUntilAsync(
        Func<CancellationToken, Task<bool>> condition,
        CancellationToken cancellationToken = default)
    {
        ThrowIfNull(condition, nameof(condition));
        var result = await Wait.PollValueAsync(condition, static matched => matched, Timeout, Interval, IgnoreException, Description, cancellationToken).ConfigureAwait(false);
        return result.Matched;
    }

    /// <summary>Polls until the condition succeeds, throwing a descriptive exception if the timeout expires.</summary>
    /// <remarks>Timing and cancellation match <see cref="Wait.TryUntilAsync(Func{bool}, TimeSpan, TimeSpan, CancellationToken)"/>.</remarks>
    /// <param name="condition">The condition to evaluate.</param>
    /// <param name="cancellationToken">Cancels the wait.</param>
    /// <returns>A task representing the wait.</returns>
    /// <exception cref="TimeoutException">The condition did not succeed in time. The inner exception is the ignored exception from the last completed attempt, if it threw one.</exception>
    public async Task UntilAsync(
        Func<bool> condition,
        CancellationToken cancellationToken = default)
    {
        ThrowIfNull(condition, nameof(condition));
        var description = Description;
        var result = await Wait.PollAsync(condition, Timeout, Interval, IgnoreException, description, cancellationToken).ConfigureAwait(false);
        ThrowIfTimedOut(result, Timeout, description);
    }

    /// <summary>Polls an asynchronous condition until it succeeds, throwing a descriptive exception if the timeout expires.</summary>
    /// <remarks>Calls are sequential. The condition must honor the supplied token for the timeout to interrupt it, and a zero timeout can expire before the first evaluation.</remarks>
    /// <param name="condition">A cancellation-aware asynchronous condition.</param>
    /// <param name="cancellationToken">Cancels the wait.</param>
    /// <returns>A task representing the wait.</returns>
    /// <exception cref="TimeoutException">The condition did not succeed in time. The inner exception is the ignored exception from the last completed attempt, if it threw one.</exception>
    public async Task UntilAsync(
        Func<CancellationToken, Task<bool>> condition,
        CancellationToken cancellationToken = default)
    {
        ThrowIfNull(condition, nameof(condition));
        _ = await UntilValueAsync(condition, static matched => matched, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Polls while the condition remains true, throwing a descriptive exception if the timeout expires.</summary>
    /// <remarks>Timing and cancellation match <see cref="Wait.TryUntilAsync(Func{bool}, TimeSpan, TimeSpan, CancellationToken)"/>.</remarks>
    /// <param name="condition">The condition to evaluate.</param>
    /// <param name="cancellationToken">Cancels the wait.</param>
    /// <returns>A task representing the wait.</returns>
    /// <exception cref="TimeoutException">The condition remained true until timeout. The inner exception is the ignored exception from the last completed attempt, if it threw one.</exception>
    public async Task WhileAsync(
        Func<bool> condition,
        CancellationToken cancellationToken = default)
    {
        ThrowIfNull(condition, nameof(condition));
        await UntilAsync(() => !condition(), cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Polls while an asynchronous condition remains true, throwing a descriptive exception if the timeout expires.</summary>
    /// <remarks>Calls are sequential. The condition must honor the supplied token for the timeout to interrupt it, and a zero timeout can expire before the first evaluation.</remarks>
    /// <param name="condition">A cancellation-aware asynchronous condition.</param>
    /// <param name="cancellationToken">Cancels the wait.</param>
    /// <returns>A task representing the wait.</returns>
    /// <exception cref="TimeoutException">The condition remained true until timeout. The inner exception is the ignored exception from the last completed attempt, if it threw one.</exception>
    public async Task WhileAsync(
        Func<CancellationToken, Task<bool>> condition,
        CancellationToken cancellationToken = default)
    {
        ThrowIfNull(condition, nameof(condition));
        _ = await UntilValueAsync(condition, static matched => !matched, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Polls an asynchronous value until it satisfies a predicate, throwing a descriptive exception if the timeout expires.</summary>
    /// <remarks>Timing and cancellation match <see cref="Wait.UntilValueAsync{T}(Func{CancellationToken, Task{T}}, Func{T, bool}, TimeSpan, TimeSpan, CancellationToken)"/>.</remarks>
    /// <typeparam name="T">The type of the value to poll.</typeparam>
    /// <param name="getValue">A cancellation-aware asynchronous value provider.</param>
    /// <param name="condition">The predicate evaluated for each value.</param>
    /// <param name="cancellationToken">Cancels the wait.</param>
    /// <returns>The first value satisfying the predicate.</returns>
    /// <exception cref="TimeoutException">The predicate did not succeed in time. The inner exception is the ignored exception from the last completed attempt, if it threw one.</exception>
    public async Task<T> UntilValueAsync<T>(
        Func<CancellationToken, Task<T>> getValue,
        Func<T, bool> condition,
        CancellationToken cancellationToken = default)
    {
        ThrowIfNull(getValue, nameof(getValue));
        ThrowIfNull(condition, nameof(condition));
        var description = Description;
        var result = await Wait.PollValueAsync(getValue, condition, Timeout, Interval, IgnoreException, description, cancellationToken).ConfigureAwait(false);
        ThrowIfTimedOut(result, Timeout, description);
        return result.Value;
    }

    private static void ThrowIfTimedOut<T>(Wait.PollResult<T> result, TimeSpan timeout, string? description)
    {
        if (!result.Matched)
        {
            var target = string.IsNullOrWhiteSpace(description) ? "the condition" : description;
            throw WaitReport.Attach(result.Report!, new TimeoutException(
                string.Format(CultureInfo.InvariantCulture, "Timed out after {0:c} waiting for {1} (attempts: {2}).", timeout, target, result.Report!.Attempts),
                result.Report.IgnoredException));
        }
    }

    private static void ThrowIfNull(object? argument, string name)
    {
        if (argument is null)
        {
            throw new ArgumentNullException(name);
        }
    }
}
