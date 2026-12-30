/** How a wait ended, as text for a log or a bug report. It is the same in every language, see spec/. */

import { AsyncLocalStorage } from "node:async_hooks";
import { inspect } from "node:util";

const MAX_LENGTH = 1000;
const MAX_ITEMS = 10;

export interface WaitDetails {
    readonly description: string;
    /** The longest wait in milliseconds, or Infinity. */
    readonly timeout: number;
    /** The milliseconds between two attempts. */
    readonly interval: number;
    /** The milliseconds that the wait took. */
    readonly elapsed: number;
    readonly attempts: number;
    readonly succeeded: boolean;
    /** If it neither succeeded nor timed out, it was cancelled or ended by `lastError`. */
    readonly timedOut: boolean;
    /** The last value that did not match. Undefined for true, false and a function. */
    readonly lastValue: string | undefined;
    /** The error that ended the wait, or the ignored one of the last attempt. */
    readonly lastError: string | undefined;
}

export interface WaitReport extends WaitDetails {}

/**
 * What a wait was for, how long it took, how often it checked, and what it saw last.
 *
 * The last value and the last error are written as they are. Don't wait for a value that has a secret in it,
 * or leave the report out of your logs then.
 */
export class WaitReport {
    constructor(details: WaitDetails) {
        Object.assign(this, details);
    }

    /** Writes a bug report in Markdown that can be pasted into a work item without editing. */
    toBugReport(): string {
        const title = this.succeeded ? "Waited" : this.timedOut ? "Timed out waiting" : "Stopped waiting";
        const hasLimit = Number.isFinite(this.timeout);
        const limit = hasLimit ? `for at most ${duration(this.timeout)}` : "without a limit";
        const within = hasLimit ? ` within ${duration(this.timeout)}` : "";
        const parts = [
            `# ${title} for ${this.description.split(/[\r\n]+/).join(" ")}`,
            "## Steps to reproduce",
            `Wait for ${this.description}, ${limit}. Check every ${duration(this.interval)}.`,
            "## Expected result",
            `The wait for ${this.description} succeeds${within}.`,
            "## Actual result",
            `The wait ${outcome(this)}.`,
        ];
        for (const [name, value] of [
            ["Last value", this.lastValue],
            ["Last error", this.lastError],
        ]) {
            if (value !== undefined) {
                const fence = value.includes("```") ? "````" : "```";
                parts.push(`**${name}:**`, `${fence}text\n${value}\n${fence}`);
            }
        }
        return parts.join("\n\n");
    }

    toString(): string {
        let text = `Waited for ${this.description}: ${outcome(this)}.`;
        if (this.lastValue !== undefined) text += ` Last value: ${this.lastValue}`;
        if (this.lastError !== undefined)
            text += `${this.lastValue === undefined ? " " : "\n"}Last error: ${this.lastError}`;
        return text;
    }
}

const recorder = new AsyncLocalStorage<(report: WaitReport) => void>();

/**
 * Lists every wait inside `run`, also one that succeeded or was cancelled, and returns what `run` returns.
 *
 * Tests that run at the same time don't see each other's waits. `onWait` is called for each one too. A recording
 * inside another one takes its place until it ends.
 */
export function record<T>(run: (waits: readonly WaitReport[]) => T, onWait?: (wait: WaitReport) => void): T {
    const waits: WaitReport[] = [];
    return recorder.run(
        (wait) => {
            waits.push(wait);
            onWait?.(wait);
        },
        () => run(waits),
    );
}

const listeners = new Set<(item: WaitReport) => void>();

/**
 * Calls `onWait` for every wait of the process, until you call the function that it returns.
 *
 * This is for the setup of a test runner, whose hooks can't put a function around a test. It doesn't see what is
 * inside `record`.
 */
export function recordAll(onWait: (item: WaitReport) => void): () => void {
    const listener = (item: WaitReport) => onWait(item);
    listeners.add(listener);
    return () => void listeners.delete(listener);
}

export function currentRecorder(): ((item: WaitReport) => void) | undefined {
    const own = recorder.getStore();
    if (own || !listeners.size) return own;
    return (item) => {
        for (const listener of listeners) listener(item);
    };
}

export function describeError(error: unknown): string {
    if (!(error instanceof Error)) return describeValue(error) ?? "an unknown error";
    return error.message ? `${error.name}: ${error.message}` : error.name;
}

/** Writes a value. A value that can't be written never hides the timeout. */
export function describeValue(value: unknown): string | undefined {
    let text;
    try {
        text = Array.isArray(value) || value instanceof Set ? describeItems([...value]) : describeOne(value);
    } catch {
        return undefined;
    }
    return text === undefined || text.length <= MAX_LENGTH ? text : `${text.slice(0, MAX_LENGTH)}… (cut)`;
}

function describeItems(items: unknown[]): string {
    const total = count(items.length, "item");
    const known = items.slice(0, MAX_ITEMS).map(describeOne);
    if (!items.length || known.includes(undefined)) return total;
    return `${total}: ${known.join(", ")}${items.length > MAX_ITEMS ? ", …" : ""}`;
}

function describeOne(value: unknown): string | undefined {
    if (typeof value === "boolean" || typeof value === "function") return undefined;
    if (typeof value === "string") return value || "an empty text";
    return typeof value === "object" && value !== null
        ? inspect(value, { breakLength: Infinity, compact: true, maxStringLength: MAX_LENGTH })
        : String(value);
}

function outcome(wait: WaitDetails): string {
    const verb = wait.succeeded ? "succeeded" : wait.timedOut ? "timed out" : "was stopped";
    return `${verb} after ${duration(wait.elapsed)}, ${count(wait.attempts, "attempt")}`;
}

function count(number: number, name: string): string {
    return `${number} ${name}${number === 1 ? "" : "s"}`;
}

function duration(milliseconds: number): string {
    if (milliseconds < 1000) return `${Math.round(milliseconds)} ms`;
    return `${(milliseconds / 1000).toFixed(1).replace(/\.0$/, "")} s`;
}
