using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Waitr.PackageTests;

/// <summary>Covers APIs added after the package validation baseline, so it is excluded from the baseline consumer.</summary>
[TestClass]
public sealed class WaiterConsumerTests
{
    [TestMethod]
    public async Task WaiterMethodsBindAndExecuteFromInstalledPackages()
    {
        var waiter = new Waiter(timeout: TimeSpan.FromSeconds(5), interval: TimeSpan.FromMilliseconds(1))
        {
            Description = "the service to start",
            IgnoreException = error => error is InvalidOperationException,
        };
        Assert.IsTrue(await waiter.TryUntilAsync(() => true));
        Assert.IsTrue(await waiter.TryUntilAsync(async _ =>
        {
            await Task.Yield();
            return true;
        }));
        await waiter.UntilAsync(() => true);
        await waiter.UntilAsync(_ => Task.FromResult(true));
        await waiter.WhileAsync(() => false);
        await waiter.WhileAsync(_ => Task.FromResult(false));
        Assert.AreEqual(42, await waiter.UntilValueAsync(_ => Task.FromResult(42), value => value == 42));
    }
}
