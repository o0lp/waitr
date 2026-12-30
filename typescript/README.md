# Waitr for TypeScript

Tests that sleep are slow or flaky. Waitr checks a condition until it is met, and when time runs out it says what was awaited and what it saw last.

```shell
npm install --save-dev @o0lp/waitr
```

```ts
import { waitUntil } from "@o0lp/waitr";

const order = await waitUntil(() => findPaidOrder(42), {
    timeout: 30_000,
    description: "order 42 to be paid",
});
```

It returns the first value that counts as true, and its type has no `null` or `undefined` any more. Times are milliseconds. When time runs out, it throws a `WaitTimeoutError`:

```text
Timed out after 30s waiting for order 42 to be paid (attempts: 148).
```

Waitr needs Node.js 22 or later and no other package. It works with every test runner, in TypeScript and in JavaScript.

## A timeout you can paste into a bug

Wait for a value with `until`, and the error can also say what it saw last:

```ts
import { waitUntil, WaitTimeoutError } from "@o0lp/waitr";

try {
    await waitUntil(() => getOrder(42), {
        timeout: 30_000,
        until: (order) => order.status === "Shipped",
        description: "order 42 to ship",
    });
} catch (error) {
    if (error instanceof WaitTimeoutError) console.log(error.report.toBugReport());
    throw error;
}
```

````markdown
# Timed out waiting for order 42 to ship

## Steps to reproduce

Wait for order 42 to ship, for at most 30 s. Check every 200 ms.

## Expected result

The wait for order 42 to ship succeeds within 30 s.

## Actual result

The wait timed out after 30 s, 148 attempts.

**Last value:**

```text
{ number: 42, status: 'Packed' }
```
````

`record` lists every wait of a test, also the ones that succeeded:

```ts
import { record } from "@o0lp/waitr";

await record(async (waits) => {
    await runTheCheckout();
    console.log(waits.join("\n")); // Waited for order 42 to ship: succeeded after 4.2 s, 21 attempts.
});
```

The last value and the last error are **not masked**. Don't wait for a value that has a secret in it, or keep the report out of your logs then.

## The functions

| Function       | What it does                                                                 |
| -------------- | ---------------------------------------------------------------------------- |
| `waitUntil`    | Waits for something true, or for a value that passes `until`, and returns it |
| `waitWhile`    | Waits until the condition is false                                           |
| `tryWaitUntil` | Returns `true` or `false`, for a condition that may stay unmet               |
| `record`       | Lists the waits inside a function                                            |
| `recordAll`    | Gives every wait to the setup of a test runner                               |

| Option        | Default         | Meaning                                                           |
| ------------- | --------------- | ----------------------------------------------------------------- |
| `timeout`     | required        | The longest wait in milliseconds. `Infinity` has no end.          |
| `interval`    | `200`           | The milliseconds between two attempts                             |
| `until`       | is it true?     | Whether this is the value to wait for. Only for `waitUntil`.      |
| `description` | `the condition` | What the wait is for. It is in the error, so put no secret in it. |
| `ignore`      | nothing         | Whether an error counts as an attempt that did not succeed        |
| `signal`      | none            | An `AbortSignal` that cancels the wait                            |

## Good to know

- **Errors show at once.** Only an error that `ignore` accepts counts as an attempt. Keep it narrow, for example `(error) => error instanceof TypeError` while a server starts, because `fetch` throws that. The last ignored error is the `cause` of the timeout.
- **There is always one attempt,** also with a `timeout` of 0.
- **A call that hangs is ended too.** The condition gets an `AbortSignal` for that: `waitUntil((signal) => fetch(address, { signal }).then((answer) => answer.ok), …)`.
- **In Playwright and Selenium,** prefer their own waits for what is on the page. Use Waitr for the rest, such as an order in a database.

## Working on it

```shell
cd typescript
npm ci
npm run check && npm test
```

[`spec/`](https://github.com/o0lp/waitr/tree/main/spec) has the cases that Waitr must pass in every language. Read it before you change how a wait works.
