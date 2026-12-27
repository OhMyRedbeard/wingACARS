using System.IO;
using System.IO.Compression;
using System.Text;
namespace Acars;

// Bundles what staff need to diagnose a problem into one zip: the newest logs, the saved flight state, and basic info.
// It never includes the settings file, so the saved API key is not in it.
public static class ProblemReport
{
    public const int LogsToInclude = 3;

    public static void Create(string zipPath, string logFolder, string? flightJournal, string info)
    {
        if (File.Exists(zipPath)) File.Delete(zipPath);
        using var zip = ZipFile.Open(zipPath, ZipArchiveMode.Create);

        var info1 = zip.CreateEntry("info.txt");
        using (var w = new StreamWriter(info1.Open(), new UTF8Encoding(false))) w.Write(info);

        if (Directory.Exists(logFolder))
            foreach (var log in new DirectoryInfo(logFolder).GetFiles("session-*.log")
                         .OrderByDescending(f => f.LastWriteTimeUtc).Take(LogsToInclude))
                AddShared(zip, log.FullName, "logs/" + log.Name);

        if (flightJournal != null && File.Exists(flightJournal))
            AddShared(zip, flightJournal, "flight.json");
    }

    // The current log is still open for writing, so read it with sharing allowed
    static void AddShared(ZipArchive zip, string path, string entryName)
    {
        var entry = zip.CreateEntry(entryName, CompressionLevel.Optimal);
        using var src = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var dst = entry.Open();
        src.CopyTo(dst);
    }
}
