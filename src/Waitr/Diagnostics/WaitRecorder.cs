namespace Waitr.Diagnostics;

/// <summary>Tells a test how each of its waits ended, so that this can be part of its log or its bug report. Nothing is recorded unless a test asks for it.</summary>
public static class WaitRecorder
{
    private static readonly AsyncLocal<Recording?> Current = new();

    internal static bool IsActive => Find() is not null;

    /// <summary>Calls <paramref name="onWait"/> after each wait of <see cref="Wait"/> and <see cref="Waiter"/> that this test makes, whether or not it succeeded.</summary>
    /// <remarks>
    /// This covers the current asynchronous flow and everything that it starts, so tests that run in parallel do not see each other's waits.
    /// The callback can run on several threads when a test waits for several things at once, and an exception from it reaches the test.
    /// </remarks>
    /// <param name="onWait">Receives the report of the wait.</param>
    /// <returns>Stops the recording when disposed. An outer recording continues then.</returns>
    public static IDisposable Start(Action<WaitReport> onWait)
    {
        var recording = new Recording(onWait ?? throw new ArgumentNullException(nameof(onWait)), Current.Value);
        Current.Value = recording;
        return recording;
    }

    internal static void Record(WaitReport report) => Find()?.OnWait(report);

    // A recording can be disposed in another asynchronous flow than the one that waits next.
    private static Recording? Find()
    {
        var recording = Current.Value;
        while (recording is { IsStopped: true })
        {
            recording = recording.Outer;
        }

        return recording;
    }

    private sealed class Recording(Action<WaitReport> onWait, Recording? outer) : IDisposable
    {
        public Action<WaitReport> OnWait { get; } = onWait;

        public Recording? Outer { get; } = outer;

        public bool IsStopped { get; private set; }

        public void Dispose()
        {
            IsStopped = true;
            if (ReferenceEquals(Current.Value, this))
            {
                Current.Value = Outer;
            }
        }
    }
}
