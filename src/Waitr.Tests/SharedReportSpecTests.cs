using System.Text.Json;
using System.Text.RegularExpressions;
using Waitr.Diagnostics;

namespace Waitr.Tests;

/// <summary>Writes the reports in the spec folder, which the Waitr of every language must write in the same way.</summary>
[TestClass]
public sealed class SharedReportSpecTests
{
    [TestMethod]
    public async Task EveryReportIsWrittenAsDescribed()
    {
        using var document = JsonDocument.Parse(await File.ReadAllTextAsync(SharedSpecTests.Find("reports.json")));
        foreach (var item in document.RootElement.EnumerateArray())
        {
            var name = item.GetProperty("name").GetString();
            var report = await RunAsync(item);
            Assert.AreEqual(item.GetProperty("line").GetString(), Neutral(report.ToString()), name);
            if (item.TryGetProperty("report", out var lines))
            {
                Assert.AreEqual(string.Join('\n', lines.EnumerateArray().Select(line => line.GetString())), Neutral(report.ToBugReport()), name);
            }
        }
    }

    private static async Task<WaitReport> RunAsync(JsonElement item)
    {
        var results = item.GetProperty("attempts").EnumerateArray().ToArray();
        var until = item.TryGetProperty("until", out var value) ? value.GetString() : null;
        var timeout = item.GetProperty("timeout");
        var calls = 0;
        var waiter = new Waiter(
            timeout.ValueKind == JsonValueKind.Null ? Timeout.InfiniteTimeSpan : TimeSpan.FromSeconds(timeout.GetDouble()),
            TimeSpan.FromSeconds(item.GetProperty("interval").GetDouble()))
        {
            Description = item.GetProperty("description").GetString(),
        };
        if (item.TryGetProperty("ignore", out _))
        {
            waiter.IgnoreException = static error => error is KeyNotFoundException;
        }

        var reports = new List<WaitReport>();
        using (WaitRecorder.Start(reports.Add))
        {
            try
            {
                _ = await waiter.UntilValueAsync(_ => Task.FromResult(Next()), latest => latest is string text && text == until);
            } catch (Exception error) when (error is TimeoutException or KeyNotFoundException)
            {
                // The report says what happened.
            }
        }

        return reports.Single();

        object? Next()
        {
            var result = results[Math.Min(calls++, results.Length - 1)];
            return result.ValueKind switch
            {
                JsonValueKind.Object => throw new KeyNotFoundException(result.GetProperty("error").GetString()),
                JsonValueKind.Array => result.EnumerateArray().Select(number => number.GetInt32()).ToArray(),
                _ => result.GetString(),
            };
        }
    }

    private static string Neutral(string text) =>
        Regex.Replace(Regex.Replace(text, "after [0-9.]+ m?s", "after {time}"), "[0-9]+ attempts", "{n} attempts")
            .Replace("KeyNotFoundException:", "{type}:", StringComparison.Ordinal);
}
