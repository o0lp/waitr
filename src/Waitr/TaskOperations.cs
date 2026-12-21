namespace Waitr;

/// <summary>Helpers for awaiting a collection of asynchronous operations.</summary>
public static class TaskOperations
{
    /// <summary>Starts an asynchronous action for each item and waits for all actions to finish.</summary>
    /// <typeparam name="T">The type of the input items.</typeparam>
    /// <param name="items">The items to process, enumerated once.</param>
    /// <param name="action">The action invoked once for each item.</param>
    /// <returns>The input items in their original order after all actions succeed.</returns>
    /// <remarks>Actions may run concurrently. Exceptions are propagated by <see cref="Task.WhenAll(Task[])"/>.</remarks>
    public static async Task<IReadOnlyList<T>> ForEachAsync<T>(IEnumerable<T> items, Func<T, Task> action)
    {
#if NET8_0_OR_GREATER
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(action);
#else
        if (items is null)
        {
            throw new ArgumentNullException(nameof(items));
        }

        if (action is null)
        {
            throw new ArgumentNullException(nameof(action));
        }
#endif
        var snapshot = items.ToArray();
        await Task.WhenAll(snapshot.Select(InvokeAsync)).ConfigureAwait(false);
        return snapshot;

        async Task InvokeAsync(T item)
        {
            await action(item).ConfigureAwait(false);
        }
    }
}
