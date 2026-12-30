package com.o0lp.waitr;

import java.time.Duration;
import java.util.Optional;

/**
 * What a wait was for, how long it took, how often it checked, and what it saw last.
 *
 * <p>The last value and the last error are written as they are. Don't wait for a value that has a secret in it, or leave
 * the report out of your logs then.
 *
 * @param description what the wait was for
 * @param timeout the longest wait, or {@link Waiter#FOREVER}
 * @param interval the time between two attempts
 * @param elapsed the time that the wait took
 * @param attempts how often the condition was checked
 * @param succeeded whether the condition was met
 * @param timedOut whether time ran out. If it neither succeeded nor timed out, it ended with {@code lastError}.
 * @param lastValue the last value that did not match, unless it says nothing, such as true or false
 * @param lastError the exception that ended the wait, or the ignored one of the last attempt
 */
public record WaitReport(
        String description,
        Duration timeout,
        Duration interval,
        Duration elapsed,
        int attempts,
        boolean succeeded,
        boolean timedOut,
        Optional<String> lastValue,
        Optional<String> lastError) {

    /**
     * Writes a bug report in Markdown that can be pasted into a work item without editing.
     *
     * @return the report
     */
    public String toBugReport() {
        var title = succeeded ? "Waited" : timedOut ? "Timed out waiting" : "Stopped waiting";
        var hasLimit = !timeout.equals(Waiter.FOREVER);
        var limit = hasLimit ? "for at most " + Texts.duration(timeout) : "without a limit";
        var within = hasLimit ? " within " + Texts.duration(timeout) : "";
        var text = new StringBuilder()
                .append("# %s for %s\n\n".formatted(title, description.replaceAll("[\r\n]+", " ")))
                .append("## Steps to reproduce\n\n")
                .append("Wait for %s, %s. Check every %s.\n\n".formatted(description, limit, Texts.duration(interval)))
                .append("## Expected result\n\n")
                .append("The wait for %s succeeds%s.\n\n".formatted(description, within))
                .append("## Actual result\n\n")
                .append("The wait %s.".formatted(outcome()));
        lastValue.ifPresent(value -> text.append(block("Last value", value)));
        lastError.ifPresent(error -> text.append(block("Last error", error)));
        return text.toString();
    }

    private static String block(String name, String value) {
        var fence = value.contains("```") ? "````" : "```";
        return "\n\n**%s:**\n\n%stext\n%s\n%s".formatted(name, fence, value, fence);
    }

    /** Writes it on one line for a log, unless the last value or the last error has more lines. */
    @Override
    public String toString() {
        var text = "Waited for %s: %s.".formatted(description, outcome());
        if (lastValue.isPresent()) text += " Last value: " + lastValue.get();
        if (lastError.isPresent()) text += (lastValue.isPresent() ? "\n" : " ") + "Last error: " + lastError.get();
        return text;
    }

    private String outcome() {
        var verb = succeeded ? "succeeded" : timedOut ? "timed out" : "was stopped";
        return "%s after %s, %s".formatted(verb, Texts.duration(elapsed), Texts.count(attempts, "attempt"));
    }
}
