using Microsoft.VisualStudio.TestTools.UnitTesting;
using Waitr.Diagnostics;

namespace Waitr.PackageTests;

[TestClass]
public sealed class WaitReportConsumerTests
{
    [TestMethod]
    public async Task ReportsComeFromInstalledPackages()
    {
        var reports = new List<WaitReport>();
        using var recording = WaitRecorder.Start(reports.Add);
        try
        {
            await Wait.UntilAsync(() => false, TimeSpan.FromMilliseconds(5), TimeSpan.FromMilliseconds(1));
            Assert.Fail("The wait must time out.");
        } catch (TimeoutException exception)
        {
            Assert.AreSame(reports[0], WaitReport.From(exception));
            Assert.Contains("# Timed out waiting for the condition", reports[0].ToBugReport());
        }
    }
}
