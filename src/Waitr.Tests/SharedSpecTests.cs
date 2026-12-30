using System.Text.Json;

namespace Waitr.Tests;

/// <summary>Runs the cases in the spec folder, which the Waitr of every language must pass.</summary>
[TestClass]
public sealed class SharedSpecTests
{
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task EveryCaseHasItsOutcome(bool asynchronous)
    {
        using var document = JsonDocument.Parse(await File.ReadAllTextAsync(FindCases()));
        foreach (var item in document.RootElement.EnumerateArray())
        {
            // An asynchronous wait without time can end before its first attempt, as documented.
            var hasTime = !item.TryGetProperty("timeout", out _);
            if (!asynchronous || hasTime)
            {
                await RunAsync(item, hasTime ? TimeSpan.FromSeconds(30) : TimeSpan.Zero, asynchronous);
            }
        }
    }

    private static async Task RunAsync(JsonElement item, TimeSpan timeout, bool asynchronous)
    {
        var name = item.GetProperty("name").GetString();
        var results = item.GetProperty("results").EnumerateArray().ToArray();
        var attempts = 0;
        bool Condition()
        {
            var result = results[Math.Min(attempts++, results.Length - 1)];
            return result.ValueKind == JsonValueKind.String ? throw new KeyNotFoundException("not there") : result.GetBoolean();
        }

        var waiter = new Waiter(timeout, TimeSpan.FromMilliseconds(1)) { Description = "the order" };
        if (item.TryGetProperty("ignore", out _))
        {
            waiter.IgnoreException = static error => error is KeyNotFoundException;
        }

        Exception? thrown = null;
        try
        {
            var wait = (item.GetProperty("wait").GetString(), asynchronous) switch
            {
                ("until", false) => waiter.UntilAsync(Condition),
                ("until", true) => waiter.UntilAsync(_ => Task.Run(Condition)),
                ("while", false) => waiter.WhileAsync(Condition),
                _ => waiter.WhileAsync(_ => Task.Run(Condition)),
            };
            await wait;
        }
        catch (Exception error)
        {
            thrown = error;
        }

        var expected = item.GetProperty("attempts").GetInt32();
        Assert.AreEqual(expected, attempts, name);
        switch (item.GetProperty("outcome").GetString())
        {
            case "done":
                Assert.IsNull(thrown, name);
                break;
            case "throws":
                Assert.IsInstanceOfType<KeyNotFoundException>(thrown, name);
                break;
            default:
                Assert.IsInstanceOfType<TimeoutException>(thrown, name);
                Assert.Contains($"waiting for the order (attempts: {expected})", thrown.Message, name);
                Assert.AreEqual(item.TryGetProperty("keepsException", out _), thrown.InnerException is KeyNotFoundException, name);
                break;
        }
    }

    private static string FindCases()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            var path = Path.Combine(folder.FullName, "spec", "waits.json");
            if (File.Exists(path))
            {
                return path;
            }
        }

        throw new FileNotFoundException($"spec/waits.json was not found above {AppContext.BaseDirectory}.");
    }
}
