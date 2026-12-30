package com.o0lp.waitr;

import java.math.BigDecimal;
import java.math.RoundingMode;
import java.time.Duration;
import java.util.ArrayList;
import java.util.Arrays;
import java.util.Collection;
import java.util.List;
import java.util.Optional;

/** Writes values and times. The texts are the same in every language, see spec/. */
final class Texts {
    private static final int MAX_LENGTH = 1000;
    private static final int MAX_ITEMS = 10;

    private Texts() {}

    static String describeError(Throwable error) {
        var name = error.getClass().getSimpleName();
        if (name.isEmpty()) name = error.getClass().getName();
        var message = error.getMessage();
        return message == null || message.isBlank() ? name : name + ": " + message;
    }

    /** Writes a value. A value that can't be written never hides the timeout. */
    static Optional<String> describeValue(Object value) {
        try {
            var text = value instanceof Collection<?> items
                    ? describeItems(new ArrayList<>(items))
                    : value instanceof Object[] array ? describeItems(Arrays.asList(array)) : describeOne(value);
            if (text == null || text.length() <= MAX_LENGTH) return Optional.ofNullable(text);
            return Optional.of(text.substring(0, MAX_LENGTH) + "… (cut)");
        } catch (RuntimeException error) {
            return Optional.empty();
        }
    }

    private static String describeItems(List<?> items) {
        var total = count(items.size(), "item");
        var known = new ArrayList<String>();
        for (var item : items.subList(0, Math.min(items.size(), MAX_ITEMS))) known.add(describeOne(item));
        if (items.isEmpty() || known.contains(null)) return total;
        return "%s: %s%s".formatted(total, String.join(", ", known), items.size() > MAX_ITEMS ? ", …" : "");
    }

    /** Null for what says nothing: true, false, and an object without a text of its own. */
    private static String describeOne(Object value) {
        if (value instanceof Boolean) return null;
        var text = String.valueOf(value);
        if (value != null && text.equals(value.getClass().getName() + "@" + Integer.toHexString(value.hashCode())))
            return null;
        return text.isEmpty() ? "an empty text" : text;
    }

    static String count(int number, String name) {
        return number + " " + name + (number == 1 ? "" : "s");
    }

    static String duration(Duration duration) {
        var milliseconds = Math.round(duration.toNanos() / 1e6);
        return milliseconds < 1000 ? milliseconds + " ms" : seconds(duration, 1) + " s";
    }

    static String seconds(Duration duration, int digits) {
        var seconds = BigDecimal.valueOf(duration.toNanos(), 9).setScale(digits, RoundingMode.HALF_UP);
        return seconds.signum() == 0 ? "0" : seconds.stripTrailingZeros().toPlainString();
    }
}
