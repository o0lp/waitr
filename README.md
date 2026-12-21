# Waitr

<img src="https://raw.githubusercontent.com/o0lp/waitr/main/icon.png" alt="A black and white waiter holding a clock on a platter" width="128" height="128">

[![CI](https://github.com/o0lp/waitr/actions/workflows/ci.yml/badge.svg)](https://github.com/o0lp/waitr/actions/workflows/ci.yml)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](https://github.com/o0lp/waitr/blob/main/LICENSE)
[![Sponsor](https://img.shields.io/badge/sponsor-GitHub%20Sponsors-ea4aaa?logo=githubsponsors&logoColor=white)](https://github.com/sponsors/o0lp)
[![Buy Me a Coffee](https://img.shields.io/badge/Buy%20Me%20a%20Coffee-support-FFDD00?logo=buymeacoffee&logoColor=black)](https://buymeacoffee.com/greggismonb)

Reusable waiting helpers for .NET. Each package targets .NET Standard 2.0 and 2.1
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
for actions. See the [1.0 compatibility and release guide](https://github.com/o0lp/waitr/blob/main/docs/compatibility.md)
for the supported boundary and validation requirements.

> **Support Waitr.** Waitr is free and MIT licensed. If it saves your team time,
> consider [sponsoring on GitHub](https://github.com/sponsors/o0lp) or
> [buying me a coffee](https://buymeacoffee.com/greggismonb).

## Documentation

The [Waitr documentation guide](https://github.com/o0lp/waitr/blob/main/docs/index.md) covers installation, polling,
browser waits, migration, API references, and publishing.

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
pool: their first invocation occurs on the caller's context, unlike the old
`TaskEx` methods.

Asynchronous boolean conditions already fit `UntilValueAsync` without a new
overload: `await Wait.UntilValueAsync(token => IsReadyAsync(token), ready => ready,
timeout, interval, cancellationToken)`. Callbacks run sequentially and exceptions
are not automatically retried.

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

## Migration from Upmc.Automation

| Old API | Replacement and semantic difference |
| --- | --- |
| `Helper.Wait(seconds)`, `ApplicationTimeouts.WaitForCustomTaskAsync()` | `Wait.DelayAsync(TimeSpan, token)`; choose an explicit duration instead of the application-specific enum. |
| `TaskEx.WaitFor`, `WaitUntil`, `WaitWhile`, `WaitUntilConditionMet`, `WaitUntilTaskCompletes` | `Wait.TryUntilAsync`, `UntilAsync`, or `WhileAsync`. Timeout and cancellation are explicit; exceptions are propagated and no background worker is left running. |
| `TaskEx.WaitUntil<T>` and `WaitUntil<T, TResult>` | `Wait.UntilValueAsync`, followed by the success callback if needed. Timeout throws rather than returning an ambiguous default; providers must cooperate with cancellation. |
| `TaskEx.AsTaskResultAsync` | Use `Task.FromResult` directly. |
| `ListExtensions.ForEachAsync` | `TaskOperations.ForEachAsync` invokes the action for each item and awaits all actions. The old implementation ignored its action entirely. |
| `FluentWait`, `FluentWaitBuilder`, Selenium `WaitFor`, `WaitForCondition`, `WaitUntil` and `WaitForThisCondition` | `SeleniumWait.Create(...).Until(...)`; configure ignored exception types on the returned Selenium wait. Timeout exceptions are not swallowed and implicit waits are not changed automatically. |
| `ImplicitWaitManager` | `SeleniumWait.UseImplicitWait`; only the implicit timeout is modified and restored. |
| Selenium locator visibility, existence, stale, clickability, alert, and animation helpers | Use `SeleniumWait.Create(...).Until(...)` with an appropriate Selenium predicate; application-specific `WebLocator`, `WebControl`, mobile and input-simulation types are not included. |
| Selenium document, jQuery, and Angular readiness helpers | Supply a suitable JavaScript predicate to Selenium's explicit wait for the application's supported framework. |
| Playwright `WaitForAll` | `PlaywrightWait.ForAllAsync`. The snapshot and per-element timeout are preserved; errors now propagate. |
| Playwright DOM/jQuery/AngularJS complete-page helpers | `PlaywrightWait.ForPageReadyAsync`; this actually polls rather than taking a single evaluation snapshot. |
| Playwright locator, URL, load-state and action/response wrappers | Use Playwright's `ILocator.WaitForAsync`, `IPage.WaitForURLAsync`, `WaitForLoadStateAsync`, and `RunAndWaitForResponseAsync` directly. Pass Playwright options in milliseconds; native errors propagate. |
| Playwright preloader, page-loading indicators and login waits | Use the native locator waits with selectors supplied by the consuming application. No organization-specific selectors or logging are embedded. |
| Keyboard/mouse `Sleep` wrappers | Use `Wait.DelayAsync` and await it; unlike the old wrappers, the caller actually waits. |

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
suite, then `pwsh -File eng/Test-Packages.ps1`. The latter downloads hash-pinned
0.1.0 release baselines and an AngularJS test fixture, packs all six TFMs, checks
package contents and icons, and tests installed packages and real browsers.
It requires network access, Chrome (Selenium Manager resolves its driver),
and Playwright Chromium (installed by the script). On Windows it also runs a
net472-targeted smoke consumer on the installed .NET Framework runtime.
It never publishes packages or creates tags.

Publishing requires a `vX.Y.Z` tag matching the version and separately configured
NuGet trusted publishing, `NUGET_USER`, and the protected `nuget` environment.
