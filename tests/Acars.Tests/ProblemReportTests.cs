using System.IO;
using System.IO.Compression;
using Xunit;
namespace Acars.Tests;

public class ProblemReportTests
{
    [Fact]
    public void Report_holds_the_newest_logs_and_info_and_never_the_settings_file()
    {
        string dir = Path.Combine(Path.GetTempPath(), "wingacars-test-" + Guid.NewGuid().ToString("N"));
        string logs = Path.Combine(dir, "logs");
        Directory.CreateDirectory(logs);
        for (int i = 1; i <= 5; i++)
        {
            string p = Path.Combine(logs, $"session-2026121{i}-000000.log");
            File.WriteAllText(p, "log " + i);
            File.SetLastWriteTimeUtc(p, new DateTime(2026, 12, 10 + i, 0, 0, 0, DateTimeKind.Utc));
        }
        File.WriteAllText(Path.Combine(dir, "settings.json"), "SECRET");
        string journal = Path.Combine(dir, "flight.json");
        File.WriteAllText(journal, "{}");
        string zipPath = Path.Combine(dir, "report.zip");

        // hold the newest log open for writing, as the running app does
        using (var open = new FileStream(Path.Combine(logs, "session-20261215-000000.log"), FileMode.Open, FileAccess.Write, FileShare.Read))
            ProblemReport.Create(zipPath, logs, journal, "hello");

        List<string> names;
        using (var zip = ZipFile.OpenRead(zipPath))   // closed before the folder is deleted
            names = zip.Entries.Select(e => e.FullName).OrderBy(n => n).ToList();
        Assert.Contains("info.txt", names);
        Assert.Contains("flight.json", names);
        Assert.Equal(3, names.Count(n => n.StartsWith("logs/")));
        Assert.Contains("logs/session-20261215-000000.log", names);
        Assert.DoesNotContain(names, n => n.Contains("settings"));
        Directory.Delete(dir, true);
    }
}
