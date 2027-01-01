# What every language must do

Waitr exists for more than one language. [`waits.json`](waits.json) is the same for all of them, and the tests of each language run it, so a change that is missing somewhere fails a check.

Each case has the `results` that a condition gives, one for each attempt. The last one repeats. `"throw"` is an exception, and `ignore` says whether it counts as an unsuccessful attempt. A case with `timeout` 0 has time for one attempt. The others have plenty, so no case depends on the speed of a machine.

| `outcome` | Meaning |
|---|---|
| `done` | The wait ends after `attempts` |
| `timeout` | It ends with a timeout error that names the description and the number of attempts |
| `throws` | The exception of the condition comes through |

[`reports.json`](reports.json) has the report of a wait, to the letter: `line` for a log, and `report` for a bug tracker. `{time}`, `{n}` and `{type}` stand for the parts that change. An empty text is a value too, so these cases wait for the value in `until`, or for one that never comes.

## What each language has

| C# | Python | TypeScript | Java |
|---|---|---|---|
| `Wait.UntilAsync`, `Waiter.UntilAsync` | `wait_until`, `wait_until_async` | `waitUntil` | `waiter.until` |
| `Wait.WhileAsync`, `Waiter.WhileAsync` | `wait_while`, `wait_while_async` | `waitWhile` | `waiter.whileTrue` |
| `Wait.TryUntilAsync`, `Waiter.TryUntilAsync` | `try_wait_until`, `try_wait_until_async` | `tryWaitUntil` | `waiter.tryUntil` |
| `UntilValueAsync` | `wait_until` returns the value, with `until=` for the condition | `waitUntil` returns the value, with `until` for the condition | `until(source, test)`, and `untilFound(source)` for a value that isn't null |
| `WaitReport.From(exception)` | `error.report` | `error.report` | `error.report()` |
| `WaitRecorder.Start` | `record()`, which also returns a list | `record(run)`, which gives `run` the list, and `recordAll` for the setup of a test runner | `WaitRecorder.start()`, which can also call a function for each wait, and `recordAll` for the setup of a test framework |
| `Waiter.Description`, `IgnoreException` | `description=`, `ignore=` | `description`, `ignore` | `describedAs`, `ignoring` |
| `Wait.DelayAsync`, `TaskOperations.ForEachAsync` | Not needed: `asyncio.sleep`, `asyncio.gather` | Not needed: `setTimeout` of `node:timers/promises`, `Promise.all` | Not needed: `Thread.sleep`, `CompletableFuture.allOf` |
| `Waitr.Selenium`, `Waitr.Playwright` | Not yet, see the [backlog](../docs/BACKLOG.md) | Not yet, see the backlog | Not yet, see the backlog |

One difference is known: at the end of the time, Python, TypeScript and Java check a condition one last time, and C# doesn't. It is in the [backlog](../docs/BACKLOG.md).

For a zero timeout, the first attempt still runs. The TypeScript tests also
check that reaching the deadline never schedules a negative timer delay.

## Changing something

- **A new option, a changed rule or a bug:** add the case here first, and then change every language in the same pull request. If one has to wait, say so in the table and add a backlog item.
- What a file can't hold, such as cancelling a wait or interrupting a slow call, needs a test in each language.
- Never delete or weaken a case to get a language to pass.
