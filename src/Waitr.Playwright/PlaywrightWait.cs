using Microsoft.Playwright;

namespace Waitr.Playwright;

/// <summary>Playwright waits independent of any application-specific page object.</summary>
public static class PlaywrightWait
{
    /// <summary>Waits sequentially for each element in a snapshot to reach the given state.</summary>
    /// <remarks>The timeout applies separately to each element. Elements added after the snapshot are not included. An empty snapshot succeeds immediately.</remarks>
    /// <param name="locator">The locator to snapshot.</param>
    /// <param name="state">The desired selector state.</param>
    /// <param name="timeout">Maximum time per element.</param>
    /// <returns>A task representing the wait.</returns>
    public static async Task ForAllAsync(ILocator locator, WaitForSelectorState state, TimeSpan timeout)
    {
#if NET8_0_OR_GREATER
        ArgumentNullException.ThrowIfNull(locator);
#else
        if (locator is null)
        {
            throw new ArgumentNullException(nameof(locator));
        }
#endif

        var milliseconds = Milliseconds(timeout);
        if (state is not (WaitForSelectorState.Attached or WaitForSelectorState.Detached or WaitForSelectorState.Hidden or WaitForSelectorState.Visible))
        {
            throw new ArgumentOutOfRangeException(nameof(state));
        }

        var elements = await locator.ElementHandlesAsync().ConfigureAwait(false);
        try
        {
            foreach (var element in elements)
            {
                if (state is WaitForSelectorState.Hidden or WaitForSelectorState.Visible)
                {
                    await element.WaitForElementStateAsync(
                        state == WaitForSelectorState.Hidden ? ElementState.Hidden : ElementState.Visible,
                        new ElementHandleWaitForElementStateOptions { Timeout = milliseconds }).ConfigureAwait(false);
                } else
                {
                    var attached = state == WaitForSelectorState.Attached;
                    // Playwright's arbitrary argument serializer supports double, not float.
                    var reached = await element.EvaluateAsync<bool>(
                        "async (element, options) => { const end = performance.now() + options.timeout; while (element.isConnected !== options.attached) { const remaining = end - performance.now(); if (remaining <= 0) return false; await new Promise(resolve => setTimeout(resolve, Math.min(50, remaining))); } return true; }",
                        new { attached, timeout = (double)milliseconds }).ConfigureAwait(false);
                    if (!reached)
                    {
                        throw new TimeoutException($"Timeout {milliseconds}ms exceeded while waiting for element to be {state}.");
                    }
                }
            }
        } finally
        {
            foreach (var element in elements)
            {
                await element.DisposeAsync().ConfigureAwait(false);
            }
        }
    }

    /// <summary>Waits until the document is complete and any detected jQuery and AngularJS requests are idle.</summary>
    /// <remarks>Angular readiness requires every detected AngularJS 1.x injector to be idle. If AngularJS is loaded but not bootstrapped, the wait continues. This does not cover modern Angular or all network activity.</remarks>
    /// <param name="page">The page to inspect.</param>
    /// <param name="timeout">The maximum wait.</param>
    /// <returns>A task representing the wait.</returns>
    public static async Task ForPageReadyAsync(IPage page, TimeSpan timeout)
    {
#if NET8_0_OR_GREATER
        ArgumentNullException.ThrowIfNull(page);
#else
        if (page is null)
        {
            throw new ArgumentNullException(nameof(page));
        }
#endif

        var milliseconds = Milliseconds(timeout);
        await using var result = await page.WaitForFunctionAsync(
            "() => { if (document.readyState !== 'complete' || (window.jQuery && window.jQuery.active !== 0)) return false; if (!window.angular) return true; const injectors = new Set(); for (const element of document.querySelectorAll('*')) { const injector = window.angular.element(element).injector(); if (injector && !injectors.has(injector)) { if (injector.get('$http').pendingRequests.length !== 0) return false; injectors.add(injector); } } return injectors.size !== 0; }",
            null,
            new PageWaitForFunctionOptions { Timeout = milliseconds }).ConfigureAwait(false);
    }

    private static float Milliseconds(TimeSpan timeout)
    {
        if (timeout <= TimeSpan.Zero || timeout.TotalMilliseconds > int.MaxValue)
        {
            throw new ArgumentOutOfRangeException(nameof(timeout));
        }

        return (float)timeout.TotalMilliseconds;
    }
}
