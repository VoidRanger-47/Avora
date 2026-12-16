using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using WinPersonalization.Core;
using WinPersonalization.Core.Interfaces;
using WinPersonalization.Core.Models;

namespace WinPersonalization.Extensions;

/// <summary>
/// Declarative local plugin manifest manager and permission-scoped host.
/// Validates JSON schemas, SemVer versions, safe identifiers, and least-privilege PluginPermissions
/// with zero arbitrary code execution, reflection loading, or script evaluation.
/// </summary>
public sealed partial class LocalPluginManager : ILocalPluginManager, IPluginHost
{
    private const int MaxManifestBytes = 65_536;
    private const int AllDefinedPermissionsMask =
        (int)(PluginPermissions.ReadSystemState
              | PluginPermissions.ProvideThemeComponents
              | PluginPermissions.ProvideDesktopWidget
              | PluginPermissions.ProvideWallpaperRenderer
              | PluginPermissions.OptionalWindowsIntegration);

    private static readonly string[] ForbiddenJsonPropertyNames =
        ["$type", "assembly", "assemblyPath", "dll", "executable", "entryPoint", "script", "command", "powershell", "eval"];

    private static readonly string[] ForbiddenTextSchemes =
        ["javascript:", "vbscript:", "powershell:", "cmd:", "mshta:"];

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly IDiagnosticLogger? _logger;
    private readonly ISettingsStore? _settingsStore;
    private readonly bool _allowOptionalWindowsIntegration;
    private readonly List<PluginPackageManifest> _plugins = [];

