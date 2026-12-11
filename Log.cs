using System.Text;

namespace Chromalamp;

internal enum LogLevel
{
    Info,
    Ok,
    Warn,
    Error
}

internal sealed class LogEntry
{
    public DateTime Time { get; init; }
    public LogLevel Level { get; init; }
    public string Message { get; init; } = "";

    public override string ToString()
    {
        string tag = Level switch
        {
            LogLevel.Ok => "OK  ",
            LogLevel.Warn => "WARN",
            LogLevel.Error => "FAIL",
            _ => "INFO"
        };
        return $"{Time:HH:mm:ss} {tag} {Message}";
    }
}

internal static class Log
{
    private const int MaxEntries = 600;
    private static readonly List<LogEntry> entries = new();
    private static readonly object gate = new();
    private static bool fileReady;

    public static event Action<LogEntry>? Added;
    public static event Action? Cleared;

    public static string FilePath => Path.Combine(SettingsStore.Dir, "latest.log");

    public static void Info(string message) => Write(LogLevel.Info, message);
    public static void Ok(string message) => Write(LogLevel.Ok, message);
    public static void Warn(string message) => Write(LogLevel.Warn, message);
    public static void Error(string message) => Write(LogLevel.Error, message);

    public static void Write(LogLevel level, string message)
    {
        var entry = new LogEntry { Time = DateTime.Now, Level = level, Message = message };
        lock (gate)
        {
            entries.Add(entry);
            if (entries.Count > MaxEntries) entries.RemoveRange(0, entries.Count - MaxEntries);
            AppendToFile(entry);
        }
        Added?.Invoke(entry);
    }

    public static List<LogEntry> Snapshot()
    {
        lock (gate) return new List<LogEntry>(entries);
    }

    public static void Clear()
    {
        lock (gate) entries.Clear();
        Cleared?.Invoke();
    }

    public static string AllText()
    {
        var sb = new StringBuilder();
        foreach (var e in Snapshot()) sb.AppendLine(e.ToString());
        return sb.ToString();
    }

    private static void AppendToFile(LogEntry entry)
    {
        try
        {
            if (!fileReady)
            {
                Directory.CreateDirectory(SettingsStore.Dir);
                var info = new FileInfo(FilePath);
                if (info.Exists && info.Length > 512 * 1024) File.Delete(FilePath);
                fileReady = true;
            }
            File.AppendAllText(FilePath, entry.ToString() + Environment.NewLine);
        }
        catch
        {
        }
    }
}
