# Waitr

<img src="https://raw.githubusercontent.com/o0lp/waitr/main/icon.png" alt="A black and white waiter holding a clock on a platter" width="128" height="128">

[![CI](https://github.com/o0lp/waitr/actions/workflows/ci.yml/badge.svg)](https://github.com/o0lp/waitr/actions/workflows/ci.yml)
[![NuGet](https://img.shields.io/nuget/v/Waitr.svg?label=nuget)](https://www.nuget.org/packages/Waitr)
[![Downloads](https://img.shields.io/nuget/dt/Waitr.svg)](https://www.nuget.org/packages/Waitr)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](https://github.com/o0lp/waitr/blob/main/LICENSE)
[![Sponsor](https://img.shields.io/badge/sponsor-GitHub%20Sponsors-ea4aaa?logo=githubsponsors&logoColor=white)](https://github.com/sponsors/o0lp)
[![Buy Me a Coffee](https://img.shields.io/badge/Buy%20Me%20a%20Coffee-support-FFDD00?logo=buymeacoffee&logoColor=black)](https://buymeacoffee.com/greggismonb)

**Wait for a condition in .NET tests without `Thread.Sleep`.** Waitr polls until
something is true, stops when you cancel it, and tells you what it was waiting
for when it times out.

Also for [Python](https://github.com/o0lp/waitr/tree/main/python) (`pip install waitr`) and
[TypeScript](https://github.com/o0lp/waitr/tree/main/typescript) (`npm install --save-dev @o0lp/waitr`),
with the same rules and the same messages. This page is about .NET.

```csharp
using Waitr;

// Waiter requires Waitr 1.1 or later.
var waiter = new Waiter(TimeSpan.FromSeconds(30), TimeSpan.FromMilliseconds(200))
{
    Description = "order 42 to ship",
    IgnoreException = error => error is HttpRequestException,
};
await waiter.UntilAsync(token => orders.IsShippedAsync(42, token), cancellationToken);
// On timeout: TimeoutException: Timed out after 00:00:30 waiting for order 42 to ship (attempts: 148).
```

## Timeouts you can paste into a bug report

"The condition did not succeed" is not a bug report. Waitr also keeps what it waited for, how
long, how often it checked, and **the last value it saw**, and writes that as a report for Jira,
Azure Boards or a GitHub issue. There is nothing to edit:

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
Order { Status = Packed, Number = 42 }
```
````

`WaitReport.From(exception)?.ToBugReport()` gives you this for any timeout (since 1.2). See
[Bug reports](https://github.com/o0lp/waitr/blob/main/docs/bug-reports.md), or let
[Softly.Automation](https://automation-framework.o0lp.com) add it to each failed test without code.

## Install

```shell
dotnet add package Waitr             # polling, no dependencies
dotnet add package Waitr.Selenium    # Selenium WebDriver waits
dotnet add package Waitr.Playwright  # Playwright waits
```

The packages are independent, and work with MSTest, NUnit, xUnit or no test
framework at all. Each package targets .NET Standard 2.0 and 2.1
and .NET 8, 9, 10 and 11. Browser dependencies are isolated:

- **Waitr**: asynchronous delays and condition/value polling; no browser dependency.
- **Waitr.Selenium**: Selenium explicit waits and temporary implicit-wait scopes.
- **Waitr.Playwright**: Playwright locator snapshot and page-readiness waits.

Waitr focuses on explicit, cancellation-aware condition/value polling with a
small cross-target API. It is not a retry-policy engine: use
[Polly](https://www.pollydocs.org/strategies/retry.html) for retry/backoff,
[Selenium's native waits](https://www.selenium.dev/documentation/webdriver/waits/)
for driver conditions, and
[Playwright's auto-waiting](https://playwright.dev/dotnet/docs/actionability)
for actions. See the [compatibility guide](https://github.com/o0lp/waitr/blob/main/docs/compatibility.md)
for the supported boundary and validation requirements.

> **Support Waitr.** Waitr is free and MIT licensed. If it saves your team time,
> consider [sponsoring on GitHub](https://github.com/sponsors/o0lp) or
> [buying me a coffee](https://buymeacoffee.com/greggismonb).

## Documentation

The [Waitr documentation guide](https://github.com/o0lp/waitr/blob/main/docs/index.md) covers installation, polling,
browser waits, bug reports, API references, and publishing. The guides are also at
[waitr.o0lp.com](https://waitr.o0lp.com).

## Usage

```csharp
using Waitr;

await Wait.DelayAsync(TimeSpan.FromMilliseconds(100), cancellationToken);
bool ready = await Wait.TryUntilAsync(() => service.IsReady,
    TimeSpan.FromSeconds(10), TimeSpan.FromMilliseconds(100), cancellationToken);
await Wait.UntilAsync(() => service.IsReady,
    TimeSpan.FromSeconds(10), TimeSpan.FromMilliseconds(100), cancellationToken);
await Wait.WhileAsync(() => service.IsBusy,
    TimeSpan.FromSeconds(10), TimeSpan.FromMilliseconds(100), cancellationToken);
var result = await Wait.UntilValueAsync(
    token => service.GetStatusAsync(token), status => status.IsReady,
    TimeSpan.FromSeconds(10), TimeSpan.FromMilliseconds(100), cancellationToken);
var processed = await TaskOperations.ForEachAsync(items, item => ProcessAsync(item));
```

`TryUntilAsync` returns false on timeout. `UntilAsync`, `WhileAsync`, and
`UntilValueAsync` throw `TimeoutException`. Cancellation and predicate/provider
exceptions propagate. A synchronous predicate cannot be interrupted while it
executes. An asynchronous provider must honor its supplied cancellation token
for timeout or cancellation to interrupt an in-flight call. A zero timeout
evaluates a synchronous condition once; the asynchronous value wait can time out
before its first evaluation. Intervals must be positive and the maximum finite
timeout and interval are 2,147,483,647 milliseconds. Poll intervals must be at
least one millisecond. Callbacks are not automatically dispatched to the thread
pool: their first invocation occurs on the caller's context.

Callbacks run sequentially, and exceptions are not retried unless you opt in.

### Waiter

`Waiter` (since 1.1) is a reusable wait with the same polling methods. It adds
asynchronous conditions, a `Description` for the timeout message, and an
`IgnoreException` filter for errors that are expected while something starts.
The ignored exception from the last completed attempt becomes the
`TimeoutException`'s inner exception. Caller cancellation is never ignored. See
[Polling](https://github.com/o0lp/waitr/blob/main/docs/polling.md#waiter).

### Selenium

```csharp
using OpenQA.Selenium;
using Waitr.Selenium;

using (SeleniumWait.UseImplicitWait(driver, TimeSpan.Zero))
{
    var wait = SeleniumWait.Create(driver, TimeSpan.FromSeconds(10), TimeSpan.FromMilliseconds(100));
    wait.IgnoreExceptionTypes(typeof(NoSuchElementException));
    var element = wait.Until(d => d.FindElement(By.Id("save")));
}
```

The scope restores the previous implicit wait on disposal. The driver's timeout
is shared mutable state: do not overlap scopes on the same driver.

### Playwright

```csharp
using Microsoft.Playwright;
using Waitr.Playwright;

await PlaywrightWait.ForAllAsync(page.Locator(".spinner"),
    WaitForSelectorState.Hidden, TimeSpan.FromSeconds(5));
await PlaywrightWait.ForPageReadyAsync(page, TimeSpan.FromSeconds(10));
```

`ForAllAsync` snapshots the matching elements and applies the timeout
to each element separately. `ForPageReadyAsync` polls document readiness and
checks jQuery and AngularJS 1.x only when present; it is not a modern Angular
network-idle guarantee. Every detected AngularJS injector must be idle; a loaded
but unbootstrapped AngularJS application continues waiting. Both propagate errors
and Playwright timeouts. Empty snapshots succeed without waiting for future
matches; use native locator waits when an element must appear.
For .NET Standard targets, the Playwright package explicitly references
`System.Text.Json` 10.0.16 to avoid its dependency's deprecated 6.0.10 version.

Neither browser package changes the global implicit timeout as a side effect of
an explicit wait. Native browser APIs remain available for browser-specific
conditions and response matching.

## Build and test

Run `dotnet format Waitr.slnx`, `dotnet format Waitr.slnx --verify-no-changes`,
`dotnet build Waitr.slnx -c Release`, and `dotnet test Waitr.slnx -c Release`.
Tests use MSTest as the runner and a separate Softly scope per test. The coverage
gate is 91% total line coverage; the reported actual line coverage must exceed
91%. Run the following to exercise both .NET Standard assets on .NET 8:

```shell
dotnet test src/Waitr.Tests -c Release -f net8.0 -p:WaitrForceNetStandard=true -p:CollectCoverage=false
dotnet test src/Waitr.Tests -c Release -f net8.0 -p:WaitrForceNetStandard=true -p:WaitrStandardTarget=netstandard2.1 -p:CollectCoverage=false
```

Before release, run `pwsh -File eng/Test-Coverage.ps1` after the normal test
suite, then `pwsh -File eng/Test-Packages.ps1`. The latter downloads a
hash-pinned AngularJS test fixture, compares each package with the last version
published on NuGet.org, packs all six TFMs, checks
package contents and icons, and tests installed packages and real browsers.
It requires network access, Chrome (Selenium Manager resolves its driver),
and Playwright Chromium (installed by the script). On Windows it also runs a
net472-targeted smoke consumer on the installed .NET Framework runtime.
It never publishes packages or creates tags.

See [CONTRIBUTING.md](https://github.com/o0lp/waitr/blob/main/CONTRIBUTING.md) to
propose a change and [SECURITY.md](https://github.com/o0lp/waitr/blob/main/SECURITY.md)
to report a vulnerability.

Publishing requires a `vX.Y.Z` tag matching the version and separately configured
NuGet trusted publishing, `NUGET_USER`, and the protected `nuget` environment.
