using System.Collections;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;

namespace Waitr.Diagnostics;

/// <summary>How one wait ended: what it waited for, how long, how often it checked, and what it saw last.</summary>
/// <remarks>The last value and the last error are written as they are. Do not wait for a value that contains a secret, or leave the report out of your logs then.</remarks>
public sealed class WaitReport
{
    private const int MaxLength = 1000;
    private const int MaxItems = 10;
    private static readonly ConditionalWeakTable<Exception, WaitReport> Reports = new();

    internal WaitReport(string? description, TimeSpan timeout, TimeSpan interval, TimeSpan elapsed, bool succeeded, WaitProgress progress, Exception? error)
    {
        Description = string.IsNullOrWhiteSpace(description) ? "the condition" : description!.Trim();
        Timeout = timeout;
        Interval = interval;
        Elapsed = elapsed;
        Succeeded = succeeded;
        Attempts = progress.Attempts;
        TimedOut = !succeeded && error is null;
        LastValue = succeeded ? null : progress.LastValue;
        IgnoredException = progress.LastException;
        var lastError = error ?? progress.LastException;
        LastError = lastError is null ? null : lastError.GetType().Name + ": " + lastError.Message;
    }

    /// <summary>What the wait was for: the <see cref="Waiter.Description"/>, or "the condition" when there is none.</summary>
    public string Description { get; }

    /// <summary>The maximum wait, or <see cref="System.Threading.Timeout.InfiniteTimeSpan"/>.</summary>
    public TimeSpan Timeout { get; }

    /// <summary>The delay between two attempts.</summary>
    public TimeSpan Interval { get; }

    /// <summary>How long the wait really took.</summary>
    public TimeSpan Elapsed { get; }

    /// <summary>How often the condition was evaluated, or the value was requested.</summary>
    public int Attempts { get; }

    /// <summary>Whether the condition was met.</summary>
    public bool Succeeded { get; }

    /// <summary>Whether the time ran out. A wait that neither succeeded nor timed out was cancelled or ended by an exception, which is <see cref="LastError"/>.</summary>
    public bool TimedOut { get; }

    /// <summary>The last value that did not match, as text. Null after a success, for a true-or-false condition, and for a type that has no text of its own.</summary>
    public string? LastValue { get; }

    /// <summary>The type and message of the exception that ended the wait, or of the ignored one from the last completed attempt. Null when there was none.</summary>
    public string? LastError { get; }

    internal Exception? IgnoredException { get; }

    /// <summary>Finds the report of the wait that threw an exception.</summary>
    /// <param name="exception">The exception, which can have the timeout as an inner exception.</param>
    /// <returns>The report, or null when the exception is not a timeout from Waitr.</returns>
    public static WaitReport? From(Exception? exception)
    {
        for (; exception is not null; exception = exception.InnerException)
        {
            if (Reports.TryGetValue(exception, out var report))
            {
                return report;
            }
        }

        return null;
    }

    /// <summary>Writes the report as one line, for example <c>Waited for order 42 to ship: timed out after 30 s, 148 attempts. Last value: Packed</c>.</summary>
    /// <returns>The line. It has more lines when the last value or error has.</returns>
    public override string ToString()
    {
        var text = new StringBuilder("Waited for ").Append(Description).Append(": ").Append(Outcome()).Append('.');
        if (LastValue is not null)
        {
            text.Append(" Last value: ").Append(LastValue);
        }

        if (LastError is not null)
        {
            text.Append(LastValue is null ? " " : "\n").Append("Last error: ").Append(LastError);
        }

        return text.ToString();
    }

    /// <summary>Writes a bug report in Markdown that can be pasted into a work item without editing.</summary>
    /// <returns>A title, what was awaited and for how long, the expected and the actual result, and what the wait saw last.</returns>
    public string ToBugReport()
    {
        var limit = Timeout == System.Threading.Timeout.InfiniteTimeSpan ? "without a limit" : "for at most " + Duration(Timeout);
        var text = new StringBuilder("# ")
            .Append(Succeeded ? "Waited for " : TimedOut ? "Timed out waiting for " : "Stopped waiting for ").Append(OneLine(Description)).Append('\n')
            .Append("\n## Steps to reproduce\n\nWait for ").Append(Description).Append(", ").Append(limit)
            .Append(". Check every ").Append(Duration(Interval)).Append(".\n")
            .Append("\n## Expected result\n\nThe wait for ").Append(Description).Append(" succeeds");
        if (Timeout != System.Threading.Timeout.InfiniteTimeSpan)
        {
            text.Append(" within ").Append(Duration(Timeout));
        }

        var outcome = Outcome();
        text.Append(".\n\n## Actual result\n\nThe wait ").Append(outcome).Append(".\n");
        Append(text, "Last value", LastValue);
        Append(text, "Last error", LastError);
        return text.ToString().TrimEnd('\n');
    }

    internal static TimeoutException Attach(WaitReport report, TimeoutException exception)
    {
        Reports.Add(exception, report);
        return exception;
    }

    // The value is only read when a wait has already failed, and its text must never turn a timeout into another exception.
    internal static string? Describe(object? value)
    {
        try
        {
            var text = value is ICollection items ? DescribeItems(items) : DescribeOne(value);
            return text is null || text.Length <= MaxLength ? text : new StringBuilder(text, 0, MaxLength, MaxLength + 8).Append("… (cut)").ToString();
        } catch (Exception error) when (error is not OutOfMemoryException)
        {
            return null;
        }
    }

    private static string? DescribeItems(ICollection items)
    {
        var texts = items.Cast<object?>().Take(MaxItems).Select(DescribeOne).ToArray();
        var count = items.Count.ToString(CultureInfo.InvariantCulture) + (items.Count == 1 ? " item" : " items");
        return items.Count == 0 || texts.Contains(null)
            ? count
            : count + ": " + string.Join(", ", texts) + (items.Count > MaxItems ? ", …" : string.Empty);
    }

    private static string? DescribeOne(object? value)
    {
        if (value is null)
        {
            return "null";
        }

        if (value is bool)
        {
            return null;
        }

        var text = value is IFormattable formattable ? formattable.ToString(null, CultureInfo.InvariantCulture) : value.ToString();
        // Without a text of its own, a type only writes its name.
        return text == value.GetType().ToString() ? null : text is { Length: 0 } ? "an empty text" : text;
    }

    private static void Append(StringBuilder text, string name, string? value)
    {
        if (value is null)
        {
            return;
        }

        text.Append("\n**").Append(name).Append(":**");
        var fence = value.Contains("```") ? "````" : "```";
        text.Append("\n\n").Append(fence).Append("text\n").Append(value.Replace("\r\n", "\n")).Append('\n').Append(fence).Append('\n');
    }

    private static string OneLine(string text) => string.Join(" ", text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries));

    private static string Duration(TimeSpan duration) => duration < TimeSpan.FromSeconds(1)
        ? duration.TotalMilliseconds.ToString("0", CultureInfo.InvariantCulture) + " ms"
        : duration.TotalSeconds.ToString("0.#", CultureInfo.InvariantCulture) + " s";

    private string Outcome()
    {
        var verb = Succeeded ? "succeeded" : TimedOut ? "timed out" : "was stopped";
        return verb + " after " + Duration(Elapsed) + ", " + Attempts.ToString(CultureInfo.InvariantCulture) + (Attempts == 1 ? " attempt" : " attempts");
    }
}
