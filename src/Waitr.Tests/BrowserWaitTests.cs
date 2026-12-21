using Microsoft.Playwright;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using OpenQA.Selenium;
using Softly.Extensions;
using Softly.Logging;
using Waitr.Playwright;
using Waitr.Selenium;

namespace Waitr.Tests;

[TestClass]
public sealed class BrowserWaitTests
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

#if WAITR_NETSTANDARD
    [TestMethod]
    public void StandardAssetsAreLoaded()
    {
#if WAITR_NETSTANDARD21
        const string expected = ".NETStandard,Version=v2.1";
#else
        const string expected = ".NETStandard,Version=v2.0";
#endif
        typeof(Wait).Assembly.GetCustomAttributes(typeof(System.Runtime.Versioning.TargetFrameworkAttribute), false)
            .Cast<System.Runtime.Versioning.TargetFrameworkAttribute>().Single().FrameworkName.IsEqualTo(expected);
        typeof(SeleniumWait).Assembly.GetCustomAttributes(typeof(System.Runtime.Versioning.TargetFrameworkAttribute), false)
            .Cast<System.Runtime.Versioning.TargetFrameworkAttribute>().Single().FrameworkName.IsEqualTo(expected);
        typeof(PlaywrightWait).Assembly.GetCustomAttributes(typeof(System.Runtime.Versioning.TargetFrameworkAttribute), false)
            .Cast<System.Runtime.Versioning.TargetFrameworkAttribute>().Single().FrameworkName.IsEqualTo(expected);
    }
