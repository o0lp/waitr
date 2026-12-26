# Getting started

## Install

Choose the package for the work you need:

```shell
dotnet add package Waitr
dotnet add package Waitr.Selenium
dotnet add package Waitr.Playwright
```

The packages are independent; install only the ones you use.
`Waitr.Selenium` uses Selenium.Support. `Waitr.Playwright` uses
Microsoft.Playwright, which also requires a browser installation appropriate to
your environment.

## Poll a condition

```csharp
using Waitr;

var available = await Wait.TryUntilAsync(
    () => service.IsReady,
    TimeSpan.FromSeconds(10),
    TimeSpan.FromMilliseconds(100),
    cancellationToken);

if (!available)
{
    // Handle the timeout.
}
```

To await an asynchronous condition and get a readable failure, use a `Waiter`:

```csharp
var waiter = new Waiter(TimeSpan.FromSeconds(10), TimeSpan.FromMilliseconds(100))
{
    Description = "the service to start",
};
await waiter.UntilAsync(token => service.IsReadyAsync(token), cancellationToken);
```

Use `Wait.UntilAsync` to throw on timeout, or `Wait.WhileAsync` to wait for a
condition to become false. For an asynchronous value provider, use
`Wait.UntilValueAsync`. See [Polling and task operations](polling.md) for
timeout and cancellation semantics.

For browser-specific examples, see [Browser waits](browser-waits.md).
