using System.Collections.Concurrent;
using System.Text.Json;
using WinPersonalization.Core;
using WinPersonalization.Core.Interfaces;
using WinPersonalization.Core.Models;

namespace WinPersonalization.Productivity;

/// <summary>
/// Atomic JSON persistence store for Phase 2 productivity data under
/// %LocalAppData%\WinPersonalizationPlaceholder\productivity\ (or a configured test directory).
/// </summary>
public sealed class ProductivityStorage
{
    public const string NotesFileName = "notes.json";
    public const string WorkspacesFileName = "workspaces.json";
    public const string DockConfigFileName = "dock.json";

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    private readonly ConcurrentDictionary<string, SemaphoreSlim> _fileGates = new(StringComparer.OrdinalIgnoreCase);
    private readonly IDiagnosticLogger? _logger;

    public ProductivityStorage(string? dataDirectoryPath = null, IDiagnosticLogger? logger = null)
    {
        DataDirectoryPath = string.IsNullOrWhiteSpace(dataDirectoryPath)
            ? GetDefaultDataDirectory()
            : Path.GetFullPath(dataDirectoryPath);
        _logger = logger;
        Directory.CreateDirectory(DataDirectoryPath);
    }

    public string DataDirectoryPath { get; }
    public string NotesFilePath => Path.Combine(DataDirectoryPath, NotesFileName);
    public string WorkspacesFilePath => Path.Combine(DataDirectoryPath, WorkspacesFileName);
    public string DockConfigFilePath => Path.Combine(DataDirectoryPath, DockConfigFileName);

    public static string GetDefaultDataDirectory() => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        AppMetadata.LocalDataFolderName,
        "productivity");

    public Task<List<QuickNoteItem>> LoadNotesAsync(CancellationToken cancellationToken = default) =>
        LoadJsonAsync<List<QuickNoteItem>>(NotesFileName, () => [], cancellationToken);

    public Task SaveNotesAsync(IEnumerable<QuickNoteItem> notes, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(notes);
        return SaveJsonAsync(NotesFileName, notes.ToList(), cancellationToken);
    }

    public Task<List<WorkspaceDefinition>> LoadWorkspacesAsync(CancellationToken cancellationToken = default) =>
        LoadJsonAsync<List<WorkspaceDefinition>>(WorkspacesFileName, () => [], cancellationToken);

    public Task SaveWorkspacesAsync(IEnumerable<WorkspaceDefinition> workspaces, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(workspaces);
        return SaveJsonAsync(WorkspacesFileName, workspaces.ToList(), cancellationToken);
    }

    public Task<DockConfiguration> LoadDockConfigAsync(CancellationToken cancellationToken = default) =>
        LoadJsonAsync(DockConfigFileName, () => new DockConfiguration(), cancellationToken);

    public Task SaveDockConfigAsync(DockConfiguration config, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(config);
        return SaveJsonAsync(DockConfigFileName, config, cancellationToken);
    }

    public async Task<T> LoadJsonAsync<T>(string fileName, Func<T> defaultFactory, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(defaultFactory);
        var filePath = ResolveSafeFilePath(fileName);
        var gate = _fileGates.GetOrAdd(filePath, _ => new SemaphoreSlim(1, 1));

        await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (!File.Exists(filePath))
            {
                return defaultFactory();
            }

            try
            {
                var json = await File.ReadAllTextAsync(filePath, cancellationToken).ConfigureAwait(false);
                var parsed = JsonSerializer.Deserialize<T>(json, SerializerOptions);
                if (parsed is not null)
                {
                    return parsed;
                }
            }
            catch (Exception ex) when (ex is JsonException or IOException)
            {
                _logger?.Warning(nameof(ProductivityStorage), $"Primary file '{fileName}' unreadable ({ex.Message}); checking backup.");
                var backupPath = filePath + ".bak";
                if (File.Exists(backupPath))
                {
                    try
                    {
                        var backupJson = await File.ReadAllTextAsync(backupPath, cancellationToken).ConfigureAwait(false);
                        var recovered = JsonSerializer.Deserialize<T>(backupJson, SerializerOptions);
                        if (recovered is not null)
                        {
                            return recovered;
                        }
                    }
                    catch (Exception backupEx)
                    {
                        _logger?.Error(nameof(ProductivityStorage), $"Backup recovery failed for '{fileName}'.", backupEx);
                    }
                }
            }

            return defaultFactory();
        }
        finally
        {
            gate.Release();
        }
    }

    public async Task SaveJsonAsync<T>(string fileName, T data, CancellationToken cancellationToken = default)
    {
        var filePath = ResolveSafeFilePath(fileName);
        var gate = _fileGates.GetOrAdd(filePath, _ => new SemaphoreSlim(1, 1));

        await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            Directory.CreateDirectory(DataDirectoryPath);
            var tempPath = filePath + ".tmp";
            var backupPath = filePath + ".bak";
            var json = JsonSerializer.Serialize(data, SerializerOptions);

            await File.WriteAllTextAsync(tempPath, json, cancellationToken).ConfigureAwait(false);

            if (File.Exists(filePath))
            {
                File.Copy(filePath, backupPath, overwrite: true);
            }

            File.Move(tempPath, filePath, overwrite: true);
        }
        finally
        {
            gate.Release();
        }
    }

    private string ResolveSafeFilePath(string fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName))
        {
            throw new ArgumentException("File name cannot be empty.", nameof(fileName));
        }

        var safeName = Path.GetFileName(fileName.Trim());
        if (!string.Equals(safeName, fileName.Trim(), StringComparison.Ordinal))
        {
            throw new ArgumentException("File name must not contain directory separators.", nameof(fileName));
        }

        return Path.Combine(DataDirectoryPath, safeName);
    }
}