#endif

    [TestMethod]
    public void SeleniumWaitCreatesConfiguredWaitAndRestoresTimeout()
    {
        var timeouts = new Mock<ITimeouts>();
        timeouts.SetupAllProperties();
        timeouts.Object.ImplicitWait = TimeSpan.FromSeconds(4);
        var options = new Mock<IOptions>();
        options.Setup(value => value.Timeouts()).Returns(timeouts.Object);
        var driver = new Mock<IWebDriver>();
        driver.Setup(value => value.Manage()).Returns(options.Object);

        var wait = SeleniumWait.Create(driver.Object, TimeSpan.FromSeconds(2), TimeSpan.FromMilliseconds(50));
        wait.Timeout.IsEqualTo(TimeSpan.FromSeconds(2));
        wait.PollingInterval.IsEqualTo(TimeSpan.FromMilliseconds(50));
        wait.Until(_ => true).IsEqualTo(true);
        var changing = SeleniumWait.UseImplicitWait(driver.Object, TimeSpan.Zero);
        timeouts.Object.ImplicitWait.IsEqualTo(TimeSpan.Zero);
        changing.Dispose();
        changing.Dispose();
        timeouts.Object.ImplicitWait.IsEqualTo(TimeSpan.FromSeconds(4));
    }

    [TestMethod]
    public void SeleniumRejectsInvalidArguments()
    {
        var driver = new Mock<IWebDriver>().Object;
        _ = ((Action)(() => SeleniumWait.Create(null!, TimeSpan.Zero, TimeSpan.FromSeconds(1)))).ThrowsExactly<ArgumentNullException>();
        _ = ((Action)(() => SeleniumWait.Create(driver, TimeSpan.FromSeconds(-1), TimeSpan.FromSeconds(1)))).ThrowsExactly<ArgumentOutOfRangeException>();
        _ = ((Action)(() => SeleniumWait.Create(driver, TimeSpan.Zero, TimeSpan.Zero))).ThrowsExactly<ArgumentOutOfRangeException>();
        _ = ((Action)(() => SeleniumWait.UseImplicitWait(null!, TimeSpan.Zero))).ThrowsExactly<ArgumentNullException>();
        _ = ((Action)(() => SeleniumWait.UseImplicitWait(driver, TimeSpan.FromSeconds(-1)))).ThrowsExactly<ArgumentOutOfRangeException>();
    }

    [TestMethod]
    public async Task PlaywrightWaitsForSnapshotAndPropagatesErrors()
    {
        var locator = new Mock<ILocator>();
        var element = new Mock<IElementHandle>();
        locator.Setup(value => value.ElementHandlesAsync()).ReturnsAsync(new[] { element.Object, element.Object });
        var calls = 0;
        element.Setup(value => value.WaitForElementStateAsync(It.IsAny<ElementState>(), It.IsAny<ElementHandleWaitForElementStateOptions>()))
            .Callback<ElementState, ElementHandleWaitForElementStateOptions>((state, options) =>
            {
                state.IsEqualTo(ElementState.Hidden);
                options.Timeout.IsEqualTo(1000f);
                calls++;
            })
            .Returns(Task.CompletedTask);
        element.Setup(value => value.DisposeAsync()).Returns(ValueTask.CompletedTask);
        await PlaywrightWait.ForAllAsync(locator.Object, WaitForSelectorState.Hidden, TimeSpan.FromSeconds(1));
        calls.IsEqualTo(2);
        element.Setup(value => value.WaitForElementStateAsync(It.IsAny<ElementState>(), It.IsAny<ElementHandleWaitForElementStateOptions>())).ThrowsAsync(new TimeoutException());
        _ = await ((Func<Task>)(() => PlaywrightWait.ForAllAsync(locator.Object, WaitForSelectorState.Hidden, TimeSpan.FromSeconds(1)))).ThrowsExactlyAsync<TimeoutException>();
    }

    [TestMethod]
    public async Task PlaywrightWaitsForOriginalElementsAfterRemoval()
    {
        var locator = new Mock<ILocator>();
        var first = new Mock<IElementHandle>();
        var second = new Mock<IElementHandle>();
        var secondHidden = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var secondWaitStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var matches = new List<IElementHandle> { first.Object, second.Object };
        locator.Setup(value => value.ElementHandlesAsync()).ReturnsAsync(() => matches.ToArray());
        first.Setup(value => value.WaitForElementStateAsync(ElementState.Hidden, It.IsAny<ElementHandleWaitForElementStateOptions>()))
            .Callback(() => matches.RemoveAt(0)).Returns(Task.CompletedTask);
        second.Setup(value => value.WaitForElementStateAsync(ElementState.Hidden, It.IsAny<ElementHandleWaitForElementStateOptions>()))
            .Callback(() => secondWaitStarted.SetResult()).Returns(secondHidden.Task);
        first.Setup(value => value.DisposeAsync()).Returns(ValueTask.CompletedTask);
        second.Setup(value => value.DisposeAsync()).Returns(ValueTask.CompletedTask);

        var wait = PlaywrightWait.ForAllAsync(locator.Object, WaitForSelectorState.Hidden, TimeSpan.FromSeconds(1));
        await secondWaitStarted.Task.WaitAsync(TimeSpan.FromSeconds(2));
        wait.IsCompleted.IsEqualTo(false);
        secondHidden.SetResult();
        await wait;
        first.Verify(value => value.DisposeAsync(), Times.Once);
        second.Verify(value => value.DisposeAsync(), Times.Once);
    }

    [TestMethod]
    public async Task PlaywrightWaitsForOriginalElementAfterEarlierMatchIsRemoved()
    {
        var first = new Mock<IElementHandle>();
        var second = new Mock<IElementHandle>();
        var matches = new List<IElementHandle> { first.Object, second.Object };
        var locator = new Mock<ILocator>();
        locator.Setup(value => value.ElementHandlesAsync()).ReturnsAsync(() => matches.ToArray());
        first.Setup(value => value.WaitForElementStateAsync(ElementState.Hidden, It.IsAny<ElementHandleWaitForElementStateOptions>()))
            .Callback(() => matches.RemoveAt(0))
            .Returns(Task.CompletedTask);
        second.Setup(value => value.WaitForElementStateAsync(ElementState.Hidden, It.IsAny<ElementHandleWaitForElementStateOptions>()))
            .ThrowsAsync(new TimeoutException());

        _ = await ((Func<Task>)(() => PlaywrightWait.ForAllAsync(locator.Object, WaitForSelectorState.Hidden, TimeSpan.FromSeconds(1)))).ThrowsExactlyAsync<TimeoutException>();
        second.Verify(value => value.WaitForElementStateAsync(ElementState.Hidden, It.IsAny<ElementHandleWaitForElementStateOptions>()), Times.Once);
        first.Verify(value => value.DisposeAsync(), Times.Once);
        second.Verify(value => value.DisposeAsync(), Times.Once);
    }

    [TestMethod]
    public async Task PlaywrightWaitsForSnapshotAttachmentStates()
    {
        var element = new Mock<IElementHandle>();
        var locator = new Mock<ILocator>();
        locator.Setup(value => value.ElementHandlesAsync()).ReturnsAsync(new[] { element.Object });
        element.Setup(value => value.EvaluateAsync<bool>(It.IsAny<string>(), It.IsAny<object>())).ReturnsAsync(true);

        await PlaywrightWait.ForAllAsync(locator.Object, WaitForSelectorState.Attached, TimeSpan.FromSeconds(1));
        await PlaywrightWait.ForAllAsync(locator.Object, WaitForSelectorState.Detached, TimeSpan.FromSeconds(1));
        element.Verify(value => value.EvaluateAsync<bool>(It.IsAny<string>(), It.IsAny<object>()), Times.Exactly(2));

        element.Setup(value => value.EvaluateAsync<bool>(It.IsAny<string>(), It.IsAny<object>())).ReturnsAsync(false);
        _ = await ((Func<Task>)(() => PlaywrightWait.ForAllAsync(locator.Object, WaitForSelectorState.Detached, TimeSpan.FromSeconds(1)))).ThrowsExactlyAsync<TimeoutException>();
        _ = await ((Func<Task>)(() => PlaywrightWait.ForAllAsync(locator.Object, (WaitForSelectorState)99, TimeSpan.FromSeconds(1)))).ThrowsExactlyAsync<ArgumentOutOfRangeException>();
    }

    [TestMethod]
    public async Task PlaywrightWaitsForSnapshotVisibility()
    {
        var element = new Mock<IElementHandle>();
        var locator = new Mock<ILocator>();
        locator.Setup(value => value.ElementHandlesAsync()).ReturnsAsync(new[] { element.Object });
        element.Setup(value => value.WaitForElementStateAsync(ElementState.Visible, It.IsAny<ElementHandleWaitForElementStateOptions>()))
            .Returns(Task.CompletedTask);

        await PlaywrightWait.ForAllAsync(locator.Object, WaitForSelectorState.Visible, TimeSpan.FromSeconds(1));
        element.Verify(value => value.WaitForElementStateAsync(ElementState.Visible, It.IsAny<ElementHandleWaitForElementStateOptions>()), Times.Once);
    }

    [TestMethod]
    public async Task PlaywrightReadinessWaitUsesRequestedTimeout()
    {
        var page = new Mock<IPage>();
        var handle = new Mock<IJSHandle>();
        PageWaitForFunctionOptions? actual = null;
        string? expression = null;
        page.Setup(value => value.WaitForFunctionAsync(It.IsAny<string>(), It.IsAny<object>(), It.IsAny<PageWaitForFunctionOptions>()))
            .Callback<string, object, PageWaitForFunctionOptions>((script, _, options) =>
            {
                expression = script;
                actual = options;
            })
            .ReturnsAsync(handle.Object);
        await PlaywrightWait.ForPageReadyAsync(page.Object, TimeSpan.FromSeconds(2));
        actual!.Timeout.IsEqualTo(2000f);
        expression!.Contains("document.querySelectorAll('*')", StringComparison.Ordinal).IsEqualTo(true);
        expression.Contains("window.angular.element(element).injector()", StringComparison.Ordinal).IsEqualTo(true);
    }

    [TestMethod]
    public async Task PlaywrightRejectsInvalidArguments()
    {
        var locator = new Mock<ILocator>().Object;
        _ = await ((Func<Task>)(() => PlaywrightWait.ForAllAsync(null!, WaitForSelectorState.Hidden, TimeSpan.FromSeconds(1)))).ThrowsExactlyAsync<ArgumentNullException>();
        _ = await ((Func<Task>)(() => PlaywrightWait.ForPageReadyAsync(null!, TimeSpan.FromSeconds(1)))).ThrowsExactlyAsync<ArgumentNullException>();
        _ = await ((Func<Task>)(() => PlaywrightWait.ForAllAsync(locator, WaitForSelectorState.Hidden, TimeSpan.Zero))).ThrowsExactlyAsync<ArgumentOutOfRangeException>();
        _ = await ((Func<Task>)(() => PlaywrightWait.ForAllAsync(locator, WaitForSelectorState.Hidden, TimeSpan.FromDays(30)))).ThrowsExactlyAsync<ArgumentOutOfRangeException>();
    }

    [TestMethod]
    public async Task PlaywrightEmptySnapshotSucceedsButStillValidatesState()
    {
        var locator = new Mock<ILocator>();
        locator.Setup(value => value.ElementHandlesAsync()).ReturnsAsync(Array.Empty<IElementHandle>());
        await PlaywrightWait.ForAllAsync(locator.Object, WaitForSelectorState.Visible, TimeSpan.FromSeconds(1));
        _ = await ((Func<Task>)(() => PlaywrightWait.ForAllAsync(
            locator.Object, (WaitForSelectorState)99, TimeSpan.FromSeconds(1)))).ThrowsExactlyAsync<ArgumentOutOfRangeException>();
    }
}
