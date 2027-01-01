import assert from "node:assert/strict";
import { setTimeout as delay } from "node:timers/promises";
import { test } from "node:test";
import { record, recordAll, tryWaitUntil, waitUntil, waitWhile, WaitTimeoutError } from "../src/index.ts";

const never = () => new Promise<never>(() => {});

test("the value comes back, without the types that count as false", async () => {
    const values: (null | { status: string })[] = [null, null, { status: "paid" }];
    const order: { status: string } = await waitUntil(() => values.shift() || null, {
        timeout: 5000,
        interval: 1,
    });
    assert.equal(order.status, "paid");
    assert.equal(await waitUntil(async () => 0, { timeout: 5000, until: (value) => value === 0 }), 0);
});

test("the time is kept", async () => {
    const start = performance.now();
    await assert.rejects(
        waitUntil(() => false, { timeout: 100, interval: 60_000 }),
        /after 0.1s/,
    );
    const elapsed = performance.now() - start;
    assert(elapsed > 90 && elapsed < 2000, String(elapsed));
});

test("a zero timeout does not schedule a negative timer delay", async () => {
    const warnings: Error[] = [];
    const onWarning = (warning: Error) => warnings.push(warning);
    process.on("warning", onWarning);
    try {
        assert.equal(await waitUntil(() => true, { timeout: 0 }), true);
        await assert.rejects(
            waitUntil(() => false, { timeout: 0 }),
            WaitTimeoutError,
        );
        await new Promise<void>((resolve) => setImmediate(resolve));
        assert.equal(warnings.filter((warning) => warning.name === "TimeoutNegativeWarning").length, 0);
    } finally {
        process.off("warning", onWarning);
    }
});

test("a deadline reached between checks does not schedule a negative delay", async (t) => {
    const times = [0, 0, 0, 1, 2];
    t.mock.method(performance, "now", () => times.shift() ?? 2);
    const warnings: Error[] = [];
    const onWarning = (warning: Error) => warnings.push(warning);
    process.on("warning", onWarning);
    try {
        await assert.rejects(
            waitUntil(() => false, { timeout: 1.5, interval: 1 }),
            WaitTimeoutError,
        );
        await new Promise<void>((resolve) => setImmediate(resolve));
        assert.equal(warnings.filter((warning) => warning.name === "TimeoutNegativeWarning").length, 0);
    } finally {
        process.off("warning", onWarning);
    }
});

test("trying returns the result, and hides no other timeout", async () => {
    assert.equal(await tryWaitUntil(() => true, { timeout: 1000 }), true);
    assert.equal(await tryWaitUntil(() => false, { timeout: 0 }), false);
    const inner = () => waitUntil(() => false, { timeout: 0, description: "inner" });
    await assert.rejects(tryWaitUntil(inner, { timeout: 5000 }), /inner/);
});

test("a call that hangs is interrupted, and its signal is aborted", async () => {
    let signal: AbortSignal | undefined;
    const hangs = (given: AbortSignal) => ((signal = given), never());
    const wait = waitUntil(hangs, { timeout: 50, description: "the service", ignore: () => true });
    await assert.rejects(wait, /waiting for the service \(attempts: 1\)/);
    assert.equal(signal?.aborted, true);
});

test("a call that fails after the end is no unhandled error", async () => {
    const late = async () => {
        await delay(40);
        throw new Error("late");
    };
    await assert.rejects(waitUntil(late, { timeout: 10 }), WaitTimeoutError);
    await delay(60); // An unhandled rejection would fail this test.
});

for (const [name, condition] of [
    ["between two attempts", () => false],
    ["during an attempt", never],
] as const)
    test(`cancelling ${name} ends the wait at once`, async () => {
        const reason = new Error("the test is over");
        const cancel = new AbortController();
        setTimeout(() => cancel.abort(reason), 20);
        await record(async (waits) => {
            const start = performance.now();
            const wait = waitWhile(async () => !(await condition()), {
                timeout: Infinity,
                interval: 60_000,
                signal: cancel.signal,
                ignore: () => true,
            });
            await assert.rejects(wait, reason);
            assert(performance.now() - start < 5000);
            assert.equal(waits[0]?.succeeded || waits[0]?.timedOut, false);
            assert.equal(waits[0]?.lastError, "Error: the test is over");
        });
        await assert.rejects(
            waitUntil(() => true, { timeout: 1, signal: cancel.signal }),
            reason,
        );
    });

test("an asynchronous until never passes by accident", async () => {
    const until = (async () => false) as unknown as () => boolean;
    await assert.rejects(
        waitUntil(() => 1, { timeout: 1000, until, ignore: () => true }),
        TypeError,
    );
});

test("a TypeError can be ignored, because fetch throws one when a server is not up", async () => {
    let calls = 0;
    const start = () => {
        if (++calls < 3) throw new TypeError("fetch failed");
        return true;
    };
    await waitUntil(start, { timeout: 5000, interval: 1, ignore: (error) => error instanceof TypeError });
    assert.equal(calls, 3);
});

for (const [timeout, interval] of [
    [-1, 1],
    [NaN, 1],
    [1, 0],
    [1, Infinity],
    [1, NaN],
] as const)
    test(`impossible times are refused: ${timeout}, ${interval}`, async () => {
        await assert.rejects(
            waitUntil(() => true, { timeout, interval }),
            RangeError,
        );
    });

test("values are written so that people can read them", async () => {
    class Order {
        status = "Packed";
    }
    const cases: [unknown, string | undefined][] = [
        [{ status: "Packed" }, "{ status: 'Packed' }"],
        [new Order(), "Order { status: 'Packed' }"],
        [new Set([1]), "1 item: 1"],
        [[{ a: 1 }, "b"], "2 items: { a: 1 }, b"],
        [[true], "1 item"],
        [null, "null"],
        [undefined, "undefined"],
        [1.5, "1.5"],
        [true, undefined],
        [() => 1, undefined],
        ["x".repeat(2000), "x".repeat(1000) + "… (cut)"],
    ];
    for (const [value, expected] of cases)
        await assert.rejects(
            waitUntil(() => value, { timeout: 0, until: () => false }),
            (error) => {
                assert(error instanceof WaitTimeoutError);
                assert.equal(error.report.lastValue, expected);
                return true;
            },
        );
});

test("each recording has its own waits", async () => {
    const seen: string[] = [];
    const one = async (name: string) =>
        record(
            async (waits) => {
                for (let count = 0; count < 3; count++) {
                    await tryWaitUntil(() => delay(1, true), { timeout: 1000, description: name });
                }
                return waits.map((wait) => wait.description);
            },
            (wait) => seen.push(wait.description),
        );
    assert.deepEqual(await Promise.all([one("a"), one("b")]), [Array(3).fill("a"), Array(3).fill("b")]);
    assert.equal(seen.length, 6);
});

test("a setup can record everything outside of record", async () => {
    const seen: string[] = [];
    const stop = recordAll(({ description }) => seen.push(description));
    await waitUntil(() => true, { timeout: 0, description: "one" });
    await record(() => waitUntil(() => true, { timeout: 0, description: "two" }));
    stop();
    await waitUntil(() => true, { timeout: 0, description: "three" });
    assert.deepEqual(seen, ["one"]);
});
