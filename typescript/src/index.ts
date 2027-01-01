/** Wait for a condition instead of sleeping, and say what was waited for when time runs out. */

import { currentRecorder, describeError, describeValue, WaitReport } from "./report.ts";

export { record, recordAll, WaitReport, type WaitDetails } from "./report.ts";

/** Called for each attempt. The signal is aborted when time runs out, so that a request can stop too. */
export type Condition<T> = (signal: AbortSignal) => T | PromiseLike<T>;

export interface WaitOptions {
    /** The longest wait in milliseconds. Infinity waits without an end. */
    timeout: number;
    /** The milliseconds between two attempts. The default is 200. */
    interval?: number | undefined;
    /** What the wait is for, such as "order 42 to ship". Put no secret in it, because it ends up in logs. */
    description?: string | undefined;
    /** Whether an error of the condition counts as an attempt that did not succeed. Keep it narrow. */
    ignore?: ((error: unknown) => boolean) | undefined;
    /** Cancels the wait, which then throws the reason of the signal. */
    signal?: AbortSignal | undefined;
}

export interface WaitForValueOptions<T> extends WaitOptions {
    /** Whether this is the value to wait for. The bug report of a timeout shows the last one that was not. */
    until: (value: T) => boolean;
}

export type Truthy<T> = T extends false | 0 | 0n | "" | null | undefined ? never : T;

/** The condition was not met in time. The cause is the ignored error of the last attempt, if any. */
export class WaitTimeoutError extends Error {
    override readonly name = "WaitTimeoutError";
    /** What the wait saw. Its `toBugReport()` can be pasted into a bug tracker. */
    readonly report: WaitReport;

    constructor(message: string, report: WaitReport, options?: ErrorOptions) {
        super(message, options);
        this.report = report;
    }

    get attempts(): number {
        return this.report.attempts;
    }
}

/**
 * Calls the condition until it returns something true, or a value that passes `until`, and returns that.
 *
 * There is always at least one attempt. The timeout also ends a call that hangs.
 */
export function waitUntil<T>(condition: Condition<T>, options: WaitForValueOptions<T>): Promise<T>;
export function waitUntil<T>(condition: Condition<T>, options: WaitOptions): Promise<Truthy<Awaited<T>>>;
export async function waitUntil<T>(
    condition: Condition<T>,
    options: WaitOptions & { until?: (value: T) => boolean },
): Promise<T> {
    const wait = new Wait<T>(options, "the condition");
    await wait.run(condition, options.until ?? Boolean);
    return wait.valueOrError();
}

/** Calls the condition until it returns something false. */
export async function waitWhile(condition: Condition<unknown>, options: WaitOptions): Promise<void> {
    const wait = new Wait<unknown>(options, "the condition to end");
    await wait.run(condition, (value) => !value);
    wait.valueOrError();
}

/** Like `waitUntil`, but returns whether the condition was met. Running out of time is no error. */
export async function tryWaitUntil(condition: Condition<unknown>, options: WaitOptions): Promise<boolean> {
    const wait = new Wait<unknown>(options, "the condition");
    await wait.run(condition, Boolean);
    return wait.matched;
}

const LONGEST_TIMER = 2 ** 31 - 1;
const TIME_IS_UP = Symbol("time is up");

/** One wait, and what it has seen so far. */
class Wait<T> {
    matched: boolean = false;
    readonly #timeout: number;
    readonly #interval: number;
    readonly #description: string;
    readonly #ignore: (error: unknown) => boolean;
    readonly #signal: AbortSignal | undefined;
    readonly #start = performance.now();
    #attempts = 0;
    #seen: { value: T } | undefined;
    #lastError: { error: unknown } | undefined;

