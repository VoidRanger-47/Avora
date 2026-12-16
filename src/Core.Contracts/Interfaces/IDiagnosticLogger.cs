namespace WinPersonalization.Core.Interfaces;

/// <summary>
/// Lightweight structured diagnostic logger.
/// </summary>
public interface IDiagnosticLogger
{
    string LogDirectoryPath { get; }
    void Info(string source, string message);
    void Warning(string source, string message);
    void Error(string source, string message, Exception? exception = null);
}
