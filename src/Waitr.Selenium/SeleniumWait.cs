using OpenQA.Selenium;
using OpenQA.Selenium.Support.UI;

namespace Waitr.Selenium;

/// <summary>Creates Selenium waits without an automation-framework base class.</summary>
public static class SeleniumWait
{
    /// <summary>Creates a configurable Selenium explicit wait.</summary>
    /// <param name="driver">The driver to poll.</param>
    /// <param name="timeout">Maximum time to wait.</param>
    /// <param name="interval">Delay between polls.</param>
    /// <returns>A Selenium wait on the driver.</returns>
    public static DefaultWait<IWebDriver> Create(IWebDriver driver, TimeSpan timeout, TimeSpan interval)
    {
#if NET8_0_OR_GREATER
        ArgumentNullException.ThrowIfNull(driver);
        ArgumentOutOfRangeException.ThrowIfLessThan(timeout, TimeSpan.Zero);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(interval, TimeSpan.Zero);
#else
        if (driver is null)
        {
            throw new ArgumentNullException(nameof(driver));
        }

        if (timeout < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(timeout));
        }

        if (interval <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(interval));
        }
#endif

        return new DefaultWait<IWebDriver>(driver) { Timeout = timeout, PollingInterval = interval };
    }

    /// <summary>Temporarily changes the driver's implicit wait.</summary>
    /// <remarks>The driver timeout is shared mutable state; do not overlap scopes on the same driver.</remarks>
    /// <param name="driver">The driver whose timeout is changed.</param>
    /// <param name="timeout">The temporary implicit wait.</param>
    /// <returns>A scope that restores the prior implicit wait on disposal.</returns>
    public static IDisposable UseImplicitWait(IWebDriver driver, TimeSpan timeout)
    {
#if NET8_0_OR_GREATER
        ArgumentNullException.ThrowIfNull(driver);
        ArgumentOutOfRangeException.ThrowIfLessThan(timeout, TimeSpan.Zero);
#else
        if (driver is null)
        {
            throw new ArgumentNullException(nameof(driver));
        }

        if (timeout < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(timeout));
        }
#endif

        return new ImplicitWaitScope(driver.Manage().Timeouts(), timeout);
    }

    private sealed class ImplicitWaitScope : IDisposable
    {
        private readonly ITimeouts timeouts;
        private readonly TimeSpan original;
        private bool disposed;

        public ImplicitWaitScope(ITimeouts timeouts, TimeSpan value)
        {
            this.timeouts = timeouts;
            original = timeouts.ImplicitWait;
            timeouts.ImplicitWait = value;
        }

        public void Dispose()
        {
            if (!disposed)
            {
                timeouts.ImplicitWait = original;
                disposed = true;
            }
        }
    }
}