    constructor(options: WaitOptions, description: string) {
        const { timeout, interval = 200 } = options;
        if (!(timeout >= 0)) throw new RangeError(`The timeout has to be 0 or more, not ${timeout}.`);
        if (!(interval >= 1 && interval < Infinity))
            throw new RangeError(`The interval has to be at least a millisecond, not ${interval}.`);
        this.#timeout = timeout;
        this.#interval = interval;
        this.#description = options.description?.trim() || description;
        this.#ignore = options.ignore ?? (() => false);
        this.#signal = options.signal;
    }

    async run(condition: Condition<T>, test: (value: T) => boolean): Promise<void> {
        try {
            await this.#poll(condition, test);
        } catch (error) {
            this.matched = false;
            currentRecorder()?.(this.#report({ error }));
            throw error;
        }
        currentRecorder()?.(this.#report());
    }

    valueOrError(): T {
        if (this.matched && this.#seen) return this.#seen.value;
        const time = this.#timeout / 1000;
        const message = `Timed out after ${time}s waiting for ${this.#description} (attempts: ${this.#attempts}).`;
        const cause = this.#lastError && { cause: this.#lastError.error };
        throw new WaitTimeoutError(message, this.#report(), cause);
    }

    get #left(): number {
        return this.#start + this.#timeout - performance.now();
    }

    async #poll(condition: Condition<T>, test: (value: T) => boolean): Promise<void> {
        while (true) {
            this.#signal?.throwIfAborted();
            this.#attempts++;
            try {
                const value = await this.#attempt(condition);
                if (value === TIME_IS_UP) return;
                this.#seen = { value };
                this.#lastError = undefined;
                this.matched = test(value);
            } catch (error) {
                if (this.#signal?.aborted || !this.#ignore(error)) throw error;
                this.#lastError = { error };
            }
            // A promise counts as true, so the wait would end without having checked anything.
            if (typeof (this.matched as unknown as PromiseLike<unknown> | undefined)?.then === "function") {
                this.matched = false;
                throw new TypeError(
                    "The function in `until` can't be asynchronous. Do that work in the condition.",
                );
            }
            const left = this.#left;
            if (this.matched || left <= 0) return;
            await sleep(Math.min(this.#interval, left, LONGEST_TIMER), this.#signal);
        }
    }

    /** Runs the condition until it ends, time runs out, or the wait is cancelled. */
    async #attempt(condition: Condition<T>): Promise<T | typeof TIME_IS_UP> {
        const stop = new AbortController();
        let timer: NodeJS.Timeout | undefined;
        let cancel = () => {};
        const end = new Promise<typeof TIME_IS_UP>((resolve, reject) => {
            const left = this.#left;
            if (left <= LONGEST_TIMER)
                timer = setTimeout(
                    () => {
                        resolve(TIME_IS_UP);
                        stop.abort(new Error("The time of the wait is up."));
                    },
                    Math.max(0, left),
                );
            cancel = () => {
                reject(this.#signal?.reason);
                stop.abort(this.#signal?.reason);
            };
            this.#signal?.addEventListener("abort", cancel);
        });
        try {
            return await Promise.race([(async () => condition(stop.signal))(), end]);
        } finally {
            clearTimeout(timer);
            this.#signal?.removeEventListener("abort", cancel);
        }
    }

    #report(ended?: { error: unknown }): WaitReport {
        const last = ended ?? this.#lastError;
        return new WaitReport({
            description: this.#description,
            timeout: this.#timeout,
            interval: this.#interval,
            elapsed: performance.now() - this.#start,
            attempts: this.#attempts,
            succeeded: this.matched,
            timedOut: !this.matched && !ended,
            lastValue: this.#seen && !this.matched ? describeValue(this.#seen.value) : undefined,
            lastError: last && describeError(last.error),
        });
    }
}

function sleep(milliseconds: number, signal: AbortSignal | undefined): Promise<void> {
    return new Promise((resolve, reject) => {
        const cancel = () => {
            clearTimeout(timer);
            reject(signal?.reason);
        };
        const timer = setTimeout(() => {
            signal?.removeEventListener("abort", cancel);
            resolve();
        }, milliseconds);
        signal?.addEventListener("abort", cancel);
    });
}
