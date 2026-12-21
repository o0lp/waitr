# Browser waits

## Selenium

```csharp
using OpenQA.Selenium;
using Waitr.Selenium;

using (SeleniumWait.UseImplicitWait(driver, TimeSpan.Zero))
{
    var wait = SeleniumWait.Create(
        driver, TimeSpan.FromSeconds(10), TimeSpan.FromMilliseconds(100));
    wait.IgnoreExceptionTypes(typeof(NoSuchElementException));
    var element = wait.Until(d => d.FindElement(By.Id("save")));
}
```

`Create` returns Selenium's `DefaultWait<IWebDriver>` so callers configure
predicates and ignored exceptions using Selenium's API. It does not change
implicit waits. `UseImplicitWait` changes the driver's implicit timeout and
restores its original value on disposal. A driver's timeout is shared mutable
state; do not overlap scopes on the same driver.

Use native Selenium conditions for alerts, element visibility, staleness, or
application-specific readiness.

## Playwright

```csharp
using Microsoft.Playwright;
using Waitr.Playwright;

await PlaywrightWait.ForAllAsync(
    page.Locator(".spinner"),
    WaitForSelectorState.Hidden,
    TimeSpan.FromSeconds(5));
await PlaywrightWait.ForPageReadyAsync(page, TimeSpan.FromSeconds(10));
```

`ForAllAsync` snapshots matching element handles and waits on each in sequence.
The timeout applies per element; elements added after the snapshot are not
included. Handles are disposed after the wait, including on failure. An empty
snapshot succeeds immediately.

An empty snapshot does not wait for elements to appear, including for `Visible`
or `Attached`. Use native locator waits for that requirement. Invalid selector
states are rejected before the snapshot is taken. Attachment-state deadlines
are evaluated inside the page; browser transport or a blocked page can still
delay completion.

`ForPageReadyAsync` waits for document readiness and detected jQuery and
AngularJS 1.x request activity across every detected injector. Loaded AngularJS
without a bootstrapped injector continues waiting. This is not a network-idle
guarantee and does not cover modern Angular, timers, rendering completion or
arbitrary fetch requests. Both methods propagate errors rather than silently
ignoring timeouts. For a locator, URL, load state, or an action and response,
use Playwright's native APIs directly.

The .NET Standard builds reference `System.Text.Json` 10.0.16 to replace the
deprecated version transitively required by Playwright. See the
[compatibility guide](compatibility.md) for Framework host limitations and the
intentional 1.0 behavioral corrections.
