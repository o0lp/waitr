import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { test } from "node:test";
import { record, type WaitReport, waitUntil, waitWhile, WaitTimeoutError } from "../src/index.ts";

/** Runs the cases of the spec folder, which the Waitr of every language must pass. */
function read(name: string): any[] {
    return JSON.parse(readFileSync(new URL(`../../spec/${name}.json`, import.meta.url), "utf8"));
}

class NotThere extends Error {
    override name = "NotThere";
}
const ignore = (error: unknown) => error instanceof NotThere;

for (const kind of ["plain", "async"])
    for (const item of read("waits"))
        test(`${item.name} (${kind})`, async () => {
            let attempts = 0;
            const next = () => {
                const result = item.results[Math.min(attempts++, item.results.length - 1)];
                if (result === "throw") throw new NotThere("not there");
                return result;
            };
            const wait = (item.wait === "until" ? waitUntil : waitWhile)(
                kind === "async" ? async () => next() : next,
                {
                    timeout: item.timeout === undefined ? 30_000 : item.timeout * 1000,
                    interval: 1,
                    description: "the order",
                    ignore: item.ignore ? ignore : undefined,
                },
            );
            if (item.outcome === "done") await wait;
            else if (item.outcome === "throws") await assert.rejects(wait, NotThere);
            else
                await assert.rejects(wait, (error) => {
                    assert(error instanceof WaitTimeoutError);
                    assert.equal(
                        error.message,
                        `Timed out after 0s waiting for the order (attempts: ${item.attempts}).`,
                    );
                    assert.equal(error.attempts, item.attempts);
                    assert.equal(error.cause instanceof NotThere, item.keepsException ?? false);
                    return true;
                });
            assert.equal(attempts, item.attempts);
        });

for (const item of read("reports"))
    test(`the report of ${item.name}`, async () => {
        let calls = 0;
        let report: WaitReport | undefined;
        await record(async (waits) => {
            const wait = waitUntil<unknown>(
                () => {
                    const result = item.attempts[Math.min(calls++, item.attempts.length - 1)];
                    if (result?.error) throw new NotThere(result.error);
                    return result;
                },
                {
                    timeout: item.timeout === null ? Infinity : item.timeout * 1000,
                    interval: item.interval * 1000,
                    until: (value) => value === item.until,
                    description: item.description,
                    ignore: item.ignore ? ignore : undefined,
                },
            );
            await wait.catch(() => {});
            assert.equal(waits.length, 1);
            report = waits[0];
        });
        assert(report);
        assert.equal(report.attempts, calls);
        assert.equal(neutral(String(report)), item.line);
        if (item.report) assert.deepEqual(neutral(report.toBugReport()).split("\n"), item.report);
    });

function neutral(text: string): string {
    return text
        .replace(/after [\d.]+ m?s/g, "after {time}")
        .replace(/\d+ attempts/g, "{n} attempts")
        .replaceAll("NotThere:", "{type}:");
}
