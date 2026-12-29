using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage.Pickers;
using WinPersonalization.Core.Interfaces;
using WinPersonalization.Core.Models;
using WinPersonalization.Customization;
using WinPersonalization.App.Helpers;
using Microsoft.UI.Xaml.Media;
using WinRT.Interop;

namespace WinPersonalization.App.Views;

public sealed class DynamicRuleListEntry
{
    public required DynamicThemeRule Rule { get; init; }
    public string Id => Rule.Id;
    public string Name => Rule.Name;
    public bool IsEnabled => Rule.IsEnabled;
    public string Summary
    {
        get
        {
            var parts = new List<string>();
            if (Rule.StartTimeLocal is TimeSpan s && Rule.EndTimeLocal is TimeSpan e)
            {
                parts.Add($"{s:hh\\:mm}–{e:hh\\:mm}");
            }
            else if (Rule.StartTimeLocal is TimeSpan sOnly)
            {
                parts.Add($"From {sOnly:hh\\:mm}");
            }
            else if (Rule.EndTimeLocal is TimeSpan eOnly)
            {
                parts.Add($"Until {eOnly:hh\\:mm}");
            }

            if (Rule.TriggerOnBatterySaver)
            {
                parts.Add("Battery Saver");
            }

            if (parts.Count == 0)
            {
                parts.Add("Manual");
            }

            return $"{string.Join(" • ", parts)} → {Rule.TargetThemeId}";
        }
    }
}

public sealed partial class WallpapersPage : Page
{
    private static readonly JsonSerializerOptions PlaylistJsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    private readonly IWallpaperEngine? _wallpaperEngine;
    private readonly IDynamicThemeScheduler? _themeScheduler;
    private readonly IThemeArchiveService? _themeArchive;
    private readonly ObservableCollection<WallpaperPlaylistItem> _playlist = [];
    private readonly ObservableCollection<DynamicRuleListEntry> _ruleEntries = [];
    private readonly ObservableCollection<ThemeManifest> _themes = [];

    private string _playlistFilePath = string.Empty;
    private int _playlistCursor = -1;
    private string _selectedGalleryGenre = "All";
    private string _selectedThemeFilter = "All";
    private bool _isGeneratingAll4k;
    private bool _isGeneratingAllTheme;

    public WallpapersPage()
    {
        _wallpaperEngine = App.Services.ResolvePhaseService<IWallpaperEngine>();
        _themeScheduler = App.Services.ResolvePhaseService<IDynamicThemeScheduler>();
        _themeArchive = App.Services.ResolvePhaseService<IThemeArchiveService>();

        InitializeComponent();

        _playlistFilePath = Path.Combine(
            App.Services.SettingsStore.SettingsDirectoryPath,
            "customization",
            "wallpaper-playlist.json");

        FitModeCombo.SelectedIndex = 0;
        RuleStartTimePicker.Time = new TimeSpan(19, 0, 0);
        RuleEndTimePicker.Time = new TimeSpan(7, 0, 0);

        Loaded += WallpapersPage_Loaded;
        ActualThemeChanged += (_, _) =>
        {
            if (IsLoaded)
            {
                BuildGenrePills();
                RenderGalleryCards();
                BuildThemeGalleryFilters();
                RenderThemeGalleryCards();
            }
        };
    }

    private async void WallpapersPage_Loaded(object sender, RoutedEventArgs e)
    {
        ConfigurePhaseAvailability();
        BuildGenrePills();
        RenderGalleryCards();
        BuildThemeGalleryFilters();
        RenderThemeGalleryCards();
        _ = EnsureMissingThemeWallpapersAsync();
        await RefreshEnvironmentWallpaperAsync();
        await LoadPlaylistFromDiskAsync();
        await RefreshThemesAsync();

        if (_themeScheduler is not null)
        {
            await _themeScheduler.LoadAsync();
            RefreshRulesUi();
            EvaluateAndDisplayStatus(applyTheme: false);
        }
    }

    private void ConfigurePhaseAvailability()
    {
        var missing = new List<string>();
        if (_wallpaperEngine is null) missing.Add("IWallpaperEngine");
        if (_themeScheduler is null) missing.Add("IDynamicThemeScheduler");
        if (_themeArchive is null) missing.Add("IThemeArchiveService");

        if (missing.Count > 0)
        {
            ServiceMissingBanner.IsOpen = true;
            ServiceMissingBanner.Message =
                $"Missing AppServices registrations: {string.Join(", ", missing)}. Register these Phase 3 services in AppServices.cs to enable all actions.";
        }
        else
        {
            ServiceMissingBanner.IsOpen = false;
        }

        var hasWallpaper = _wallpaperEngine is not null;
        ApplyWallpaperButton.IsEnabled = hasWallpaper;
        ApplyPlaylistItemButton.IsEnabled = hasWallpaper;
        NextPlaylistItemButton.IsEnabled = hasWallpaper;
        AnimatedEngineNoteText.Text = _wallpaperEngine?.IsAnimatedEngineAvailable == true
            ? "Animated / shader wallpaper engine active."
            : "Static desktop wallpaper engine active (animated shader wallpapers coming soon).";

        var hasScheduler = _themeScheduler is not null;
        SaveRuleButton.IsEnabled = hasScheduler;
        AddStarterRulesButton.IsEnabled = hasScheduler;
        EvaluateRulesButton.IsEnabled = hasScheduler;

        var hasArchive = _themeArchive is not null;
        ExportThemeJsonButton.IsEnabled = hasArchive;
        SaveArchiveFileButton.IsEnabled = hasArchive;
        ImportThemeJsonButton.IsEnabled = hasArchive;
    }

    private async Task RefreshEnvironmentWallpaperAsync()
    {
        try
        {
            var env = await App.Services.WindowsIntegration.ReadEnvironmentAsync();
            var currentPath = env.CurrentWallpaperPath;
            CurrentOsWallpaperText.Text = string.IsNullOrWhiteSpace(currentPath)
                ? "Current Windows Desktop: Solid background / unset"
                : $"Current Windows Desktop: {currentPath}";

            if (string.IsNullOrWhiteSpace(WallpaperPathBox.Text) && !string.IsNullOrWhiteSpace(currentPath))
            {
                WallpaperPathBox.Text = currentPath;
            }
            else
            {
                UpdateWallpaperPreview(WallpaperPathBox.Text);
            }
        }
        catch (Exception ex)
        {
            CurrentOsWallpaperText.Text = $"Could not query current Windows wallpaper: {ex.Message}";
        }
    }

