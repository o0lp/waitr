using System.Runtime.Versioning;
using Microsoft.Playwright;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using OpenQA.Selenium;
using Softly.Extensions;
using Softly.Logging;
using Waitr.Playwright;
using Waitr.Selenium;

[assembly: Parallelize(Scope = ExecutionScope.MethodLevel)]

namespace Waitr.PackageTests;

[TestClass]
public sealed class PackageConsumerTests
{
    private TestLogScope scope = null!;

    [TestInitialize]
    public void Initialize() => scope = TestLogs.BeginScope(TextWriter.Null);

    [TestCleanup]
    public void Cleanup()
    {
        try
        {
            scope.Log.ThrowIfFailed();
        } finally
        {
            scope.Dispose();
        }
    }

    [TestMethod]
    public async Task PublishedEntryPointsBindAndExecuteFromInstalledPackages()
    {
        await Wait.DelayAsync(duration: TimeSpan.Zero, cancellationToken: default);
        (await Wait.TryUntilAsync(condition: () => true, timeout: TimeSpan.Zero,
            interval: TimeSpan.FromMilliseconds(1), cancellationToken: default)).IsEqualTo(true);
        await Wait.UntilAsync(condition: () => true, timeout: TimeSpan.Zero,
            interval: TimeSpan.FromMilliseconds(1), cancellationToken: default);
        await Wait.WhileAsync(condition: () => false, timeout: TimeSpan.Zero,
            interval: TimeSpan.FromMilliseconds(1), cancellationToken: default);
        (await Wait.UntilValueAsync(getValue: _ => Task.FromResult(42), condition: value => value == 42,
            timeout: TimeSpan.FromSeconds(5), interval: TimeSpan.FromMilliseconds(1), cancellationToken: default)).IsEqualTo(42);
        (await TaskOperations.ForEachAsync(items: new[] { 1, 2 }, action: _ => Task.CompletedTask)).Count.IsEqualTo(2);

        var timeouts = new Mock<ITimeouts>();
        timeouts.SetupAllProperties();
        timeouts.Object.ImplicitWait = TimeSpan.FromSeconds(3);
        var options = new Mock<IOptions>();
        options.Setup(value => value.Timeouts()).Returns(timeouts.Object);
        var driver = new Mock<IWebDriver>();
        driver.Setup(value => value.Manage()).Returns(options.Object);
        using (SeleniumWait.UseImplicitWait(driver: driver.Object, timeout: TimeSpan.Zero))
        {
            timeouts.Object.ImplicitWait.IsEqualTo(TimeSpan.Zero);
            SeleniumWait.Create(driver: driver.Object, timeout: TimeSpan.Zero,
                interval: TimeSpan.FromMilliseconds(1)).Until(_ => true).IsEqualTo(true);
        }

        timeouts.Object.ImplicitWait.IsEqualTo(TimeSpan.FromSeconds(3));
        var locator = new Mock<ILocator>();
        locator.Setup(value => value.ElementHandlesAsync()).ReturnsAsync(Array.Empty<IElementHandle>());
        await PlaywrightWait.ForAllAsync(locator: locator.Object, state: WaitForSelectorState.Hidden, timeout: TimeSpan.FromSeconds(1));
        var page = new Mock<IPage>();
        page.Setup(value => value.WaitForFunctionAsync(It.IsAny<string>(), It.IsAny<object>(), It.IsAny<PageWaitForFunctionOptions>()))
            .ReturnsAsync(new Mock<IJSHandle>().Object);
        await PlaywrightWait.ForPageReadyAsync(page: page.Object, timeout: TimeSpan.FromSeconds(1));
    }

    [TestMethod]
    public void RequestedPackageAssetsAreActuallyLoaded()
    {
#if NETFRAMEWORK
        const string expected = ".NETStandard,Version=v2.0";
#else
        var expected = Environment.GetEnvironmentVariable("WAITR_EXPECTED_FRAMEWORK")
            ?? typeof(PackageConsumerTests).Assembly.GetCustomAttributes(typeof(TargetFrameworkAttribute), false)
                .Cast<TargetFrameworkAttribute>().Single().FrameworkName;
#endif
        var expectedVersion = Environment.GetEnvironmentVariable("WAITR_EXPECTED_VERSION")
            ?? typeof(PackageConsumerTests).Assembly.GetName().Version!.ToString();
        foreach (var type in new[] { typeof(Wait), typeof(SeleniumWait), typeof(PlaywrightWait) })
        {
            type.Assembly.GetCustomAttributes(typeof(TargetFrameworkAttribute), false)
                .Cast<TargetFrameworkAttribute>().Single().FrameworkName.IsEqualTo(expected);
            type.Assembly.GetName().Version!.ToString().IsEqualTo(expectedVersion);
        }
    }
}
