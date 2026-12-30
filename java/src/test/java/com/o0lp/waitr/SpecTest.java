package com.o0lp.waitr;

import static org.junit.jupiter.api.Assertions.assertEquals;
import static org.junit.jupiter.api.Assertions.assertThrows;

import com.google.gson.JsonArray;
import com.google.gson.JsonElement;
import com.google.gson.JsonObject;
import com.google.gson.JsonParser;
import java.io.IOException;
import java.nio.file.Files;
import java.nio.file.Path;
import java.time.Duration;
import java.util.List;
import java.util.concurrent.atomic.AtomicInteger;
import java.util.stream.Stream;
import java.util.stream.StreamSupport;
import org.junit.jupiter.api.DynamicTest;
import org.junit.jupiter.api.TestFactory;

/** Runs the cases of the spec folder, which the Waitr of every language must pass. */
class SpecTest {
    static class NotThere extends Exception {
        private static final long serialVersionUID = 1;

        NotThere(String message) {
            super(message);
        }
    }

    private static Stream<JsonObject> read(String name) throws IOException {
        var json = JsonParser.parseString(Files.readString(Path.of("../spec", name + ".json")));
        return StreamSupport.stream(json.getAsJsonArray().spliterator(), false).map(JsonElement::getAsJsonObject);
    }

    private static Duration seconds(JsonElement value) {
        return value.isJsonNull() ? Waiter.FOREVER : Duration.ofNanos(Math.round(value.getAsDouble() * 1e9));
    }

    @TestFactory
    Stream<DynamicTest> waits() throws IOException {
        return read("waits")
                .map(item -> DynamicTest.dynamicTest(item.get("name").getAsString(), () -> check(item)));
    }

    private static void check(JsonObject item) throws NotThere {
        var results = item.getAsJsonArray("results");
        var calls = new AtomicInteger();
        Condition<NotThere> condition = () -> {
            var result = results.get(Math.min(calls.getAndIncrement(), results.size() - 1))
                    .getAsJsonPrimitive();
            if (result.isString()) throw new NotThere("not there");
            return result.getAsBoolean();
        };
        var timeout = item.has("timeout") ? seconds(item.get("timeout")) : Duration.ofSeconds(30);
        var plain = Waiter.upTo(timeout).every(Duration.ofMillis(1)).describedAs("the order");
        var waiter = item.has("ignore") ? plain.ignoring(NotThere.class) : plain;
        Condition<NotThere> wait = () -> {
            if (item.get("wait").getAsString().equals("until")) waiter.until(condition);
            else waiter.whileTrue(condition);
            return true;
        };
        var attempts = item.get("attempts").getAsInt();
        switch (item.get("outcome").getAsString()) {
            case "done" -> wait.check();
            case "throws" -> assertThrows(NotThere.class, wait::check);
            default -> {
                var error = assertThrows(WaitTimeoutException.class, wait::check);
                assertEquals(
                        "Timed out after 0s waiting for the order (attempts: %d).".formatted(attempts),
                        error.getMessage());
                assertEquals(attempts, error.report().attempts());
                assertEquals(item.has("keepsException"), error.getCause() instanceof NotThere);
            }
        }
        assertEquals(attempts, calls.get());
    }

    @TestFactory
    Stream<DynamicTest> reports() throws IOException {
        return read("reports")
                .map(item -> DynamicTest.dynamicTest(item.get("name").getAsString(), () -> checkReport(item)));
    }

    private static void checkReport(JsonObject item) {
        var results = item.getAsJsonArray("attempts");
        var calls = new AtomicInteger();
        var plain = Waiter.upTo(seconds(item.get("timeout")))
                .every(seconds(item.get("interval")))
                .describedAs(item.get("description").getAsString());
        var waiter = item.has("ignore") ? plain.ignoring(NotThere.class) : plain;
        try (var recorder = WaitRecorder.start()) {
            try {
                waiter.until(
                        () -> {
                            var result = results.get(Math.min(calls.getAndIncrement(), results.size() - 1));
                            if (result.isJsonObject())
                                throw new NotThere(
                                        result.getAsJsonObject().get("error").getAsString());
                            return result instanceof JsonArray list ? list.asList() : result.getAsString();
                        },
                        value -> item.has("until")
                                && value.equals(item.get("until").getAsString()));
            } catch (NotThere | WaitTimeoutException expected) {
                // The report says it.
            }
            assertEquals(1, recorder.waits().size());
            var report = recorder.waits().get(0);
            assertEquals(calls.get(), report.attempts());
            assertEquals(item.get("line").getAsString(), neutral(report.toString()));
            if (item.has("report")) assertEquals(lines(item.get("report")), neutral(report.toBugReport()));
        }
    }

    private static String lines(JsonElement lines) {
        List<String> texts = lines.getAsJsonArray().asList().stream()
                .map(JsonElement::getAsString)
                .toList();
        return String.join("\n", texts);
    }

    private static String neutral(String text) {
        return text.replaceAll("after [\\d.]+ m?s", "after {time}")
                .replaceAll("\\d+ attempts", "{n} attempts")
                .replace("NotThere:", "{type}:");
    }
}
