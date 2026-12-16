using WinPersonalization.Core.Interfaces;

namespace WinPersonalization.Storage.Logging;

public sealed class FileDiagnosticLogger : IDiagnosticLogger
{
    private readonly object _sync = new();

    public FileDiagnosticLogger(string logDirectoryPath)
    {
        LogDirectoryPath = logDirectoryPath;
        Directory.CreateDirectory(LogDirectoryPath);
    }

    public string LogDirectoryPath { get; }

    public void Info(string source, string message) => WriteEntry("INFO", source, message);

    public void Warning(string source, string message) => WriteEntry("WARN", source, message);

    public void Error(string source, string message, Exception? exception = null)
    {
        var fullMessage = exception is null
            ? message
            : $"{message} | {exception.GetType().Name}: {exception.Message}{Environment.NewLine}{exception.StackTrace}";
        WriteEntry("ERROR", source, fullMessage);
    }

    private void WriteEntry(string level, string source, string message)
    {
        try
        {
            var filePath = Path.Combine(LogDirectoryPath, $"app-{DateTime.UtcNow:yyyyMMdd}.log");
            var line = $"{DateTimeOffset.UtcNow:O} [{level}] [{source}] {message}{Environment.NewLine}";
            lock (_sync)
            {
                File.AppendAllText(filePath, line);
            }
        }
        catch
        {
            // Logging must never crash the desktop host.
        }
    }
}
