using Microsoft.Playwright;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using OpenQA.Selenium;
using OpenQA.Selenium.Chrome;
using Softly.Extensions;
using Softly.Logging;
using Waitr.Playwright;
using Waitr.Selenium;

namespace Waitr.PackageTests;

[TestClass]
public sealed class RealBrowserTests
{
    private TestLogScope scope = null!;
    private IPlaywright playwright = null!;
    private IBrowser browser = null!;
    private IPage page = null!;

    [TestInitialize]
    public void Initialize() => scope = TestLogs.BeginScope(TextWriter.Null);

    private async Task StartBrowserAsync()
    {
        playwright = await Microsoft.Playwright.Playwright.CreateAsync();
        browser = await playwright.Chromium.LaunchAsync(new() { Headless = true });
        page = await browser.NewPageAsync();
    }

    [TestCleanup]
    public async Task Cleanup()
    {
        try
        {
            scope.Log.ThrowIfFailed();
        } finally
        {
            try
            {
                if (browser is not null)
                {
                    await browser.DisposeAsync();
                }
            } finally
            {
                playwright?.Dispose();
                scope.Dispose();
            }
        }
    }

    [TestMethod]
    public async Task AngularReadinessWaitsForEveryRealBootstrapRoot()
    {
        await StartBrowserAsync();
        await page.RouteAsync("https://waitr.test/**", route => route.FulfillAsync(new() { Body = "<div id='first'></div><div id='second'></div>", ContentType = "text/html" }));
        await page.GotoAsync("https://waitr.test/");
        await page.AddScriptTagAsync(new() { Path = Path.Combine(AppContext.BaseDirectory, "Fixtures", "angular.min.js") });
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await page.RouteAsync("https://waitr.test/pending", async route =>
        {
            started.TrySetResult();
            await release.Task;
            await route.FulfillAsync(new() { Body = "{}", ContentType = "application/json" });
        });
        await page.EvaluateAsync("""
            () => {
                angular.bootstrap(document.querySelector('#first'), []);
                angular.bootstrap(document.querySelector('#second'), []);
                angular.element(document.querySelector('#second')).injector().get('$http').get('/pending');
            }
            """);
        try
        {
            await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
            (await page.EvaluateAsync<int>("() => angular.element(document.querySelector('#second')).injector().get('$http').pendingRequests.length")).IsEqualTo(1);
            _ = await ((Func<Task>)(() => PlaywrightWait.ForPageReadyAsync(page, TimeSpan.FromMilliseconds(150)))).ThrowsAsync<TimeoutException>();
        } finally
        {
            release.TrySetResult();
        }

        await PlaywrightWait.ForPageReadyAsync(page, TimeSpan.FromSeconds(5));
    }

    [TestMethod]
    public async Task AngularLoadedWithoutBootstrapDoesNotReportReady()
    {
        await StartBrowserAsync();
        await page.SetContentAsync("<div>not bootstrapped</div>");
        await page.AddScriptTagAsync(new() { Path = Path.Combine(AppContext.BaseDirectory, "Fixtures", "angular.min.js") });
        _ = await ((Func<Task>)(() => PlaywrightWait.ForPageReadyAsync(page, TimeSpan.FromMilliseconds(150)))).ThrowsAsync<TimeoutException>();
    }

    [TestMethod]
    public async Task PlainDocumentAndJQueryReadinessRunInBrowser()
    {
        await StartBrowserAsync();
        await page.SetContentAsync("<div>ready</div>");
        await PlaywrightWait.ForPageReadyAsync(page, TimeSpan.FromSeconds(5));
        await page.EvaluateAsync("() => { window.jQuery = { active: 1 }; }");
        _ = await ((Func<Task>)(() => PlaywrightWait.ForPageReadyAsync(page, TimeSpan.FromMilliseconds(150)))).ThrowsAsync<TimeoutException>();
        await page.EvaluateAsync("() => { window.jQuery.active = 0; }");
        await PlaywrightWait.ForPageReadyAsync(page, TimeSpan.FromSeconds(5));
    }

