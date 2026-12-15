using System.IO;

namespace PebbleNotes.Services;

public static class AppLogger
{
    private const long MaxLogBytes = 2 * 1024 * 1024; // 2 MB cap

    private static readonly string LogDir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "PebbleNotes");

    public static readonly string LogFile = Path.Combine(LogDir, "app.log");
    private static readonly object Sync = new();

    public static void Info(string message) => Write("INFO", message);

    public static void Error(string message, Exception? ex = null) =>
        Write("ERROR", ex == null ? message : $"{message} | {ex}");

    private static void Write(string level, string message)
    {
        lock (Sync)
        {
            try
            {
                Directory.CreateDirectory(LogDir);
                RotateIfNeeded();
                var line = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}] [{level}] {message}{Environment.NewLine}";
                File.AppendAllText(LogFile, line);
            }
            catch
            {
                // Ignore logging I/O errors so logging never crashes the app
            }
        }
    }

    private static void RotateIfNeeded()
    {
        if (!File.Exists(LogFile)) return;
        var info = new FileInfo(LogFile);
        if (info.Length < MaxLogBytes) return;

        var backup = LogFile + ".old";
        File.Move(LogFile, backup, overwrite: true);
    }
}
