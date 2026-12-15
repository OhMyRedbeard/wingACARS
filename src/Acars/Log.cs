using System.IO;
namespace Acars;

// One text file per session in %LOCALAPPDATA%\WingACARS\logs
// Never logs the API key or response bodies from successful calls.
public static class Log
{
    public static readonly string Folder = Path.Combine(
        AppInfo.DataDir, "logs");
    static StreamWriter? w;
    static readonly object gate = new();

    public static void Init()
    {
        Directory.CreateDirectory(Folder);
        foreach (var old in new DirectoryInfo(Folder).GetFiles("session-*.log")
                     .OrderByDescending(f => f.CreationTimeUtc).Skip(20))
            old.Delete();
        w = new StreamWriter(Path.Combine(Folder, $"session-{DateTime.Now:yyyyMMdd-HHmmss}.log")) { AutoFlush = true };
        Write($"{AppInfo.Name} {AppInfo.Version} started. {Environment.OSVersion}, .NET {Environment.Version}");
    }

    public static void Write(string line)
    {
        lock (gate) w?.WriteLine($"{DateTime.UtcNow:HH:mm:ss.fff}Z {line}");
    }
}