    [TestMethod]
    public async Task SnapshotKeepsOriginalHandlesAndExcludesNewMatches()
    {
        await StartBrowserAsync();
        await page.SetContentAsync("<div class='spinner' id='first'>first</div><div class='spinner' id='second'>second</div>");
        var handles = await page.Locator(".spinner").ElementHandlesAsync();
        var snapshot = new Mock<ILocator>();
        snapshot.Setup(value => value.ElementHandlesAsync()).ReturnsAsync(handles);
        var pending = PlaywrightWait.ForAllAsync(snapshot.Object, WaitForSelectorState.Hidden, TimeSpan.FromSeconds(5));
        await page.EvaluateAsync("""
            () => {
                document.querySelector('#first').remove();
                document.querySelector('#second').style.display = 'none';
                document.body.insertAdjacentHTML('beforeend', "<div class='spinner'>new visible match</div>");
            }
            """);
        await pending;
        (await page.Locator(".spinner").Last.IsVisibleAsync()).IsEqualTo(true);
        await PlaywrightWait.ForAllAsync(page.Locator(".missing"), WaitForSelectorState.Visible, TimeSpan.FromSeconds(1));
    }

    [TestMethod]
    public async Task SnapshotStatesAndTimeoutsRunInBrowser()
    {
        await StartBrowserAsync();
        await page.SetContentAsync("<div id='target'>visible</div>");
        var locator = page.Locator("#target");
        await PlaywrightWait.ForAllAsync(locator, WaitForSelectorState.Attached, TimeSpan.FromSeconds(1)).WaitAsync(TimeSpan.FromSeconds(5));
        await PlaywrightWait.ForAllAsync(locator, WaitForSelectorState.Visible, TimeSpan.FromSeconds(1)).WaitAsync(TimeSpan.FromSeconds(5));
        var timedOut = PlaywrightWait.ForAllAsync(locator, WaitForSelectorState.Detached, TimeSpan.FromMilliseconds(100));
        _ = await ((Func<Task>)(() => timedOut.WaitAsync(TimeSpan.FromSeconds(5)))).ThrowsExactlyAsync<TimeoutException>();
        timedOut.IsCompleted.IsEqualTo(true);
        var pending = PlaywrightWait.ForAllAsync(locator, WaitForSelectorState.Detached, TimeSpan.FromSeconds(5));
        await page.EvaluateAsync("() => setTimeout(() => document.querySelector('#target').remove(), 100)");
        await pending.WaitAsync(TimeSpan.FromSeconds(10));
    }

    [TestMethod]
    public void SeleniumPollsRealDomAndRestoresImplicitTimeoutOnFailure()
    {
        var options = new ChromeOptions();
        options.AddArguments("--headless=new", "--no-sandbox", "--disable-dev-shm-usage");
        using var driver = new ChromeDriver(options);
        driver.Navigate().GoToUrl("data:text/html,<div id='target' hidden>ready</div>");
        driver.Manage().Timeouts().ImplicitWait = TimeSpan.FromSeconds(2);
        _ = ((Action)(() =>
        {
            using (SeleniumWait.UseImplicitWait(driver, TimeSpan.Zero))
            {
                ((IJavaScriptExecutor)driver).ExecuteScript("setTimeout(() => document.querySelector('#target').hidden = false, 100)");
                SeleniumWait.Create(driver, TimeSpan.FromSeconds(5), TimeSpan.FromMilliseconds(10))
                    .Until(d => d.FindElement(By.Id("target")).Displayed).IsEqualTo(true);
                SeleniumWait.Create(driver, TimeSpan.Zero, TimeSpan.FromMilliseconds(1)).Until(_ => false);
            }
        })).ThrowsExactly<WebDriverTimeoutException>();
        driver.Manage().Timeouts().ImplicitWait.IsEqualTo(TimeSpan.FromSeconds(2));
    }
}
