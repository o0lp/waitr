namespace Waitr.Diagnostics;

/// <summary>What a running wait has seen so far.</summary>
internal sealed class WaitProgress
{
    private object? value;
    private bool hasValue;

    public int Attempts { get; set; }

    public Exception? LastException { get; set; }

    public string? LastValue => hasValue ? WaitReport.Describe(value) : null;

    // Called for each attempt, so it only keeps the value. A true-or-false answer says nothing, and stays unboxed.
    public void Saw<T>(T latest)
    {
        if (typeof(T) != typeof(bool))
        {
            value = latest;
            hasValue = true;
        }
    }
}