    private void UpdateWallpaperPreview(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path.Trim()))
        {
            WallpaperPreviewImage.Source = null;
            WallpaperPreviewImage.Visibility = Visibility.Collapsed;
            PreviewEmptyText.Visibility = Visibility.Visible;
            return;
        }

        try
        {
            var uri = new Uri(Path.GetFullPath(path.Trim()));
            WallpaperPreviewImage.Source = new BitmapImage(uri);
            WallpaperPreviewImage.Visibility = Visibility.Visible;
            PreviewEmptyText.Visibility = Visibility.Collapsed;
        }
        catch
        {
            WallpaperPreviewImage.Source = null;
            WallpaperPreviewImage.Visibility = Visibility.Collapsed;
            PreviewEmptyText.Visibility = Visibility.Visible;
        }
    }

    private async Task RefreshThemesAsync()
    {
        var themes = await App.Services.ThemeEngine.GetAllThemesAsync();
        _themes.Clear();
        foreach (var t in themes)
        {
            _themes.Add(t);
        }

        RuleTargetThemeCombo.ItemsSource = _themes;
        if (_themes.Count > 0 && RuleTargetThemeCombo.SelectedItem is null)
        {
            RuleTargetThemeCombo.SelectedIndex = 0;
        }

        ExportThemeCombo.ItemsSource = _themes;
        ExportThemeCombo.SelectedItem = _themes.FirstOrDefault(t => t.Id == App.Services.ThemeEngine.ActiveTheme.Id)
                                         ?? _themes.FirstOrDefault();
    }

    private async Task LoadPlaylistFromDiskAsync()
    {
        _playlist.Clear();
        if (File.Exists(_playlistFilePath))
        {
            try
            {
                var json = await File.ReadAllTextAsync(_playlistFilePath);
                var items = JsonSerializer.Deserialize<List<WallpaperPlaylistItem>>(json, PlaylistJsonOptions) ?? [];
                foreach (var item in items)
                {
                    _playlist.Add(item);
                }
            }
            catch (Exception ex)
            {
                WallpaperStatusText.Text = $"Could not load saved playlist: {ex.Message}";
            }
        }

        PlaylistListView.ItemsSource = _playlist;
        PlaylistCountText.Text = $"{_playlist.Count} item(s)";
    }

    private async Task SavePlaylistToDiskAsync()
    {
        var dir = Path.GetDirectoryName(_playlistFilePath);
        if (!string.IsNullOrWhiteSpace(dir))
        {
            Directory.CreateDirectory(dir);
        }

        var temp = _playlistFilePath + ".tmp";
        var json = JsonSerializer.Serialize(_playlist.ToList(), PlaylistJsonOptions);
        await File.WriteAllTextAsync(temp, json);
        File.Move(temp, _playlistFilePath, overwrite: true);
        PlaylistCountText.Text = $"{_playlist.Count} item(s)";
    }

    private void RefreshRulesUi()
    {
        if (_themeScheduler is null) return;

        _ruleEntries.Clear();
        foreach (var rule in _themeScheduler.Rules)
        {
            _ruleEntries.Add(new DynamicRuleListEntry { Rule = rule });
        }

        DynamicRulesListView.ItemsSource = _ruleEntries;
    }

    private string? EvaluateAndDisplayStatus(bool applyTheme)
    {
        if (_themeScheduler is null) return null;

        bool isBatterySaverOn;
        var monitor = App.Services.DynamicIslandService.SharedMonitor;
        if (monitor.SubscriberCount > 0)
        {
            isBatterySaverOn = monitor.LatestSnapshot.IsBatterySaverOn;
        }
        else
        {
            using var sub = monitor.AcquireSubscription();
            isBatterySaverOn = monitor.LatestSnapshot.IsBatterySaverOn;
        }

        var nowLocal = DateTimeOffset.Now;
        var recommended = _themeScheduler.EvaluateRecommendedThemeId(nowLocal, isBatterySaverOn);
        if (string.IsNullOrWhiteSpace(recommended))
        {
            SchedulerStatusText.Text =
                $"Evaluated at {nowLocal:HH:mm} (Battery Saver: {(isBatterySaverOn ? "ON" : "OFF")}) — no enabled rules matched.";
            return null;
        }

        SchedulerStatusText.Text =
            $"Evaluated at {nowLocal:HH:mm} (Battery Saver: {(isBatterySaverOn ? "ON" : "OFF")}) → Recommended theme: '{recommended}'.";
        return recommended;
    }

    private async void RefreshOsWallpaper_Click(object sender, RoutedEventArgs e)
    {
        await RefreshEnvironmentWallpaperAsync();
        WallpaperStatusText.Text = "Refreshed current Windows wallpaper inspection.";
    }

    private void WallpaperPathBox_TextChanged(object sender, TextChangedEventArgs e) =>
        UpdateWallpaperPreview(WallpaperPathBox.Text);

    private async void BrowseWallpaper_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var hwnd = GetHostWindowHandle();
            if (hwnd == IntPtr.Zero)
            {
                WallpaperStatusText.Text = "Window handle unavailable; paste the full local image path directly into the path box.";
                return;
            }

            var picker = new FileOpenPicker
            {
                SuggestedStartLocation = PickerLocationId.PicturesLibrary,
                ViewMode = PickerViewMode.Thumbnail
            };
            picker.FileTypeFilter.Add(".jpg");
            picker.FileTypeFilter.Add(".jpeg");
            picker.FileTypeFilter.Add(".png");
            picker.FileTypeFilter.Add(".bmp");
            picker.FileTypeFilter.Add(".webp");
            InitializeWithWindow.Initialize(picker, hwnd);

            var file = await picker.PickSingleFileAsync();
            if (file is not null)
            {
                WallpaperPathBox.Text = file.Path;
                if (string.IsNullOrWhiteSpace(PlaylistNameBox.Text))
                {
                    PlaylistNameBox.Text = Path.GetFileNameWithoutExtension(file.Path);
                }
                WallpaperStatusText.Text = $"Selected '{file.Name}'.";
            }
        }
        catch (Exception ex)
        {
            WallpaperStatusText.Text = $"File picker unavailable ({ex.Message}). Paste image path manually.";
        }
    }

    private async void ApplyWallpaper_Click(object sender, RoutedEventArgs e)
    {
        if (_wallpaperEngine is null) return;

        var path = WallpaperPathBox.Text?.Trim();
        var fitMode = (FitModeCombo.SelectedItem as ComboBoxItem)?.Tag as string ?? "Fill";
        await ApplyStaticWallpaperSafeAsync(path, fitMode);
    }

    private async Task ApplyStaticWallpaperSafeAsync(string? path, string fitMode)
    {
        if (_wallpaperEngine is null) return;

        try
        {
            await _wallpaperEngine.ApplyWallpaperAsync(new WallpaperSettings
            {
                Kind = WallpaperKind.StaticImage,
                AssetPath = path,
                FitMode = fitMode
            });

            await RefreshEnvironmentWallpaperAsync();
            WallpaperStatusText.Text = $"Applied desktop wallpaper '{Path.GetFileName(path)}' ({fitMode}) and captured rollback snapshot.";
        }
        catch (Exception ex)
        {
            WallpaperStatusText.Text = $"Wallpaper apply failed: {ex.Message}";
        }
    }

    private async void AddToPlaylist_Click(object sender, RoutedEventArgs e)
    {
        var path = WallpaperPathBox.Text?.Trim();
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            WallpaperStatusText.Text = "Select an existing local image file before adding to playlist.";
            return;
        }

        var fitMode = (FitModeCombo.SelectedItem as ComboBoxItem)?.Tag as string ?? "Fill";
        var name = string.IsNullOrWhiteSpace(PlaylistNameBox.Text)
            ? Path.GetFileNameWithoutExtension(path)
            : PlaylistNameBox.Text.Trim();

        var item = new WallpaperPlaylistItem
        {
            Id = Guid.NewGuid().ToString("N")[..10],
            Name = name,
            Kind = WallpaperKind.StaticImage,
            FilePath = Path.GetFullPath(path),
            FitMode = fitMode
        };

        _playlist.Add(item);
        await SavePlaylistToDiskAsync();
        PlaylistListView.SelectedItem = item;
        PlaylistNameBox.Text = string.Empty;
        WallpaperStatusText.Text = $"Added '{item.Name}' to wallpaper playlist.";
    }

    private void PlaylistListView_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (PlaylistListView.SelectedItem is WallpaperPlaylistItem item)
        {
            _playlistCursor = _playlist.IndexOf(item);
            WallpaperPathBox.Text = item.FilePath;
            SelectFitMode(item.FitMode);
        }
    }

    private async void ApplyPlaylistItem_Click(object sender, RoutedEventArgs e)
    {
        if (PlaylistListView.SelectedItem is not WallpaperPlaylistItem item)
        {
            WallpaperStatusText.Text = "Select a playlist entry to apply.";
            return;
        }

        await ApplyStaticWallpaperSafeAsync(item.FilePath, item.FitMode);
    }

    private async void NextPlaylistItem_Click(object sender, RoutedEventArgs e)
    {
        if (_playlist.Count == 0)
        {
            WallpaperStatusText.Text = "Wallpaper playlist is empty.";
            return;
        }

        _playlistCursor = (_playlistCursor + 1) % _playlist.Count;
        var next = _playlist[_playlistCursor];
        PlaylistListView.SelectedItem = next;
        await ApplyStaticWallpaperSafeAsync(next.FilePath, next.FitMode);
    }

    private async void RemovePlaylistItem_Click(object sender, RoutedEventArgs e)
    {
        if (PlaylistListView.SelectedItem is not WallpaperPlaylistItem item)
        {
            return;
        }

        _playlist.Remove(item);
        _playlistCursor = Math.Min(_playlistCursor, _playlist.Count - 1);
        await SavePlaylistToDiskAsync();
        WallpaperStatusText.Text = $"Removed '{item.Name}' from playlist.";
    }

    private void SelectFitMode(string fitMode)
    {
        foreach (var opt in FitModeCombo.Items.OfType<ComboBoxItem>())
        {
            if (string.Equals(opt.Tag as string, fitMode, StringComparison.OrdinalIgnoreCase))
            {
                FitModeCombo.SelectedItem = opt;
                return;
            }
        }
    }

    private void RuleUseTimeWindowToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded) return;
        RuleStartTimePicker.IsEnabled = RuleUseTimeWindowToggle.IsOn;
        RuleEndTimePicker.IsEnabled = RuleUseTimeWindowToggle.IsOn;
    }

    private async void SaveRule_Click(object sender, RoutedEventArgs e)
    {
        if (_themeScheduler is null) return;

        if (RuleTargetThemeCombo.SelectedItem is not ThemeManifest targetTheme)
        {
            SchedulerStatusText.Text = "Select a target theme for the rule.";
            return;
        }

        if (!RuleUseTimeWindowToggle.IsOn && !RuleBatterySaverToggle.IsOn)
        {
            SchedulerStatusText.Text = "Enable either a time window or Battery Saver trigger for the rule.";
            return;
        }

        var rule = new DynamicThemeRule
        {
            Id = $"rule-{Guid.NewGuid().ToString("N")[..8]}",
            Name = string.IsNullOrWhiteSpace(RuleNameBox.Text)
                ? (RuleBatterySaverToggle.IsOn ? $"Battery → {targetTheme.Name}" : $"{RuleStartTimePicker.Time:hh\\:mm} → {targetTheme.Name}")
                : RuleNameBox.Text.Trim(),
            IsEnabled = true,
            StartTimeLocal = RuleUseTimeWindowToggle.IsOn ? RuleStartTimePicker.Time : null,
            EndTimeLocal = RuleUseTimeWindowToggle.IsOn ? RuleEndTimePicker.Time : null,
            TriggerOnBatterySaver = RuleBatterySaverToggle.IsOn,
            TargetThemeId = targetTheme.Id
        };

        await _themeScheduler.SaveRuleAsync(rule);
        RuleNameBox.Text = string.Empty;
        RefreshRulesUi();
        EvaluateAndDisplayStatus(applyTheme: false);
    }

    private async void AddStarterRules_Click(object sender, RoutedEventArgs e)
    {
        if (_themeScheduler is null) return;

        var existingIds = _themeScheduler.Rules.Select(r => r.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var starters = new[]
        {
            new DynamicThemeRule
            {
                Id = "rule-daylight",
                Name = "Daytime Clarity",
                IsEnabled = true,
                StartTimeLocal = new TimeSpan(7, 0, 0),
                EndTimeLocal = new TimeSpan(19, 0, 0),
                TriggerOnBatterySaver = false,
                TargetThemeId = "daylight-paper"
            },
            new DynamicThemeRule
            {
                Id = "rule-night",
                Name = "Evening Obsidian",
                IsEnabled = true,
                StartTimeLocal = new TimeSpan(19, 0, 0),
                EndTimeLocal = new TimeSpan(7, 0, 0),
                TriggerOnBatterySaver = false,
                TargetThemeId = "obsidian-linear"
            },
            new DynamicThemeRule
            {
                Id = "rule-battery-saver",
                Name = "Battery Saver Dark",
                IsEnabled = true,
                StartTimeLocal = null,
                EndTimeLocal = null,
                TriggerOnBatterySaver = true,
                TargetThemeId = "obsidian-linear"
            }
        };

        var added = 0;
        foreach (var starter in starters)
        {
            if (!existingIds.Contains(starter.Id))
            {
                await _themeScheduler.SaveRuleAsync(starter);
                added++;
            }
        }

        RefreshRulesUi();
        SchedulerStatusText.Text = added > 0
            ? $"Added {added} starter dynamic theme rule(s)."
            : "Starter rules are already present.";
    }

    private async void RuleEnabledCheckBox_Click(object sender, RoutedEventArgs e)
    {
        if (_themeScheduler is null || sender is not CheckBox { Tag: string id } cb) return;

        var rule = _themeScheduler.Rules.FirstOrDefault(r => string.Equals(r.Id, id, StringComparison.OrdinalIgnoreCase));
        if (rule is null) return;

        rule.IsEnabled = cb.IsChecked == true;
        await _themeScheduler.SaveRuleAsync(rule);
        RefreshRulesUi();
        EvaluateAndDisplayStatus(applyTheme: false);
    }

    private async void DeleteRuleButton_Click(object sender, RoutedEventArgs e)
    {
        if (_themeScheduler is null || sender is not Button { Tag: string id }) return;

        if (await _themeScheduler.DeleteRuleAsync(id))
        {
            RefreshRulesUi();
            EvaluateAndDisplayStatus(applyTheme: false);
        }
    }

    private async void EvaluateAndApplyRules_Click(object sender, RoutedEventArgs e)
    {
        var recommended = EvaluateAndDisplayStatus(applyTheme: true);
        if (string.IsNullOrWhiteSpace(recommended))
        {
            return;
        }

        try
        {
            await App.Services.ThemeEngine.SetActiveThemeAsync(recommended);
            SchedulerStatusText.Text += $" Applied '{recommended}' to Studio.";
        }
        catch (Exception ex)
        {
            SchedulerStatusText.Text = $"Matched '{recommended}', but apply failed: {ex.Message}";
        }
    }

    private void ExportThemeJson_Click(object sender, RoutedEventArgs e)
    {
        if (_themeArchive is null) return;

        if (ExportThemeCombo.SelectedItem is not ThemeManifest selected)
        {
            ArchiveStatusText.Text = "Select a theme to export.";
            return;
        }

        try
        {
            ArchiveJsonBox.Text = _themeArchive.ExportThemeJson(selected);
            ArchiveStatusText.Text = $"Exported '{selected.Name}' to Schema v{selected.SchemaVersion} JSON.";
        }
        catch (Exception ex)
        {
            ArchiveStatusText.Text = $"Export failed: {ex.Message}";
        }
    }

    private async void SaveArchiveFile_Click(object sender, RoutedEventArgs e)
    {
        if (_themeArchive is null) return;

        var json = ArchiveJsonBox.Text;
        if (string.IsNullOrWhiteSpace(json))
        {
            if (ExportThemeCombo.SelectedItem is not ThemeManifest selected)
            {
                ArchiveStatusText.Text = "Select a theme or generate export JSON first.";
                return;
            }

            json = _themeArchive.ExportThemeJson(selected);
            ArchiveJsonBox.Text = json;
        }

        try
        {
            var hwnd = GetHostWindowHandle();
            if (hwnd == IntPtr.Zero)
            {
                ArchiveStatusText.Text = "Window handle unavailable; use Copy JSON instead.";
                return;
            }

            var picker = new FileSavePicker
            {
                SuggestedStartLocation = PickerLocationId.DocumentsLibrary,
                SuggestedFileName = (ExportThemeCombo.SelectedItem as ThemeManifest)?.Id ?? "theme-manifest"
            };
            picker.FileTypeChoices.Add("Theme JSON", [".json"]);
            InitializeWithWindow.Initialize(picker, hwnd);

            var file = await picker.PickSaveFileAsync();
            if (file is not null)
            {
                await File.WriteAllTextAsync(file.Path, json);
                ArchiveStatusText.Text = $"Saved Theme JSON to {file.Path}";
            }
        }
        catch (Exception ex)
        {
            ArchiveStatusText.Text = $"Could not save file: {ex.Message}";
        }
    }

    private async void LoadArchiveFile_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var hwnd = GetHostWindowHandle();
            if (hwnd == IntPtr.Zero)
            {
                ArchiveStatusText.Text = "Window handle unavailable; paste Theme JSON directly into the box.";
                return;
            }

            var picker = new FileOpenPicker
            {
                SuggestedStartLocation = PickerLocationId.DocumentsLibrary
            };
            picker.FileTypeFilter.Add(".json");
            InitializeWithWindow.Initialize(picker, hwnd);

            var file = await picker.PickSingleFileAsync();
            if (file is not null)
            {
                ArchiveJsonBox.Text = await File.ReadAllTextAsync(file.Path);
                ArchiveStatusText.Text = $"Loaded '{file.Name}'. Click 'Validate & Import Theme' to verify and save.";
            }
        }
        catch (Exception ex)
        {
            ArchiveStatusText.Text = $"Could not open JSON file: {ex.Message}";
        }
    }

    private void CopyArchiveJson_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(ArchiveJsonBox.Text))
        {
            ArchiveStatusText.Text = "JSON editor is empty.";
            return;
        }

        var pkg = new DataPackage();
        pkg.SetText(ArchiveJsonBox.Text);
        Clipboard.SetContent(pkg);
        ArchiveStatusText.Text = "Copied Theme JSON to Windows clipboard.";
    }

    private async void ImportThemeJson_Click(object sender, RoutedEventArgs e)
    {
        if (_themeArchive is null) return;

        var (success, imported, message) = _themeArchive.ImportThemeJson(ArchiveJsonBox.Text);
        if (!success || imported is null)
        {
            ArchiveStatusText.Text = $"Validation failed: {message}";
            return;
        }

        var existing = await App.Services.ThemeStorage.GetThemeByIdAsync(imported.Id);
        if (existing is { IsBuiltIn: true })
        {
            imported.Id = $"imported-{Guid.NewGuid().ToString("N")[..8]}";
        }

        await App.Services.ThemeStorage.SaveThemeAsync(imported);
        await RefreshThemesAsync();
        ArchiveStatusText.Text = $"{message} Saved to SQLite theme library.";
    }

    private void BuildGenrePills()
    {
        GalleryGenrePanel.Children.Clear();
        foreach (var genre in WallpaperCollectionCatalog.Genres)
        {
            var count = genre == "All"
                ? WallpaperCollectionCatalog.Entries.Count
                : WallpaperCollectionCatalog.Entries.Count(e => e.Genre == genre);
            var isSelected = string.Equals(_selectedGalleryGenre, genre, StringComparison.Ordinal);

            var pill = new Button
            {
                Content = $"{genre} ({count})",
                Padding = new Thickness(11, 5, 11, 5),
                CornerRadius = new CornerRadius(14),
                FontSize = 11.5
            };

            if (isSelected)
            {
                pill.Style = ThemeResourceHelper.ResolveStyle("StudioPrimaryButtonStyle");
                pill.Padding = new Thickness(11, 5, 11, 5);
                pill.CornerRadius = new CornerRadius(14);
            }
            else
            {
                pill.Background = ThemeResourceHelper.ResolveBrush(this, "StudioSurfaceSubtleBrush");
                pill.Foreground = ThemeResourceHelper.ResolveBrush(this, "StudioTextPrimaryBrush");
                pill.BorderBrush = ThemeResourceHelper.ResolveBrush(this, "StudioCardBorderBrush");
                pill.BorderThickness = new Thickness(1);
            }

            pill.Click += (_, _) =>
            {
                _selectedGalleryGenre = genre;
                BuildGenrePills();
                RenderGalleryCards();
            };

            GalleryGenrePanel.Children.Add(pill);
        }
    }

    private void RenderGalleryCards()
    {
        GalleryGrid.Children.Clear();
        GalleryGrid.ColumnDefinitions.Clear();
        GalleryGrid.RowDefinitions.Clear();

        const int columns = 3;
        for (var c = 0; c < columns; c++)
        {
            GalleryGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        }

        var items = _selectedGalleryGenre == "All"
            ? WallpaperCollectionCatalog.Entries
            : WallpaperCollectionCatalog.Entries.Where(e => e.Genre == _selectedGalleryGenre).ToList();

        var totalRows = Math.Max(1, (int)Math.Ceiling(items.Count / (double)columns));
        for (var r = 0; r < totalRows; r++)
        {
            GalleryGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        }

        var readyCount = 0;
        var baseDir = WallpaperCollectionCatalog.ResolveDefaultDirectory();

        for (var i = 0; i < items.Count; i++)
        {
            var entry = items[i];
            var filePath = WallpaperCollectionCatalog.GetExpectedFilePath(entry, baseDir);
            var isReady = Png24Encoder.HasValidPngResolution(
                filePath,
                WallpaperCollectionCatalog.Standard4kWidth,
                WallpaperCollectionCatalog.Standard4kHeight);
            if (isReady) readyCount++;

            var card = new Border
            {
                Style = ThemeResourceHelper.ResolveStyle("StudioElevatedCardStyle"),
                Background = ThemeResourceHelper.ResolveBrush(this, "StudioSurfaceElevatedBrush"),
                BorderBrush = ThemeResourceHelper.ResolveBrush(this, "StudioCardBorderBrush"),
                Padding = new Thickness(12)
            };

            var stack = new StackPanel { Spacing = 8 };

            // Thumbnail box with low-RAM 360px decode (or dual-color gradient fallback before generation)
            var primaryColor = ColorConversionHelper.ParseHexColor(entry.PrimaryHex, Microsoft.UI.Colors.Black);
            var accentColor = ColorConversionHelper.ParseHexColor(entry.AccentHex, Microsoft.UI.Colors.DeepSkyBlue);
            var thumbBox = new Border
            {
                Height = 112,
                CornerRadius = new CornerRadius(6),
                BorderBrush = ThemeResourceHelper.ResolveBrush(this, "StudioCardBorderBrush"),
                BorderThickness = new Thickness(1),
                Background = new LinearGradientBrush
                {
                    StartPoint = new Windows.Foundation.Point(0, 0),
                    EndPoint = new Windows.Foundation.Point(1, 1),
                    GradientStops =
                    {
                        new GradientStop { Color = primaryColor, Offset = 0.0 },
                        new GradientStop { Color = ColorConversionHelper.Blend(primaryColor, accentColor, 0.52), Offset = 1.0 }
                    }
                }
            };

            var thumbOverlay = new Grid();
            if (isReady)
            {
                var bmp = new BitmapImage
                {
                    DecodePixelWidth = 360,
                    DecodePixelType = DecodePixelType.Logical,
                    UriSource = new Uri(Path.GetFullPath(filePath))
                };
                thumbOverlay.Children.Add(new Image
                {
                    Source = bmp,
                    Stretch = Stretch.UniformToFill
                });
            }

            var resPill = new Border
            {
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(6),
                Padding = new Thickness(7, 2, 7, 2),
                CornerRadius = new CornerRadius(4),
                Background = new SolidColorBrush(Windows.UI.Color.FromArgb(196, 8, 12, 18))
            };
            resPill.Child = new TextBlock
            {
                Text = isReady ? "4K PNG" : "4K Ready",
                FontSize = 10,
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                Foreground = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 240, 248, 255))
            };
            thumbOverlay.Children.Add(resPill);
            thumbBox.Child = thumbOverlay;
            stack.Children.Add(thumbBox);

            // Title + Genre badge
            var titleRow = new Grid { ColumnSpacing = 6 };
            titleRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            titleRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var titleText = new TextBlock
            {
                Text = entry.Name,
                Style = ThemeResourceHelper.ResolveStyle("StudioBodyStrongStyle"),
                Foreground = ThemeResourceHelper.ResolveBrush(this, "StudioTextPrimaryBrush"),
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            Grid.SetColumn(titleText, 0);
            titleRow.Children.Add(titleText);

            var genreTag = new Border
            {
                Padding = new Thickness(6, 2, 6, 2),
                CornerRadius = new CornerRadius(4),
                Background = ThemeResourceHelper.ResolveBrush(this, "StudioSurfaceSubtleBrush"),
                BorderBrush = ThemeResourceHelper.ResolveBrush(this, "StudioCardBorderBrush"),
                BorderThickness = new Thickness(1),
                VerticalAlignment = VerticalAlignment.Center
            };
            genreTag.Child = new TextBlock
            {
                Text = entry.Genre,
                FontSize = 10,
                FontWeight = Microsoft.UI.Text.FontWeights.Medium,
                Foreground = ThemeResourceHelper.ResolveBrush(this, "StudioTextSecondaryBrush")
            };
            Grid.SetColumn(genreTag, 1);
            titleRow.Children.Add(genreTag);
            stack.Children.Add(titleRow);

            stack.Children.Add(new TextBlock
            {
                Text = entry.Subtitle,
                Style = ThemeResourceHelper.ResolveStyle("StudioCaptionStyle"),
                Foreground = ThemeResourceHelper.ResolveBrush(this, "StudioTextMutedBrush"),
                MaxLines = 2,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Height = 32
            });

            // Actions
            var actionGrid = new Grid { ColumnSpacing = 8 };
            actionGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            actionGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var applyBtn = new Button
            {
                Content = "Apply 4K",
                Style = ThemeResourceHelper.ResolveStyle("StudioPrimaryButtonStyle"),
                Background = ThemeResourceHelper.ResolveBrush(this, "StudioPrimaryButtonBgBrush"),
                Foreground = ThemeResourceHelper.ResolveBrush(this, "StudioPrimaryButtonFgBrush"),
                HorizontalAlignment = HorizontalAlignment.Stretch,
                Padding = new Thickness(8, 6, 8, 6),
                CornerRadius = new CornerRadius(8),
                FontSize = 12,
                IsEnabled = _wallpaperEngine is not null
            };
            applyBtn.Click += async (_, _) => await ApplyCuratedWallpaperAsync(entry, applyBtn);
            Grid.SetColumn(applyBtn, 0);
            actionGrid.Children.Add(applyBtn);

            var addBtn = new Button
            {
                Content = "+ Playlist",
                Padding = new Thickness(10, 5, 10, 5),
                FontSize = 12
            };
            addBtn.Click += async (_, _) => await AddCuratedToPlaylistAsync(entry, addBtn);
            Grid.SetColumn(addBtn, 1);
            actionGrid.Children.Add(addBtn);

            stack.Children.Add(actionGrid);
            card.Child = stack;

            Grid.SetRow(card, i / columns);
            Grid.SetColumn(card, i % columns);
            GalleryGrid.Children.Add(card);
        }

        GalleryStatusText.Text = $"{readyCount}/{items.Count} 4K UHD (3840×2160) PNGs rendered on disk • Folder: {baseDir}";
    }

    private async Task ApplyCuratedWallpaperAsync(CuratedWallpaperEntry entry, Button triggerBtn)
    {
        if (_wallpaperEngine is null) return;

        triggerBtn.IsEnabled = false;
        triggerBtn.Content = "Rendering 4K...";
        try
        {
            GalleryStatusText.Text = $"Generating & applying 4K '{entry.Name}' (3840×2160)...";
            var path = await WallpaperCollectionCatalog.EnsureWallpaperAsync(entry);
            WallpaperPathBox.Text = path;
            PlaylistNameBox.Text = entry.Name;
            var fitMode = (FitModeCombo.SelectedItem as ComboBoxItem)?.Tag as string ?? "Fill";
            await ApplyStaticWallpaperSafeAsync(path, fitMode);
            RenderGalleryCards();
        }
        catch (Exception ex)
        {
            GalleryStatusText.Text = $"Failed applying '{entry.Name}': {ex.Message}";
        }
        finally
        {
            triggerBtn.Content = "Apply 4K";
            triggerBtn.IsEnabled = _wallpaperEngine is not null;
        }
    }

    private async Task AddCuratedToPlaylistAsync(CuratedWallpaperEntry entry, Button triggerBtn)
    {
        triggerBtn.IsEnabled = false;
        try
        {
            var path = await WallpaperCollectionCatalog.EnsureWallpaperAsync(entry);
            var fitMode = (FitModeCombo.SelectedItem as ComboBoxItem)?.Tag as string ?? "Fill";
            if (_playlist.Any(p => string.Equals(p.FilePath, Path.GetFullPath(path), StringComparison.OrdinalIgnoreCase)))
            {
                GalleryStatusText.Text = $"'{entry.Name}' is already in the playlist.";
                return;
            }

            _playlist.Add(new WallpaperPlaylistItem
            {
                Id = Guid.NewGuid().ToString("N")[..10],
                Name = entry.Name,
                Kind = WallpaperKind.StaticImage,
                FilePath = Path.GetFullPath(path),
                FitMode = fitMode
            });
            await SavePlaylistToDiskAsync();
            RenderGalleryCards();
            GalleryStatusText.Text = $"Added 4K '{entry.Name}' to wallpaper playlist.";
        }
        catch (Exception ex)
        {
            GalleryStatusText.Text = $"Playlist add failed: {ex.Message}";
        }
        finally
        {
            triggerBtn.IsEnabled = true;
        }
    }

    private async void GenerateAll4k_Click(object sender, RoutedEventArgs e)
    {
        if (_isGeneratingAll4k) return;
        _isGeneratingAll4k = true;
        GenerateAll4kButton.IsEnabled = false;

        try
        {
            var dir = WallpaperCollectionCatalog.ResolveDefaultDirectory();
            var progress = new Progress<(int Completed, int Total, string CurrentName)>(p =>
            {
                DispatcherQueue.TryEnqueue(() =>
                {
                    GalleryStatusText.Text = p.Completed < p.Total
                        ? $"Rendering 4K UHD ({p.Completed + 1}/{p.Total}): {p.CurrentName}..."
                        : $"Generated all {p.Total} 4K UHD (3840×2160) PNG wallpapers.";
                });
            });

            await WallpaperCollectionCatalog.EnsureAllWallpapersAsync(dir, progress: progress);
            RenderGalleryCards();
        }
        catch (Exception ex)
        {
            GalleryStatusText.Text = $"4K generation failed: {ex.Message}";
        }
        finally
        {
            _isGeneratingAll4k = false;
            GenerateAll4kButton.IsEnabled = true;
        }
    }

    private void Open4kFolder_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var dir = WallpaperCollectionCatalog.ResolveDefaultDirectory();
            Directory.CreateDirectory(dir);
            Process.Start(new ProcessStartInfo(dir) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            GalleryStatusText.Text = $"Could not open folder: {ex.Message}";
        }
    }

    private void BuildThemeGalleryFilters()
    {
        ThemeGalleryFilterPanel.Children.Clear();
        (string Key, int Count)[] filters =
        [
            ("All", ProceduralWallpaperGenerator.Entries.Count),
            ("Dark", ProceduralWallpaperGenerator.Entries.Count(e => !e.IsLight)),
            ("Light", ProceduralWallpaperGenerator.Entries.Count(e => e.IsLight))
        ];

        foreach (var (key, count) in filters)
        {
            var isSelected = string.Equals(_selectedThemeFilter, key, StringComparison.Ordinal);
            var pill = new Button
            {
                Content = $"{key} ({count})",
                Padding = new Thickness(11, 5, 11, 5),
                CornerRadius = new CornerRadius(14),
                FontSize = 11.5
            };

            if (isSelected)
            {
                pill.Style = ThemeResourceHelper.ResolveStyle("StudioPrimaryButtonStyle");
                pill.Padding = new Thickness(11, 5, 11, 5);
                pill.CornerRadius = new CornerRadius(14);
            }
            else
            {
                pill.Background = ThemeResourceHelper.ResolveBrush(this, "StudioSurfaceSubtleBrush");
                pill.Foreground = ThemeResourceHelper.ResolveBrush(this, "StudioTextPrimaryBrush");
                pill.BorderBrush = ThemeResourceHelper.ResolveBrush(this, "StudioCardBorderBrush");
                pill.BorderThickness = new Thickness(1);
            }

            pill.Click += (_, _) =>
            {
                _selectedThemeFilter = key;
                BuildThemeGalleryFilters();
                RenderThemeGalleryCards();
            };

            ThemeGalleryFilterPanel.Children.Add(pill);
        }
    }

    private void RenderThemeGalleryCards()
    {
        ThemeGalleryGrid.Children.Clear();
        ThemeGalleryGrid.ColumnDefinitions.Clear();
        ThemeGalleryGrid.RowDefinitions.Clear();

        const int columns = 3;
        for (var c = 0; c < columns; c++)
        {
            ThemeGalleryGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        }

        IReadOnlyList<StyleWallpaperEntry> items = _selectedThemeFilter switch
        {
            "Dark" => ProceduralWallpaperGenerator.Entries.Where(e => !e.IsLight).ToList(),
            "Light" => ProceduralWallpaperGenerator.Entries.Where(e => e.IsLight).ToList(),
            _ => ProceduralWallpaperGenerator.Entries
        };

        var totalRows = Math.Max(1, (int)Math.Ceiling(items.Count / (double)columns));
        for (var r = 0; r < totalRows; r++)
        {
            ThemeGalleryGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        }

        var readyCount = 0;
        var baseDir = ProceduralWallpaperGenerator.ResolveDefaultDirectory();

        for (var i = 0; i < items.Count; i++)
        {
            var entry = items[i];
            var filePath = ProceduralWallpaperGenerator.GetExpectedFilePath(entry, baseDir);
            var isReady = ProceduralWallpaperGenerator.HasValidBmpResolution(
                filePath,
                ProceduralWallpaperGenerator.StandardWidth,
                ProceduralWallpaperGenerator.StandardHeight);
            if (isReady) readyCount++;

            var card = new Border
            {
                Style = ThemeResourceHelper.ResolveStyle("StudioElevatedCardStyle"),
                Background = ThemeResourceHelper.ResolveBrush(this, "StudioSurfaceElevatedBrush"),
                BorderBrush = ThemeResourceHelper.ResolveBrush(this, "StudioCardBorderBrush"),
                Padding = new Thickness(12)
            };

            var stack = new StackPanel { Spacing = 8 };

            var primaryColor = ColorConversionHelper.ParseHexColor(entry.PrimaryHex, Microsoft.UI.Colors.Black);
            var accentColor = ColorConversionHelper.ParseHexColor(entry.AccentHex, Microsoft.UI.Colors.DeepSkyBlue);
            var thumbBox = new Border
            {
                Height = 112,
                CornerRadius = new CornerRadius(6),
                BorderBrush = ThemeResourceHelper.ResolveBrush(this, "StudioCardBorderBrush"),
                BorderThickness = new Thickness(1),
                Background = new LinearGradientBrush
                {
                    StartPoint = new Windows.Foundation.Point(0, 0),
                    EndPoint = new Windows.Foundation.Point(1, 1),
                    GradientStops =
                    {
                        new GradientStop { Color = primaryColor, Offset = 0.0 },
                        new GradientStop { Color = ColorConversionHelper.Blend(primaryColor, accentColor, 0.52), Offset = 1.0 }
                    }
                }
            };

            var thumbOverlay = new Grid();
            if (isReady)
            {
                var bmp = new BitmapImage
                {
                    DecodePixelWidth = 360,
                    DecodePixelType = DecodePixelType.Logical,
                    UriSource = new Uri(Path.GetFullPath(filePath))
                };
                thumbOverlay.Children.Add(new Image
                {
                    Source = bmp,
                    Stretch = Stretch.UniformToFill
                });
            }

            var resPill = new Border
            {
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(6),
                Padding = new Thickness(7, 2, 7, 2),
                CornerRadius = new CornerRadius(4),
                Background = new SolidColorBrush(Windows.UI.Color.FromArgb(196, 8, 12, 18))
            };
            resPill.Child = new TextBlock
            {
                Text = isReady ? "1080p BMP" : "Rendering",
                FontSize = 10,
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                Foreground = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 240, 248, 255))
            };
            thumbOverlay.Children.Add(resPill);
            thumbBox.Child = thumbOverlay;
            stack.Children.Add(thumbBox);

            var titleRow = new Grid { ColumnSpacing = 6 };
            titleRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            titleRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var titleText = new TextBlock
            {
                Text = entry.Name,
                Style = ThemeResourceHelper.ResolveStyle("StudioBodyStrongStyle"),
                Foreground = ThemeResourceHelper.ResolveBrush(this, "StudioTextPrimaryBrush"),
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            Grid.SetColumn(titleText, 0);
            titleRow.Children.Add(titleText);

            var modeTag = new Border
            {
                Padding = new Thickness(6, 2, 6, 2),
                CornerRadius = new CornerRadius(4),
                Background = ThemeResourceHelper.ResolveBrush(this, "StudioSurfaceSubtleBrush"),
                BorderBrush = ThemeResourceHelper.ResolveBrush(this, "StudioCardBorderBrush"),
                BorderThickness = new Thickness(1),
                VerticalAlignment = VerticalAlignment.Center
            };
            modeTag.Child = new TextBlock
            {
                Text = entry.IsLight ? "Light" : "Dark",
                FontSize = 10,
                FontWeight = Microsoft.UI.Text.FontWeights.Medium,
                Foreground = ThemeResourceHelper.ResolveBrush(this, "StudioTextSecondaryBrush")
            };
            Grid.SetColumn(modeTag, 1);
            titleRow.Children.Add(modeTag);
            stack.Children.Add(titleRow);

            stack.Children.Add(new TextBlock
            {
                Text = entry.Subtitle,
                Style = ThemeResourceHelper.ResolveStyle("StudioCaptionStyle"),
                Foreground = ThemeResourceHelper.ResolveBrush(this, "StudioTextMutedBrush"),
                MaxLines = 2,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Height = 32
            });

            var actionGrid = new Grid { ColumnSpacing = 8 };
            actionGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            actionGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var applyBtn = new Button
            {
                Content = "Apply",
                Style = ThemeResourceHelper.ResolveStyle("StudioPrimaryButtonStyle"),
                Background = ThemeResourceHelper.ResolveBrush(this, "StudioPrimaryButtonBgBrush"),
                Foreground = ThemeResourceHelper.ResolveBrush(this, "StudioPrimaryButtonFgBrush"),
                HorizontalAlignment = HorizontalAlignment.Stretch,
                Padding = new Thickness(8, 6, 8, 6),
                CornerRadius = new CornerRadius(8),
                FontSize = 12,
                IsEnabled = _wallpaperEngine is not null
            };
            applyBtn.Click += async (_, _) => await ApplyThemeWallpaperAsync(entry, applyBtn);
            Grid.SetColumn(applyBtn, 0);
            actionGrid.Children.Add(applyBtn);

            var addBtn = new Button
            {
                Content = "+ Playlist",
                Padding = new Thickness(10, 5, 10, 5),
                FontSize = 12
            };
            addBtn.Click += async (_, _) => await AddThemeToPlaylistAsync(entry, addBtn);
            Grid.SetColumn(addBtn, 1);
            actionGrid.Children.Add(addBtn);

            stack.Children.Add(actionGrid);
            card.Child = stack;

            Grid.SetRow(card, i / columns);
            Grid.SetColumn(card, i % columns);
            ThemeGalleryGrid.Children.Add(card);
        }

        ThemeGalleryStatusText.Text = $"{readyCount}/{items.Count} theme wallpapers (1920×1080) ready on disk • Folder: {baseDir}";
    }

    private async Task EnsureMissingThemeWallpapersAsync()
    {
        if (_isGeneratingAllTheme) return;
        var baseDir = ProceduralWallpaperGenerator.ResolveDefaultDirectory();
        var hasMissing = ProceduralWallpaperGenerator.Entries.Any(entry =>
            !ProceduralWallpaperGenerator.HasValidBmpResolution(
                ProceduralWallpaperGenerator.GetExpectedFilePath(entry, baseDir),
                ProceduralWallpaperGenerator.StandardWidth,
                ProceduralWallpaperGenerator.StandardHeight));
        if (!hasMissing) return;

        _isGeneratingAllTheme = true;
        try
        {
            await ProceduralWallpaperGenerator.EnsureAllStyleWallpapersAsync(baseDir);
            if (IsLoaded)
            {
                RenderThemeGalleryCards();
            }
        }
        catch (Exception ex)
        {
            if (IsLoaded)
            {
                ThemeGalleryStatusText.Text = $"Could not prepare theme wallpapers: {ex.Message}";
            }
        }
        finally
        {
            _isGeneratingAllTheme = false;
        }
    }

    private async Task ApplyThemeWallpaperAsync(StyleWallpaperEntry entry, Button triggerBtn)
    {
        if (_wallpaperEngine is null) return;

        triggerBtn.IsEnabled = false;
        triggerBtn.Content = "Applying...";
        try
        {
            ThemeGalleryStatusText.Text = $"Preparing & applying '{entry.Name}' theme wallpaper...";
            var path = await ProceduralWallpaperGenerator.EnsureStyleWallpaperAsync(entry);
            WallpaperPathBox.Text = path;
            PlaylistNameBox.Text = entry.Name;
            var fitMode = (FitModeCombo.SelectedItem as ComboBoxItem)?.Tag as string ?? "Fill";
            await ApplyStaticWallpaperSafeAsync(path, fitMode);
            RenderThemeGalleryCards();
        }
        catch (Exception ex)
        {
            ThemeGalleryStatusText.Text = $"Failed applying '{entry.Name}': {ex.Message}";
        }
        finally
        {
            triggerBtn.Content = "Apply";
            triggerBtn.IsEnabled = _wallpaperEngine is not null;
        }
    }

    private async Task AddThemeToPlaylistAsync(StyleWallpaperEntry entry, Button triggerBtn)
    {
        triggerBtn.IsEnabled = false;
        try
        {
            var path = await ProceduralWallpaperGenerator.EnsureStyleWallpaperAsync(entry);
            var fitMode = (FitModeCombo.SelectedItem as ComboBoxItem)?.Tag as string ?? "Fill";
            if (_playlist.Any(p => string.Equals(p.FilePath, Path.GetFullPath(path), StringComparison.OrdinalIgnoreCase)))
            {
                ThemeGalleryStatusText.Text = $"'{entry.Name}' is already in the playlist.";
                return;
            }

            _playlist.Add(new WallpaperPlaylistItem
            {
                Id = Guid.NewGuid().ToString("N")[..10],
                Name = entry.Name,
                Kind = WallpaperKind.StaticImage,
                FilePath = Path.GetFullPath(path),
                FitMode = fitMode
            });
            await SavePlaylistToDiskAsync();
            RenderThemeGalleryCards();
            ThemeGalleryStatusText.Text = $"Added '{entry.Name}' to wallpaper playlist.";
        }
        catch (Exception ex)
        {
            ThemeGalleryStatusText.Text = $"Playlist add failed: {ex.Message}";
        }
        finally
        {
            triggerBtn.IsEnabled = true;
        }
    }

    private async void GenerateAllTheme_Click(object sender, RoutedEventArgs e)
    {
        if (_isGeneratingAllTheme) return;
        _isGeneratingAllTheme = true;
        GenerateAllThemeButton.IsEnabled = false;

        try
        {
            var dir = ProceduralWallpaperGenerator.ResolveDefaultDirectory();
            var progress = new Progress<(int Completed, int Total, string CurrentName)>(p =>
            {
                DispatcherQueue.TryEnqueue(() =>
                {
                    ThemeGalleryStatusText.Text = p.Completed < p.Total
                        ? $"Rendering theme wallpaper ({p.Completed + 1}/{p.Total}): {p.CurrentName}..."
                        : $"Generated all {p.Total} theme wallpapers (1920×1080 BMP).";
                });
            });

            await ProceduralWallpaperGenerator.EnsureAllStyleWallpapersAsync(dir, progress: progress);
            RenderThemeGalleryCards();
        }
        catch (Exception ex)
        {
            ThemeGalleryStatusText.Text = $"Theme wallpaper generation failed: {ex.Message}";
        }
        finally
        {
            _isGeneratingAllTheme = false;
            GenerateAllThemeButton.IsEnabled = true;
        }
    }

    private void OpenThemeFolder_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var dir = ProceduralWallpaperGenerator.ResolveDefaultDirectory();
            Directory.CreateDirectory(dir);
            Process.Start(new ProcessStartInfo(dir) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            ThemeGalleryStatusText.Text = $"Could not open folder: {ex.Message}";
        }
    }

    private static IntPtr GetHostWindowHandle()
    {
        var active = GetActiveWindow();
        if (active != IntPtr.Zero)
        {
            return active;
        }

        try
        {
            return Process.GetCurrentProcess().MainWindowHandle;
        }
        catch
        {
            return IntPtr.Zero;
        }
    }

    [DllImport("user32.dll")]
    private static extern IntPtr GetActiveWindow();
}