    public LocalPluginManager(
        IDiagnosticLogger? logger = null,
        ISettingsStore? settingsStore = null,
        string? pluginsDirectoryPath = null,
        bool allowOptionalWindowsIntegration = false)
    {
        _logger = logger;
        _settingsStore = settingsStore;
        _allowOptionalWindowsIntegration = allowOptionalWindowsIntegration;
        PluginsDirectoryPath = string.IsNullOrWhiteSpace(pluginsDirectoryPath)
            ? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                AppMetadata.LocalDataFolderName,
                "plugins")
            : pluginsDirectoryPath;
        RegistryFilePath = Path.Combine(PluginsDirectoryPath, "installed-plugins.json");
        Directory.CreateDirectory(PluginsDirectoryPath);
    }

    public string PluginsDirectoryPath { get; }
    public string RegistryFilePath { get; }

    public IReadOnlyList<PluginPackageManifest> InstalledPlugins
    {
        get
        {
            lock (_plugins)
            {
                return _plugins.Select(CloneManifest).ToList();
            }
        }
    }

    public event EventHandler? PluginsChanged;

    public IReadOnlyList<PluginDescriptor> GetDiscoveredPlugins()
    {
        lock (_plugins)
        {
            return _plugins.Select(p => new PluginDescriptor(
                p.PluginId,
                p.Name,
                p.Version,
                p.Author,
                p.RequestedPermissions,
                p.IsEnabled)).ToList();
        }
    }

    public bool HasPermission(string pluginId, PluginPermissions permission)
    {
        if (string.IsNullOrWhiteSpace(pluginId) || permission == PluginPermissions.None)
        {
            return false;
        }

        lock (_plugins)
        {
            var plugin = _plugins.FirstOrDefault(p =>
                string.Equals(p.PluginId, pluginId, StringComparison.OrdinalIgnoreCase));

            if (plugin is null || !plugin.IsEnabled)
            {
                return false;
            }

            return (plugin.RequestedPermissions & permission) == permission;
        }
    }

    public async Task LoadAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            List<PluginPackageManifest> loaded = [];
            if (File.Exists(RegistryFilePath))
            {
                loaded = await ReadWithBackupFallbackAsync(cancellationToken).ConfigureAwait(false);
            }

            lock (_plugins)
            {
                _plugins.Clear();
                foreach (var item in loaded)
                {
                    var (isValid, _) = ValidateManifestInternal(item, _allowOptionalWindowsIntegration);
                    if (isValid)
                    {
                        _plugins.Add(item);
                    }
                    else
                    {
                        _logger?.Warning(nameof(LocalPluginManager), $"Skipped invalid persisted plugin manifest '{item.PluginId}'.");
                    }
                }
            }
        }
        finally
        {
            _gate.Release();
        }

        PluginsChanged?.Invoke(this, EventArgs.Empty);
    }

    public (bool IsValid, string Message) ValidateManifest(PluginPackageManifest manifest)
    {
        if (manifest is null)
        {
            return (false, "Plugin manifest cannot be null.");
        }

        return ValidateManifestInternal(manifest, _allowOptionalWindowsIntegration);
    }

    public async Task<(bool Success, string Message)> InstallLocalManifestAsync(
        string jsonManifest,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(jsonManifest))
        {
            return (false, "Plugin JSON manifest cannot be empty.");
        }

        if (jsonManifest.Length > MaxManifestBytes)
        {
            return (false, $"Plugin manifest exceeds maximum declarative size limit ({MaxManifestBytes} bytes).");
        }

        PluginPackageManifest? manifest;
        try
        {
            using var doc = JsonDocument.Parse(jsonManifest);
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
            {
                return (false, "Plugin manifest root must be a JSON object.");
            }

            if (ContainsForbiddenJsonMember(doc.RootElement, out var offendingKey))
            {
                return (false, $"Rejected unsafe manifest field '{offendingKey}'. Declarative manifests cannot specify binaries, scripts, or reflection types.");
            }

            manifest = JsonSerializer.Deserialize<PluginPackageManifest>(jsonManifest, SerializerOptions);
        }
        catch (JsonException ex)
        {
            return (false, $"Invalid plugin JSON syntax: {ex.Message}");
        }

        if (manifest is null)
        {
            return (false, "Could not deserialize PluginPackageManifest.");
        }

        // Security invariant: Never trust verified/enabled flags from unverified external JSON input.
        manifest.IsVerifiedLocalPackage = false;
        manifest.IsEnabled = false;
        manifest.PluginId = manifest.PluginId.Trim();
        manifest.Name = manifest.Name.Trim();
        manifest.Author = manifest.Author.Trim();
        manifest.Description = (manifest.Description ?? string.Empty).Trim();
        manifest.SchemaVersion = manifest.SchemaVersion.Trim();
        manifest.Version = manifest.Version.Trim();
        manifest.MinAppVersion = manifest.MinAppVersion.Trim();

        var allowOptional = await ResolveOptionalWindowsIntegrationPolicyAsync(cancellationToken).ConfigureAwait(false);
        var (isValid, validationMessage) = ValidateManifestInternal(manifest, allowOptional);
        if (!isValid)
        {
            _logger?.Warning(nameof(LocalPluginManager), $"Rejected plugin manifest '{manifest.PluginId}': {validationMessage}");
            return (false, validationMessage);
        }

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await EnsureLoadedUnlockedAsync(cancellationToken).ConfigureAwait(false);
            bool replaced;
            lock (_plugins)
            {
                var idx = _plugins.FindIndex(p => string.Equals(p.PluginId, manifest.PluginId, StringComparison.OrdinalIgnoreCase));
                if (idx >= 0)
                {
                    _plugins[idx] = manifest;
                    replaced = true;
                }
                else
                {
                    _plugins.Add(manifest);
                    replaced = false;
                }
            }

            await PersistAtomicallyUnlockedAsync(cancellationToken).ConfigureAwait(false);
            _logger?.Info(nameof(LocalPluginManager),
                $"{(replaced ? "Updated" : "Installed")} declarative plugin '{manifest.Name}' ({manifest.PluginId} v{manifest.Version}) with permissions [{manifest.RequestedPermissions}] (initially disabled).");
        }
        finally
        {
            _gate.Release();
        }

        PluginsChanged?.Invoke(this, EventArgs.Empty);
        return (true, $"Installed '{manifest.Name}' ({manifest.PluginId} v{manifest.Version}). Review permissions and toggle Enable to activate.");
    }

    public async Task SetPluginEnabledAsync(string pluginId, bool enabled, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(pluginId))
        {
            throw new ArgumentException("PluginId is required.", nameof(pluginId));
        }

        var allowOptional = await ResolveOptionalWindowsIntegrationPolicyAsync(cancellationToken).ConfigureAwait(false);

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await EnsureLoadedUnlockedAsync(cancellationToken).ConfigureAwait(false);
            lock (_plugins)
            {
                var plugin = _plugins.FirstOrDefault(p => string.Equals(p.PluginId, pluginId, StringComparison.OrdinalIgnoreCase));
                if (plugin is null)
                {
                    throw new KeyNotFoundException($"Plugin '{pluginId}' is not installed.");
                }

                if (enabled && plugin.RequestedPermissions.HasFlag(PluginPermissions.OptionalWindowsIntegration) && !allowOptional)
                {
                    throw new InvalidOperationException(
                        $"Plugin '{plugin.Name}' requests OptionalWindowsIntegration, which is blocked by current least-privilege settings.");
                }

                plugin.IsEnabled = enabled;
            }

            await PersistAtomicallyUnlockedAsync(cancellationToken).ConfigureAwait(false);
            _logger?.Info(nameof(LocalPluginManager), $"Plugin '{pluginId}' {(enabled ? "enabled" : "disabled")}.");
        }
        finally
        {
            _gate.Release();
        }

        PluginsChanged?.Invoke(this, EventArgs.Empty);
    }

    public async Task<bool> UninstallPluginAsync(string pluginId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(pluginId))
        {
            return false;
        }

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await EnsureLoadedUnlockedAsync(cancellationToken).ConfigureAwait(false);
            lock (_plugins)
            {
                var idx = _plugins.FindIndex(p => string.Equals(p.PluginId, pluginId, StringComparison.OrdinalIgnoreCase));
                if (idx < 0)
                {
                    return false;
                }

                _plugins.RemoveAt(idx);
            }

            await PersistAtomicallyUnlockedAsync(cancellationToken).ConfigureAwait(false);
            _logger?.Info(nameof(LocalPluginManager), $"Uninstalled plugin '{pluginId}'.");
        }
        finally
        {
            _gate.Release();
        }

        PluginsChanged?.Invoke(this, EventArgs.Empty);
        return true;
    }

    private async Task<bool> ResolveOptionalWindowsIntegrationPolicyAsync(CancellationToken cancellationToken)
    {
        if (_allowOptionalWindowsIntegration)
        {
            return true;
        }

        if (_settingsStore is not null)
        {
            try
            {
                var settings = await _settingsStore.LoadAsync(cancellationToken).ConfigureAwait(false);
                return settings.Integrations.AllowExperimentalShellPlugins;
            }
            catch
            {
                return false;
            }
        }

        return false;
    }

    private static (bool IsValid, string Message) ValidateManifestInternal(
        PluginPackageManifest manifest,
        bool allowOptionalWindowsIntegration)
    {
        if (string.IsNullOrWhiteSpace(manifest.SchemaVersion) || !StrictSemVerRegex().IsMatch(manifest.SchemaVersion) ||
            !manifest.SchemaVersion.StartsWith("1.", StringComparison.Ordinal))
        {
            return (false, $"Unsupported SchemaVersion '{manifest.SchemaVersion}'. Expected SemVer 1.x.y.");
        }

        if (string.IsNullOrWhiteSpace(manifest.PluginId) ||
            manifest.PluginId.Contains("..", StringComparison.Ordinal) ||
            !SafePluginIdRegex().IsMatch(manifest.PluginId))
        {
            return (false, "PluginId must be 3–64 safe characters (alphanumeric segments separated by '.', '-', or '_') with no path traversal.");
        }

        if (string.IsNullOrWhiteSpace(manifest.Name) || manifest.Name.Length < 2 || manifest.Name.Length > 80 || ContainsUnsafeText(manifest.Name))
        {
            return (false, "Plugin Name must be 2–80 safe characters.");
        }

        if (string.IsNullOrWhiteSpace(manifest.Author) || manifest.Author.Length > 80 || ContainsUnsafeText(manifest.Author))
        {
            return (false, "Plugin Author is required (<= 80 safe characters).");
        }

        if ((manifest.Description?.Length ?? 0) > 400 || ContainsUnsafeText(manifest.Description))
        {
            return (false, "Plugin Description must not exceed 400 safe characters.");
        }

        if (string.IsNullOrWhiteSpace(manifest.Version) || !SemVerWithPreReleaseRegex().IsMatch(manifest.Version))
        {
            return (false, $"Invalid plugin Version '{manifest.Version}'. Expected SemVer format (e.g., 1.0.0 or 1.2.0-beta.1).");
        }

        if (string.IsNullOrWhiteSpace(manifest.MinAppVersion) || !SemVerWithPreReleaseRegex().IsMatch(manifest.MinAppVersion))
        {
            return (false, $"Invalid MinAppVersion '{manifest.MinAppVersion}'. Expected SemVer format (e.g., 0.1.0).");
        }

        if (TryParseMajorMinorPatch(manifest.MinAppVersion, out var minVer) && minVer > new Version(1, 0, 0))
        {
            return (false, $"Plugin requires newer app version '{manifest.MinAppVersion}' (current host supports <= 1.0.0).");
        }

        var rawPermissions = (int)manifest.RequestedPermissions;
        if ((rawPermissions & ~AllDefinedPermissionsMask) != 0)
        {
            return (false, "RequestedPermissions contains undefined or out-of-scope permission bits.");
        }

        if (manifest.RequestedPermissions.HasFlag(PluginPermissions.OptionalWindowsIntegration) &&
            !allowOptionalWindowsIntegration)
        {
            return (false, "Least-privilege policy blocks OptionalWindowsIntegration unless experimental shell plugins are explicitly enabled.");
        }

        return (true, "Valid declarative plugin manifest (zero arbitrary code execution).");
    }

    private static bool ContainsForbiddenJsonMember(JsonElement element, out string offendingKey)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (var prop in element.EnumerateObject())
                {
                    if (ForbiddenJsonPropertyNames.Any(f => string.Equals(prop.Name, f, StringComparison.OrdinalIgnoreCase)))
                    {
                        offendingKey = prop.Name;
                        return true;
                    }

                    if (ContainsForbiddenJsonMember(prop.Value, out offendingKey))
                    {
                        return true;
                    }
                }
                break;

            case JsonValueKind.Array:
                foreach (var item in element.EnumerateArray())
                {
                    if (ContainsForbiddenJsonMember(item, out offendingKey))
                    {
                        return true;
                    }
                }
                break;
        }

        offendingKey = string.Empty;
        return false;
    }

    private static bool ContainsUnsafeText(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return false;
        }

        if (value.Any(c => char.IsControl(c) && c != '\r' && c != '\n' && c != '\t'))
        {
            return true;
        }

        return ForbiddenTextSchemes.Any(s => value.Contains(s, StringComparison.OrdinalIgnoreCase));
    }

    private static bool TryParseMajorMinorPatch(string semVer, out Version version)
    {
        var core = semVer.Split('-')[0];
        return Version.TryParse(core, out version!);
    }

    private async Task EnsureLoadedUnlockedAsync(CancellationToken cancellationToken)
    {
        lock (_plugins)
        {
            if (_plugins.Count > 0 || !File.Exists(RegistryFilePath))
            {
                return;
            }
        }

        var loaded = await ReadWithBackupFallbackAsync(cancellationToken).ConfigureAwait(false);
        lock (_plugins)
        {
            if (_plugins.Count == 0)
            {
                _plugins.AddRange(loaded);
            }
        }
    }

    private async Task<List<PluginPackageManifest>> ReadWithBackupFallbackAsync(CancellationToken cancellationToken)
    {
        try
        {
            var json = await File.ReadAllTextAsync(RegistryFilePath, cancellationToken).ConfigureAwait(false);
            return JsonSerializer.Deserialize<List<PluginPackageManifest>>(json, SerializerOptions) ?? [];
        }
        catch (Exception ex) when (ex is JsonException or IOException)
        {
            _logger?.Warning(nameof(LocalPluginManager), $"Plugin registry unreadable ({ex.Message}); trying backup.");
            var backupPath = RegistryFilePath + ".bak";
            if (File.Exists(backupPath))
            {
                try
                {
                    var backupJson = await File.ReadAllTextAsync(backupPath, cancellationToken).ConfigureAwait(false);
                    return JsonSerializer.Deserialize<List<PluginPackageManifest>>(backupJson, SerializerOptions) ?? [];
                }
                catch (Exception backupEx)
                {
                    _logger?.Error(nameof(LocalPluginManager), "Plugin registry backup recovery failed.", backupEx);
                }
            }

            return [];
        }
    }

    private async Task PersistAtomicallyUnlockedAsync(CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(PluginsDirectoryPath);
        List<PluginPackageManifest> snapshot;
        lock (_plugins)
        {
            snapshot = _plugins.Select(CloneManifest).ToList();
        }

        var tempPath = RegistryFilePath + ".tmp";
        var backupPath = RegistryFilePath + ".bak";
        var json = JsonSerializer.Serialize(snapshot, SerializerOptions);

        await File.WriteAllTextAsync(tempPath, json, cancellationToken).ConfigureAwait(false);
        if (File.Exists(RegistryFilePath))
        {
            File.Copy(RegistryFilePath, backupPath, overwrite: true);
        }

        File.Move(tempPath, RegistryFilePath, overwrite: true);
    }

    private static PluginPackageManifest CloneManifest(PluginPackageManifest source) => new()
    {
        SchemaVersion = source.SchemaVersion,
        PluginId = source.PluginId,
        Name = source.Name,
        Version = source.Version,
        Author = source.Author,
        Description = source.Description,
        MinAppVersion = source.MinAppVersion,
        RequestedPermissions = source.RequestedPermissions,
        IsEnabled = source.IsEnabled,
        IsVerifiedLocalPackage = source.IsVerifiedLocalPackage
    };

    [GeneratedRegex(@"^[a-zA-Z0-9]+([._-][a-zA-Z0-9]+)*$")]
    private static partial Regex SafePluginIdRegex();

    [GeneratedRegex(@"^\d+\.\d+\.\d+$")]
    private static partial Regex StrictSemVerRegex();

    [GeneratedRegex(@"^\d+\.\d+\.\d+(-[a-zA-Z0-9.-]{1,32})?$")]
    private static partial Regex SemVerWithPreReleaseRegex();
}
